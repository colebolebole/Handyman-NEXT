using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace Handyman {
    [HarmonyPatch(typeof(Block),"OnBlockAdded")]
    static class Install {
        // Meters and panels belong to the company their builder is working for. Say so, since it may not be their own.
        static string For(UtilityBook b,PlatformUserIdentifierAbs who,string what){
            if(who==null)return null;
            string me=who.CombinedString,firm=b.Firm(me);
            if(firm!=me)b.Notify(me,"This "+what+" belongs to "+b.For(firm).Company+", because you are working for it.");
            return firm;
        }
        static void Postfix(Vector3i __2,BlockValue __3,PlatformUserIdentifierAbs __4){
            var b=HandymanMod.Book;
            Climate.Placed(__2,__3,__4);
            if(b!=null && __3.type==HandymanMod.MeterBlock && !__3.ischild){
                b.Placed(HandymanMod.Key(__2),For(b,__4,"meter"));
                HandymanMod.Flush();
            }
            if(b!=null && __3.type==HandymanMod.PanelBlock && !__3.ischild){
                b.RecordOwner(__2.x,__2.y,__2.z,For(b,__4,"breaker panel"));
                HandymanMod.Changed=true;
            }
            if(b!=null && __3.type==HandymanMod.TransferBlock && !__3.ischild){
                b.PlaceTransfer(__2.x,__2.y,__2.z,__4==null?null:__4.CombinedString);
                HandymanMod.Changed=true;
            }
        }
    }
    [HarmonyPatch(typeof(BlockPowered),"OnBlockRemoved")]
    static class Remove {
        static void Prefix(Vector3i __2,BlockValue __3){
            var b=HandymanMod.Book;
            if(b!=null && __3.type==HandymanMod.MeterBlock && !__3.ischild){
                b.Removed(HandymanMod.Key(__2));
                HandymanMod.Flush();
            }
            if(b!=null && __3.type==HandymanMod.TransferBlock && !__3.ischild && b.RemoveTransfer(__2.x,__2.y,__2.z))HandymanMod.Changed=true;
            if(b!=null && __3.type==HandymanMod.PanelBlock && !__3.ischild){
                string at=HandymanMod.Key(__2);
                b.ForgetOwner(__2.x,__2.y,__2.z);
                b.DropBreakers(l=>l.Panel==at);
                HandymanMod.Changed=true;
            }
        }
    }

    internal static class Commands {
        static void Reply(ClientInfo who,string text) {
            who.SendPackage(NetPackageManager.GetPackage<NetPackageChat>().Setup(EChatType.Global,-1,"Handyman-NEXT | "+text,null,EMessageSender.Server,GeneratedTextManager.BbCodeSupportMode.NotSupported));
        }

        static int Number(string s){
            int n;
            if(!int.TryParse(s,out n)||n<1)throw new InvalidOperationException("Use a positive whole number.");
            return n;
        }
        static Vector3i Near(Participant who,bool bank=false){
            var w=GameManager.Instance.World;
            var center=who.Position();
            int x=Mathf.FloorToInt(center.x), y=Mathf.FloorToInt(center.y),z=Mathf.FloorToInt(center.z);
            float best=16;
            Vector3i result=Vector3i.zero;
            for(int i=x-4;i<=x+4;i++)for(int j=Math.Max(0,y-4);j<=Math.Min(255,y+4);j++)for(int k=z-4;k<=z+4;k++){
                float d=(new Vector3(i+.5f,j+.5f,k+.5f)-center).sqrMagnitude;
                if(d>best)continue;
                var p=new Vector3i(i,j,k);
                var found=w.GetBlock(p);
                if(bank?!HandymanMod.PlantBlock(found.type):found.type!=HandymanMod.MeterBlock)continue;
                // Solar banks span several blocks. Their circuit sits at the parent.
                result=found.ischild?found.Block.multiBlockPos.GetParentPos(p,found):p;best=d;
            }
            if(best>=16)throw new InvalidOperationException(bank?"Stand beside a Handyman-NEXT switchboard, generator, battery or solar array.":"Stand within four blocks of a service meter.");
            return result;
        }
        static string Details(UtilityBook b,ServiceAgreement c){
            return "#"+c.Number+" "+b.For(c.OwnerId).Company+" at "+c.MeterId+" "+c.Status+" | "+c.MicroCreditsPerWattTick+" Dukes per million W-updates | "+c.TotalDeliveredWattTicks+" W-updates | paid "+UtilityBook.Credits(c.TotalMicroCredits)+(c.LimitMicroCredits>0?" of "+UtilityBook.Credits(c.LimitMicroCredits):"")+(c.EndReason==null?"":" | "+c.EndReason);
        }
        internal static ModEvents.EModEventResult Chat(ref ModEvents.SChatMessageData data) {
            string msg=(data.Message??"").Trim();
            if(msg=="!hm" || msg.StartsWith("!hm ",StringComparison.Ordinal))msg="/"+msg.Substring(1);
            if(msg!="/hm" && !msg.StartsWith("/hm ",StringComparison.Ordinal))return ModEvents.EModEventResult.Continue;
            var who=data.ClientInfo;
            const ModEvents.EModEventResult stop=ModEvents.EModEventResult.StopHandlersAndVanilla;
            var local=who==null && !GameManager.IsDedicatedServer && GameManager.Instance.World!=null?GameManager.Instance.World.GetPrimaryPlayer():null;
            if(local!=null && local.entityId==data.SenderEntityId){Execute(new Host(local),msg);return stop;}
            if(who==null || !who.loginDone || who.InternalId==null || who.entityId!=data.SenderEntityId)return stop;
            Execute(new Connected(who),msg);
            return stop;
        }
        internal abstract class Participant {
            public abstract int Number {get;}
            public abstract PlatformUserIdentifierAbs Id {get;}
            public abstract Vector3 Position();
            public abstract Participant Find(int n);
            public virtual bool Ready {get{return true;}}
            public abstract void Send(string message);
            public virtual void Show(string page){Send("Open a switchboard or meter to see its screen.");}
            public virtual string Name {get{return "Player "+Number;}}
            public virtual void Toast(string message){Send(message);} // On screen rather than in chat.
        }
        // The player hosting the game from their own client has no network connection to it.
        internal sealed class Host:Participant {
            readonly EntityPlayerLocal player;
            internal Host(EntityPlayerLocal p){player=p;}
            public override int Number {get{return player.entityId;}}
            public override PlatformUserIdentifierAbs Id {get{return Platform.PlatformManager.InternalLocalUserIdentifier;}}
            public override Vector3 Position(){return player.position;}
            public override string Name {get{return player.EntityName;}}
            public override Participant Find(int n){return n==Number?this:Lookup(n);}
            public override void Send(string text){GameManager.ShowTooltip(player,"Handyman-NEXT | "+text,false,false,0);}
            public override void Show(string page){XUiC_Console.Receive(true,page,Vector3i.zero,Panel.Page(HandymanMod.Book,this,page,Vector3i.zero,0,null,false));}
        }
        static Participant Lookup(int n){
            var local=GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
            if(local!=null && local.entityId==n)return new Host(local);
            var target=SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(n);
            return target==null || !target.loginDone || target.InternalId==null?null:new Connected(target);
        }
        internal static Participant For(ClientInfo who){return who==null || !who.loginDone || who.InternalId==null?null:new Connected(who);}
        internal sealed class Connected:Participant {
            readonly ClientInfo who;
            public Connected(ClientInfo client){who=client;}
            public override int Number {get{return who.entityId;}}
            public override PlatformUserIdentifierAbs Id {get{return who.InternalId;}}
            public override Vector3 Position(){
                var player=GameManager.Instance.World.GetEntity(Number);
                if(player==null)throw new InvalidOperationException("Wait for your character to spawn.");
                return player.position;
            }
            public override Participant Find(int n){
                return Lookup(n);
            }
            public override bool Ready {get{return GameManager.Instance.World.GetEntity(Number)!=null;}}
            public override void Send(string text){ Reply(who,text); }
            public override void Toast(string text){who.SendPackage(NetPackageManager.GetPackage<NetPackageHmPanel>().Setup(false,"note",Vector3i.zero,new Dictionary<string,string>{{"said",text}}));}
            public override string Name {get{return who.playerName;}}
            public override void Show(string page){who.SendPackage(NetPackageManager.GetPackage<NetPackageHmPanel>().Setup(true,page,Vector3i.zero,Panel.Page(HandymanMod.Book,this,page,Vector3i.zero,0,null,false)));}
        }
        internal static IEnumerable<Participant> Online(){
            foreach(var client in SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.List)
                if(client.loginDone && client.InternalId!=null)yield return new Connected(client);
            var local=GameManager.IsDedicatedServer || GameManager.Instance.World==null?null:GameManager.Instance.World.GetPrimaryPlayer();
            if(local!=null)yield return new Host(local);
        }
        internal static bool DeliverNotices(UtilityBook book,IEnumerable<Participant> players){
            bool any=false;
            foreach(var p in players){
                if(!p.Ready)continue;
                foreach(var text in book.TakeNotices(p.Id.CombinedString)){p.Send(text);any=true;} // Chat keeps a record.
            }
            return any;
        }
        internal static void Execute(Participant who,string msg){
            try{
                var b=HandymanMod.Book;
                if(b==null){who.Send("Accounts offline. Check server log.");return;}
                string actor=who.Id.CombinedString;
                string firm=b.Firm(actor);
                var args=msg.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                string op=args.Length>1?args[1].ToLowerInvariant():"panel";
                if(op=="panel"){who.Show("company");return;}
                string result;
                if(op=="company" && args.Length==3){
                    if(b.For(actor).Company==null)b.Found(actor,args[2]);else b.Rename(actor,args[2]);
                    result="Your company is now "+args[2]+".";
                }else if(op=="admins"){
                    var a=b.For(firm);
                    result=a.Admins.Count==0?"No admins yet. Use /hm admin add <player number>.":(a.Company??"Your company")+" admins | "+String.Join(", ",a.Admins.Select((m,i)=>(i+1)+". "+m.Name).ToArray());
                }else if(op=="admin" && args.Length==4 && (args[2]=="add" || args[2]=="remove")){
                    if(args[2]=="add"){
                        if(b.Firm(actor)!=actor)throw new InvalidOperationException("Only the owner can add admins. Work for your own company first.");
                        var target=who.Find(Number(args[3]));
                        if(target==null || target.Id==null)throw new InvalidOperationException("That player must be online. Ask for their /hm account number.");
                        b.Company(actor,who.Name);
                        b.AddAdmin(actor,target.Id.CombinedString,target.Name);
                        result=target.Name+" is now an admin of "+b.For(actor).Company+".";
                    }else{
                        var mine=b.For(actor).Admins;
                        int n=Number(args[3]);
                        if(n>mine.Count)throw new InvalidOperationException("Check the list with /hm admins.");
                        var m=mine[n-1];
                        b.RemoveAdmin(actor,actor,m.Player);
                        result=m.Name+" is no longer an admin.";
                    }
                    HandymanMod.Flush();PlantPool.Invalidate();
                }else if((op=="work" || op=="leave") && args.Length==3){
                    string owner=b.OwnerOfCompany(args[2]);
                    if(op=="work")b.Work(actor,owner);else b.RemoveAdmin(actor,owner,actor);
                    result=op=="work"?"You are now working for "+b.For(owner).Company+".":"You left "+b.For(owner).Company+".";
                    HandymanMod.Flush();PlantPool.Invalidate();
                }else if(op=="account"){
                    var a=b.For(actor);
                    result="Your player number is "+who.Number+". "+(a.Company??"Personal")+" | "+UtilityBook.Credits(a.Balance)+" Dukes paid in.";
                }else if(op=="bind" && args.Length==3){
                    var p=Near(who,true);
                    b.Company(firm,who.Name);
                    PlantOperations.Register(b,GameManager.Instance.World,p,who.Id,args[2],firm);
                    HandymanMod.Flush();
                    result="Registered "+HandymanMod.Key(p)+" at "+args[2]+".";
                }else if(op=="unbind"){
                    var p=Near(who,true);
                    b.Bridge(actor,p.x,p.y,p.z);
                    HandymanMod.Flush();
                    result="Unregistered "+HandymanMod.Key(p)+".";
                }else if(op=="plants"){
                    var names=b.Units.Where(u=>u.Owner==firm).Select(u=>u.Name).Distinct().Take(10).ToArray();
                    result=names.Length==0?"Stand by your industrial generator and use /hm bind <plant>.":"Your plants | "+String.Join(", ",names)+". Use /hm plant <name>.";
                }else if(op=="bank" && args.Length==4){
                    result=PlantOperations.Bank(b,firm,args[2],Number(args[3]));
                }else if(op=="plan" && args.Length>=4){
                    result=PlantOperations.Plan(b,firm,args[2],args.Skip(3).ToArray());
                }else if(op=="plant" && args.Length==3){
                    result=PlantOperations.Summary(b,firm,args[2]);
                }else if(op=="inspect"){
                    var world=GameManager.Instance.World;
                    result=StationWork.Inspect(b,firm,world,who.Position());
                    HandymanMod.Flush();
                }else if(op=="commission"){
                    result=StationWork.Commission(b,firm,Near(who,true));
                    HandymanMod.Flush();
                }else if(op=="site"){
                    result=StationWork.Status(b,firm,args.Length==3?Number(args[2]):1);
                }else if(op=="survey"){
                    var world=GameManager.Instance.World;
                    result=Reports.Survey(world,who.Position());
                }else if(op=="trace"){
                    result=Reports.Trace(PowerManager.Instance.GetPowerItemByWorldPos(Near(who)));
                }else if(op=="meter"){
                    var p=Near(who);
                    var node=PowerManager.Instance.GetPowerItemByWorldPos(p);
                    result=HandymanMod.Key(p)+" | "+SourceTick.Reading(node)+" | "+HandymanMod.Total(p)+" W-updates drawn, "+HandymanMod.Loss(p)+" unbilled from partial loads.";
                }else if(op=="usage" && args.Length==3){
                    var c=b.Get(actor,Number(args[2]));
                    if(c.Status==ServiceAgreementStatus.Cancelled)throw new InvalidOperationException("Agreement closed. Use /hm show for past charges.");
                    result="#"+c.Number+" "+c.Status+" | "+SourceTick.Reading(HandymanMod.MeterNode(c.MeterId),c.MicroCreditsPerWattTick);
                }else if(op=="offer" && args.Length==4){
                    var target=who.Find(Number(args[2]));
                    if(target==null || target.Id==null)throw new InvalidOperationException("Customer must be online. Ask for their /hm account number.");
                    string meter=HandymanMod.Key(Near(who));
                    if(b.Installer(meter)==actor)b.Company(actor,who.Name);
                    var c=b.Offer(actor,target.Id.CombinedString,meter,Number(args[3]));
                    HandymanMod.Flush();
                    if(HandymanMod.Book==null)throw new InvalidOperationException("Server save failed. Accounting suspended.");
                    target.Send(Details(b,c)+". /hm usage "+c.Number+", /hm accept "+c.Number+" [limit] or /hm cancel "+c.Number);
                    result="Offered "+Details(b,c);
                }else if(op=="statement"){
                    result=b.Statement(actor);
                }else if(op=="list" && args.Length<=3){
                    result=b.Page(actor,args.Length==3?Number(args[2]):1);
                }else if((op=="accept" || op=="cancel" || op=="show") && (args.Length==3 || (op=="accept" && args.Length==4))){
                    int id=Number(args[2]);
                    if(op=="accept")b.Accept(actor,id,args.Length==4?(int?)Number(args[3]):null);
                    if(op=="cancel")b.Cancel(actor,id);
                    result=Details(b,b.Get(actor,id));
                }else{
                    who.Send("/hm account | statement | company <name> | offer <player number> <rate 1-100> | list | show, usage, accept or cancel <number>. Payments are in Dukes. The screens do all of this too.");
                    who.Send("/hm admins | admin add <player number> | admin remove <list number> | work <company> | leave <company>");
                    who.Send("/hm plants | bind <name> | unbind | plant <name> | bank <name> <number> | plan <name> <loads>");
                    result="/hm survey | inspect | commission | site | meter | trace";
                }
                if(op=="accept" || op=="cancel" || op=="company")HandymanMod.Flush();
                if(HandymanMod.Book==null)who.Send("Server save failed. Accounting suspended.");
                else who.Send(result);
            }catch(InvalidOperationException e){who.Send(e.Message);}
            catch(ArgumentException e){who.Send(e.Message);}
            catch(Exception e){Debug.LogError("[Handyman] Command error "+e);who.Send("Command failed. Check the server log.");}
            return;
        }
    }
}
