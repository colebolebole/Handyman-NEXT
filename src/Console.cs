using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Scripting;

namespace Handyman {
    // The one window behind every Handyman screen. It shows what the server sent and sends back
    // which button was pressed. Layout lives in Config/XUi_InGame/windows.xml.
    [Preserve]
    public class XUiC_Console:XUiController {
        const string Id="hmConsole";
        static readonly int[] Caps={0,10,25,50,100,250,500,1000};
        static XUiC_Console live;
        static string page="company";
        static Vector3i pos;
        static int sheet;
        static Dictionary<string,string> data=new Dictionary<string,string>();
        sealed class Hand {internal XUiView view;internal string key;internal float from,to,angle,speed;}
        readonly List<Hand> hands=new List<Hand>();
        XUiC_TextInput input;
        static readonly int[] Sums={100,500,1000,5000,0}; // Zero means everything.
        int pick,rate=20,cap,sum=1;
        static string naming; // Position of the line being renamed, or "company".
        string offered,asked;
        float poll,sure,toast;
        string toastText="",toastColour="255,255,255";

        internal static void Open(EntityPlayerLocal player,string which,Vector3i at){
            page=which;pos=at;sheet=0;naming=null;device=which;data=new Dictionary<string,string>();
            LocalPlayerUI.GetUIForPlayer(player).windowManager.Open(Id,true);
        }
        internal static void Receive(bool open,string which,Vector3i at,Dictionary<string,string> values){
            if(open){
                var player=GameManager.Instance.World.GetPrimaryPlayer();
                if(player==null)return;
                Open(player,which,at);
            }
            // Gasoline the server accepted leaves the pack even if the page has been closed meanwhile.
            string took;
            int count;
            if(values.TryGetValue("take",out took) && Int32.TryParse(took,out count))Move(values.ContainsKey("take_item")?values["take_item"]:"ammoGasCan",count);
            if(which=="duct"){ItemActionHmDuct.Answer(values);return;}
            if(which=="wire" || which=="note"){
                string line;
                var me=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
                if(me!=null && values.TryGetValue("said",out line) && line!="")GameManager.ShowTooltip(me,line,false,false,0);
                return;
            }
            if(!open && (which!=page || at!=pos))return; // An answer for a page already left.
            data=values;
            Int32.TryParse(Get("sheet"),out sheet);
            if(live!=null)live.Fresh();
        }
        // A request made without a window, such as from a tool in hand.
        internal static void Send(string which,Vector3i at,string act){
            var net=SingletonMonoBehaviour<ConnectionManager>.Instance;
            if(net.IsServer){
                var me=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
                if(me!=null)Receive(false,which,at,Panel.Handle(HandymanMod.Book,new Commands.Host(me),which,at,0,act));
            }else net.SendToServer(NetPackageManager.GetPackage<NetPackageHmAsk>().Setup(which,at,0,act));
        }
        static int Carried(EntityPlayerLocal p,string item){if(p==null)return 0;var i=ItemClass.GetItem(item);return p.bag.GetItemCount(i,-1,-1,true)+p.inventory.GetItemCount(i,false,-1,-1,true);}
        // Takes items out of the pack, or hands them over when the count is negative.
        static void Move(string item,int count){
            var p=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
            if(p==null || count==0 || item!="ammoGasCan" && item!="casinoCoin")return;
            var i=ItemClass.GetItem(item);
            if(count<0){
                // Count what really arrived. Whatever a full pack could not hold lands at the player's feet.
                int before=Carried(p,item);
                var ui=LocalPlayerUI.GetUIForPlayer(p);
                if(ui!=null && ui.xui!=null)ui.xui.PlayerInventory.AddItem(new ItemStack(i,-count),true);
                int left=-count-(Carried(p,item)-before);
                if(left>0)GameManager.Instance.ItemDropServer(new ItemStack(i,left),p.position+Vector3.up*.5f,Vector3.zero,p.entityId,600,false);
                return;
            }
            count-=p.bag.DecItem(i,count,true,null);
            if(count>0)p.inventory.DecItem(i,count,true,null);
        }
        static string Get(string key){string v;return data.TryGetValue(key,out v)?v:"";}

        public override void Init(){
            base.Init();
            input=GetChildById("hmName") as XUiC_TextInput;
            foreach(var b in GetChildrenByType<XUiC_SimpleButton>()){
                var button=b;
                b.OnPressed+=delegate{Press(button.ViewComponent.ID);};
            }
            Needle("needleLoad","load",-120,120);Needle("needleOutput","output",-125,125);
            Needle("needleBattery","battery",-90,0);Needle("needleFuel","fuel",-90,0);
            Needle("needleIndoor","indoor_dial",-120,120);Needle("needleTarget","target_dial",-120,120);
        }
        void Needle(string id,string key,float from,float to){
            var c=GetChildById(id);
            if(c!=null)hands.Add(new Hand{view=c.ViewComponent,key=key,from=from,to=to,angle=from});
        }
        public override void OnOpen(){
            base.OnOpen();
            live=this;poll=0;pick=0;cap=0;offered=asked=null;toastText="";
            foreach(var h in hands){h.angle=h.from;h.speed=0;}
            RefreshBindingsSelfAndChildren();
        }
        public override void OnClose(){base.OnClose();if(live==this)live=null;}
        void Fresh(){
            string said=Get("said");
            if(said!=""){toastText=said;toastColour=Get("said_rgb");toast=Time.unscaledTime+6;}
            // Fill in a suggested name once, then leave the box to the player.
            string ask=Get("setup_do");
            if(ask!=offered){offered=ask;if(input!=null && ask!="")input.Text=Get("setup_name");}
            int people;
            Int32.TryParse(Get("people"),out people);
            if(pick>=people)pick=0;
            RefreshBindingsSelfAndChildren();
        }
        void Ask(string act){
            poll=Time.unscaledTime+1;
            if(act!=null && act.StartsWith("fuel:",StringComparison.Ordinal)){
                var p=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
                act+=","+Carried(p,"ammoGasCan");
            }
            if(act!=null && act.StartsWith("pay:",StringComparison.Ordinal))act+=","+Carried(GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer(),"casinoCoin");
            var net=SingletonMonoBehaviour<ConnectionManager>.Instance;
            if(net.IsServer){
                var me=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
                if(me!=null)Receive(false,page,pos,Panel.Handle(HandymanMod.Book,new Commands.Host(me),page,pos,sheet,act));
            }else net.SendToServer(NetPackageManager.GetPackage<NetPackageHmAsk>().Setup(page,pos,sheet,act));
        }
        void Press(string id){
            int people;
            Int32.TryParse(Get("people"),out people);
            string act=null;
            switch(id){
                case "breakers":page="lines";sheet=0;act="";break;
                case "nameBack":naming=null;if(input!=null)input.Text=Get("setup_name");break;
                case "tabDevice":naming=null;page=device;sheet=0;act="";break;
                case "tabCompany":naming=null;page="company";sheet=0;act="";break;
                case "sheetBack":sheet=Math.Max(0,sheet-1);act="";break;
                case "sheetNext":sheet++;act="";break;
                case "whoBack":if(people>0)pick=(pick+people-1)%people;break;
                case "whoNext":if(people>0)pick=(pick+1)%people;break;
                case "rateBack":rate=Math.Max(5,rate-5);break;
                case "rateNext":rate=Math.Min(100,rate+5);break;
                case "capBack":cap=Math.Max(0,cap-1);break;
                case "capNext":cap=Math.Min(Caps.Length-1,cap+1);break;
                case "cashBack":sum=Math.Max(0,sum-1);break;
                case "cashNext":sum=Math.Min(Sums.Length-1,sum+1);break;
                case "payIn":act="pay:"+Sums[sum];break;
                case "payOut":act="take:"+Sums[sum];break;
                case "pay100":act="pay:100";break;
                case "pay500":act="pay:500";break;
                case "station":act="station";break;
                case "rename":naming="company";if(input!=null)input.Text=Get("me");break;
                case "staff":page="staff";sheet=0;act="";break;
                case "staffBack":page="company";sheet=0;act="";break;
                case "hire":if(people>0)act="hire:"+Get("p"+pick+"_id");break;
                case "offer":if(people>0)act="offer:"+Get("p"+pick+"_id")+","+rate;break;
                case "accept":act=Get("accept_do")+","+Caps[cap];break;
                case "setup":if(naming!=null){act=naming=="company"?"rename:"+(input==null?"":input.Text):"name:"+naming+","+(input==null?"":input.Text);naming=null;break;}
                    act=Get("setup_do")+":"+(input==null?"":input.Text);break;
                default:
                    if(id.EndsWith("_name",StringComparison.Ordinal)){
                        naming=Get(id.Substring(0,2)+"_at");
                        if(naming=="")naming=null;else if(input!=null)input.Text=Get(id.Substring(0,2));
                        break;
                    }
                    act=Get(id+"_do");if(act=="")act=null;break;
            }
            // Ending or agreeing to something takes a second press.
            if(act!=null && act.StartsWith("!",StringComparison.Ordinal)){
                if(asked!=act){asked=act;sure=Time.unscaledTime+4;act=null;}
                else{asked=null;act=act.Substring(1);}
            }
            if(act!=null)Ask(act);
            RefreshBindingsSelfAndChildren();
        }
        static string device="company";
        public override void Update(float dt){
            base.Update(dt);
            float now=Time.unscaledTime;
            if(now>=poll)Ask("");
            if(asked!=null && now>sure){asked=null;RefreshBindingsSelfAndChildren();}
            if(toastText!="" && now>toast){toastText="";RefreshBindingsSelfAndChildren();}
            Sweep(Mathf.Min(dt,.05f));
        }
        internal void Sweep(float dt){
            foreach(var h in hands){
                float v;
                Single.TryParse(Get(h.key),NumberStyles.Float,CultureInfo.InvariantCulture,out v);
                h.speed+=((Mathf.Lerp(h.from,h.to,v)-h.angle)*55-h.speed*8.5f)*dt;
                h.angle+=h.speed*dt;
                h.view.UiTransform.localEulerAngles=new Vector3(0,0,-h.angle);
            }
        }

        public override bool GetBindingValueInternal(ref string value,string name){
            if(!name.StartsWith("hm_",StringComparison.Ordinal))return base.GetBindingValueInternal(ref value,name);
            value=Value(name.Substring(3));
            return true;
        }
        string Value(string key){
            switch(key){
                case "plant_on":return page=="plant" && Get("setup")==""?"true":"false";
                case "meter_on":return page=="meter" && Get("setup")==""?"true":"false";
                case "company_on":return page=="company" && naming==null && Get("setup")==""?"true":"false";
                case "staff_on":return page=="staff"?"true":"false";
                case "climate_on":return page=="climate"?"true":"false";
                case "transfer_on":return page=="transfer"?"true":"false";
                case "lines_on":return page=="lines" && naming==null?"true":"false";
                case "setup_on":return naming!=null || Get("setup")!=""?"true":"false";
                case "naming_on":return naming!=null?"true":"false";
                case "setup":if(naming!=null)return naming=="company"?"Letters, numbers, - and _ only. 2 to 24 characters.":"Call it what it feeds, such as Kitchen or Workshop lights.";break;
                case "setup_head":if(naming!=null)return naming=="company"?"NAME YOUR COMPANY":"NAME THIS LINE";break;
                case "setup_btn":if(naming!=null)return "SAVE NAME";break;
                case "device_on":return device!="company"?"true":"false";
                case "device":return device=="meter"?"METER":device=="lines"?"PANEL":device=="climate"?"CLIMATE":device=="transfer"?"SWITCH":"PLANT";
                case "mine_on":return Get("mine")!=""?"true":"false";
                case "r0_can":case "r1_can":case "r2_can":case "r3_can":case "r4_can":case "r5_can":
                case "f0_can":case "f1_can":case "f2_can":case "f3_can":case "f4_can":case "f5_can":return Get(key.Substring(0,2)+"_btn")!=""?"true":"false"; // No empty button frames.
                case "foot":return toastText!=""?toastText:Get("next");
                case "foot_rgb":return toastText!=""?toastColour:"235,226,200";
                case "who":string n=Get("p"+pick);return n!=""?n:page=="staff"?"Nobody to add":"Anyone";
                case "sum":return Sums[sum]==0?"All":Sums[sum].ToString();
                case "rate":return rate.ToString();
                case "rate_note":return "About "+Panel.Hourly(rate)+" Dukes an hour at 500 W";
                case "limit":return Caps[cap]==0?"No limit":Caps[cap]+" Dukes";
            }
            string v;
            if(!data.TryGetValue(key,out v) || v==null){
                if(key.EndsWith("_on",StringComparison.Ordinal))return "false";
                if(key.EndsWith("_fill",StringComparison.Ordinal))return "0";
                if(key.EndsWith("_rgb",StringComparison.Ordinal))return "255,255,255";
                return "";
            }
            if(key.EndsWith("_btn",StringComparison.Ordinal) && asked!=null && asked==Get(key.Substring(0,key.Length-4)+"_do"))return "SURE?";
            return v;
        }
    }
}
