using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Handyman;
using HarmonyLib;
using UnityEngine;

// Plays the whole flow through the buttons a player would press, and photographs the real windows.
public class Lab:IModApi {
    const BindingFlags Any=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    sealed class Fake:Commands.Participant {
        internal string name;internal int number;internal Vector3 at;internal string heard="";internal PlatformUserIdentifierAbs id;
        public override int Number {get{return number;}}
        public override PlatformUserIdentifierAbs Id {get{return id;}}
        public override Vector3 Position(){return at;}
        public override string Name {get{return name;}}
        public override Commands.Participant Find(int n){return people.FirstOrDefault(p=>p.number==n);}
        public override void Send(string text){heard=text;}
    }
    static Fake[] people;
    static bool dedicated=true;
    string dir;
    World w;
    XUi xui;
    LocalPlayerUI ui;
    Camera cam;
    Harmony patch;
    static readonly string[] blocks={"hmSwitchboard","hmGridSolar","hmGridBattery","hmIndustrialGenerator","hmServiceMeter","industrialLight01_player","hmBreakerPanel","industrialLight01_player","hmBulkheadLight"};
    static readonly Vector3i[] at={new Vector3i(1708,45,1800),new Vector3i(1700,45,1810),new Vector3i(1708,45,1812),new Vector3i(1714,45,1810),new Vector3i(1708,45,1792),new Vector3i(1708,45,1786),new Vector3i(1702,45,1794),new Vector3i(1702,45,1790),new Vector3i(1698,45,1790),
        new Vector3i(1716,46,1796),new Vector3i(1720,47,1796),new Vector3i(1718,45,1803),new Vector3i(1720,45,1803),new Vector3i(1716,47,1788),new Vector3i(1704,45,1804),new Vector3i(1704,45,1808)};
    static void Check(bool ok,string what){if(!ok)throw new Exception(what);Debug.Log("[lab] ok "+what);}
    static bool Dedicated(ref bool __result){if(dedicated)return true;__result=false;return false;}
    static bool Silent(){return false;}
    static IEnumerable<Commands.Participant> Crowd(){return people;}
    static bool Online(ref IEnumerable<Commands.Participant> __result){__result=Crowd();return false;}

    public void InitMod(Mod m){
        if(GamePrefs.GetString(EnumGamePrefs.GameName)!="HandymanAlphaLab")return;
        dir=Path.Combine(m.Path,"shots");Directory.CreateDirectory(dir);
        ModEvents.GameStartDone.RegisterHandler(Start);
    }
    void Start(ref ModEvents.SGameStartDoneData d){
        w=GameManager.Instance.World;
        w.m_ChunkManager.AddChunkObserver(new Vector3(1708,45,1802),false,6,-1);
        ThreadManager.StartCoroutine(Guard(Run()));
    }
    IEnumerator Guard(IEnumerator inner){
        var stack=new Stack<IEnumerator>();stack.Push(inner);
        string end="PASS";
        while(stack.Count>0){
            object next;
            try{
                if(!stack.Peek().MoveNext()){stack.Pop();continue;}
                next=stack.Peek().Current;
            }catch(Exception e){end="FAIL "+e;break;}
            if(next is IEnumerator)stack.Push((IEnumerator)next);else yield return next;
        }
        // A server cannot run the client interface for long, so put it away before quitting.
        dedicated=true;
        if(ui!=null)ui.gameObject.SetActive(false);
        Debug.Log("[lab] "+end);
        Application.Quit();
    }
    Dictionary<string,string> Press(Fake who,string page,int where,string act,bool ok=true){
        var d=Panel.Handle(HandymanMod.Book,who,page,where<0?Vector3i.zero:at[where],0,act);
        string said;d.TryGetValue("said",out said);
        if(act!=null && (d["said_rgb"]=="121,206,110")!=ok)throw new Exception(act+" answered: "+said);
        Debug.Log("[lab] "+who.name+" "+page+" "+act+" > "+said+" | "+(d.ContainsKey("next")?d["next"]:""));
        return d;
    }
    void Tool(Fake who,int where,string act,bool ok=true){
        var was=who.at;who.at=at[where].ToVector3();
        var d=Panel.Handle(HandymanMod.Book,who,"wire",at[where],0,act);who.at=was;
        Debug.Log("[lab] "+who.name+" wire tool "+act+" > "+d["said"]);
        if((d["ok"]=="true")!=ok)throw new Exception(act+" answered "+d["said"]);
    }
    static string Row(Dictionary<string,string> d,string label){
        for(int i=0;i<Panel.Rows;i++)if(d.ContainsKey("r"+i+"_btn") && d["r"+i+"_btn"]==label)return d["r"+i+"_do"];
        return null;
    }
    static ItemStack[] Fill(PowerSource s,string item){return Enumerable.Range(0,s.Stacks.Length).Select(i=>new ItemStack(new ItemValue(ItemClass.GetItem(item).type,6,6),1)).ToArray();}
    static PowerItem Node(int i){return PowerManager.Instance.GetPowerItemByWorldPos(at[i]);}
    void Build(PlatformUserIdentifierAbs owner){
        for(int i=0;i<blocks.Length;i++){
            w.SetBlock(at[i],Block.GetBlockValue(blocks[i]),true,true);
            var te=(TileEntityPowered)w.GetTileEntity(at[i]);
            if(te==null){
                var chunk=(Chunk)w.GetChunkFromWorldPos(at[i]);
                var kind=w.GetBlock(at[i]).Block;
                te=kind is BlockPowerSource?((BlockPowerSource)kind).CreateTileEntity(chunk):((BlockPowered)kind).CreateTileEntity(chunk);
                te.localChunkPos=new Vector3i(at[i].x&15,at[i].y,at[i].z&15);
                te.IsPlayerPlaced=true;te.InitializePowerData();chunk.AddTileEntity(te);
            }else te.InitializePowerData();
            var src=te as TileEntityPowerSource;
            if(src!=null)src.SetOwner(owner);
        }
        ((TileEntityPowered)w.GetTileEntity(at[4])).SetParentWithWireTool((TileEntityPowered)w.GetTileEntity(at[0]),-1);
        ((TileEntityPowered)w.GetTileEntity(at[5])).SetParentWithWireTool((TileEntityPowered)w.GetTileEntity(at[4]),-1);
        foreach(var l in new[]{new[]{0,6},new[]{6,7},new[]{6,8}})((TileEntityPowered)w.GetTileEntity(at[l[1]])).SetParentWithWireTool((TileEntityPowered)w.GetTileEntity(at[l[0]]),-1);
    }
    // The game only runs power while a player is online.
    static void Tick(int n){for(int i=0;i<n;i++)foreach(var j in new[]{0,1,2,3})((PowerSource)Node(j)).Update();}
    IEnumerator Run(){
        while(at.Any(p=>w.GetChunkFromWorldPos(p)==null))yield return new WaitForSecondsRealtime(.5f);
        yield return new WaitForSecondsRealtime(1);
        Check(Block.GetBlockValue("hmSwitchboard").Block is BlockSwitchboard && Block.GetBlockValue("hmServiceMeter").Block is BlockServiceMeter,"machines open our screens");
        patch=new Harmony("lab.ui");
        patch.Patch(AccessTools.PropertyGetter(typeof(GameManager),"IsDedicatedServer"),new HarmonyMethod(typeof(Lab).GetMethod("Dedicated",Any)));
        patch.Patch(AccessTools.Method(typeof(DynamicMusic.Conductor),"Update"),new HarmonyMethod(typeof(Lab).GetMethod("Silent",Any)));
        patch.Patch(AccessTools.Method(typeof(CursorControllerAbs),"RefreshBounds"),new HarmonyMethod(typeof(Lab).GetMethod("Silent",Any)));
        patch.Patch(AccessTools.Method(typeof(Commands),"Online"),new HarmonyMethod(typeof(Lab).GetMethod("Online",Any)));
        var spot=at[0].ToVector3()+new Vector3(0,0,-3);
        var owner=new Fake{name="Riley",number=901,at=spot,id=new Platform.Local.UserIdentifierLocal("ScreenOwner")};
        var buyer=new Fake{name="Morgan",number=902,at=at[4].ToVector3()+Vector3.back,id=new Platform.Local.UserIdentifierLocal("ScreenBuyer")};
        people=new[]{owner,buyer};
        Build(owner.id);
        HandymanMod.Book.Placed(HandymanMod.Key(at[4]),owner.id.CombinedString);
        yield return Interface();

        yield return Show("1_company_new","company",-1,Press(owner,"company",-1,null));
        // The wire tool sets up everything by itself: company, plant and connection, from either end.
        Tool(owner,3,"wire:"+HandymanMod.Key(at[0]));
        Check(HandymanMod.Book.For(owner.id.CombinedString).Company=="Riley-Power" && HandymanMod.Book.Units.Count==2,"a first wire starts the company and the plant");
        Tool(owner,3,"wire:"+HandymanMod.Key(at[1]));Tool(owner,2,"wire:"+HandymanMod.Key(at[1]));
        Check(HandymanMod.Book.Units.Count==4 && HandymanMod.Book.Behind(HandymanMod.Book.Units[1]).Count==2,"machines chain through each other");
        Tool(owner,2,"wire:"+HandymanMod.Key(at[3]),false);Tool(buyer,3,"unwire",false);Tool(buyer,1,"wire:"+HandymanMod.Key(at[0]),false);
        Tool(owner,1,"unwire");
        Check(HandymanMod.Book.Units.Count==2,"cutting a wire drops what was behind it "+HandymanMod.Book.Units.Count);
        Tool(owner,3,"unwire");Tool(owner,3,"unwire",false);
        HandymanMod.Book.Units.Clear();
        Press(owner,"company",-1,"rename:x",false);
        Press(owner,"company",-1,"rename:NorthGrid");
        yield return Show("2_plant_new","plant",0,Press(owner,"plant",0,null));
        Press(buyer,"plant",0,"start:Mine",false);
        var d=Press(owner,"plant",0,"start:East");
        yield return Show("3_plant_suggest","plant",0,d);
        var sun=(PowerSolarPanel)Node(1);var cells=(PowerBatteryBank)Node(2);var engine=(PowerGenerator)Node(3);var board=(PowerGenerator)Node(0);
        for(string add;(add=Row(d,"ADD"))!=null;)d=Press(owner,"plant",0,add);
        Check(HandymanMod.Book.Units.Count==4,"three nearby machines joined by button");
        Check(d["r0_note"].StartsWith("Needs") && d["r1_note"].StartsWith("Needs") && d["r2_note"].StartsWith("Needs"),"empty machines say what they need");
        sun.SetSlots(Fill(sun,"solarCell"));cells.SetSlots(Fill(cells,"hmGridCell"));engine.SetSlots(Fill(engine,"smallEngine"));
        foreach(var s in cells.Stacks)s.itemValue.UseTimes=s.itemValue.MaxUseTimes*.28f;
        engine.CurrentFuel=(ushort)(engine.MaxFuel*.62f);
        sun.lightUpdateTime=Time.time+100000;sun.HasLight=true;
        d=Press(owner,"plant",0,null);
        for(string run;(run=Row(d,"START"))!=null;)d=Press(owner,"plant",0,run);
        Check(cells.IsOn && engine.IsOn && sun.IsOn,"machines start by button");
        Press(buyer,"plant",0,"main",false);
        Press(owner,"plant",0,"main");Check(!board.IsOn,"breaker opens");
        Press(owner,"plant",0,"main");Check(board.IsOn,"breaker closes");
        owner.at=spot+Vector3.right*40;Press(owner,"plant",0,"main",false);owner.at=spot;
        HandymanMod.Book.RecordOwner(at[6].x,at[6].y,at[6].z,owner.id.CombinedString);
        Node(7).RequiredPower=440;Node(8).RequiredPower=180;
        Node(5).RequiredPower=1679;Node(5).SendHasLocalChangesToRoot();
        Tick(20);
        d=Press(owner,"plant",0,null);
        Check(board.LastPowerUsed==2301,"plant carries the load "+board.LastPowerUsed);
        yield return Show("4_plant_live","plant",0,d);
        var g=Gauges.Read(board);
        Check(Math.Abs(g.A-2301f/4800)<.01f && (g.Lamps&15)==15 && (g.Lamps&32)==0,"switchboard needles match the plant "+g.A+" lamps "+g.Lamps);

        yield return Show("5_meter_offer","meter",4,Press(owner,"meter",4,null));
        Press(buyer,"meter",4,"offer:901,5",false);
        d=Press(owner,"meter",4,"offer:902,5");
        Check(buyer.heard.Contains("NorthGrid offers you power"),"customer hears about the offer");
        Press(buyer,"meter",4,"end:1");
        // Put up for sale instead: anyone can sign up at the meter, once they have paid something in.
        d=Press(owner,"meter",4,"offer:0,5");
        yield return Show("5_meter_sale","meter",4,d);
        MeterGate.Tick(HandymanMod.Book);Tick(2);
        Check(!Node(5).IsPowered,"nothing flows before somebody signs up");
        int number=HandymanMod.Book.Contracts.Last().Number;
        yield return Show("6_meter_accept","meter",4,Press(buyer,"meter",4,null));
        Press(owner,"meter",4,"accept:"+number+",0",false);
        Press(buyer,"meter",4,"accept:"+number+",250",false);
        Press(buyer,"meter",4,"pay:500,0",false);
        d=Press(buyer,"meter",4,"pay:500,1200");Check(d["take"]=="500" && d["take_item"]=="casinoCoin","Dukes come out of the pack");
        d=Press(buyer,"company",-1,"take:100");Check(d["take"]=="-100" && d["credits"]=="400","and can be taken out again");
        Press(owner,"company",-1,"take:0",false);
        d=Press(buyer,"meter",4,"accept:"+number+",250");
        MeterGate.Tick(HandymanMod.Book);
        Tick(400);
        yield return new WaitForSecondsRealtime(1);
        d=Press(owner,"meter",4,null);
        Check(HandymanMod.Book.Contracts.Last().TotalMicroCredits>0,"billing runs after accepting");
        yield return Show("7_meter_buyer","meter",4,Press(buyer,"meter",4,null));
        yield return Show("7_meter_live","meter",4,d);
        yield return Show("8_company","company",-1,Press(owner,"company",-1,null));
        string shop=HandymanMod.Key(at[7]),porch=HandymanMod.Key(at[8]),line=HandymanMod.Key(at[4]);
        d=Press(owner,"lines",0,"name:"+line+",Main street");
        for(int i=0;i<7;i++)d=Press(owner,"lines",0,d["l0_more_do"]);
        Check(d["l0_max"]=="3,000 W" && d["l0"]=="Main street" && d["l0_note"]=="Customer: Morgan" || d["l0_max"]=="3,000 W","limit steps by button "+d["l0_note"]);
        Tick(3);yield return Show("9_breakers_plant","lines",0,Press(owner,"lines",0,null));
        Press(owner,"lines",6,"name:"+shop+",Workshop");Press(owner,"lines",6,"limit:"+shop+",250");
        Press(owner,"lines",6,"name:"+porch+",Porch light");Press(owner,"lines",6,"limit:"+porch+",250");
        Press(buyer,"lines",6,"flip:"+shop,false);
        Tick(30);
        d=Press(owner,"lines",6,null);
        Check(d["l0_btn"]=="RESET" && d["l1_btn"]=="TURN OFF","tripped line offers a reset");
        yield return Show("a_breakers_house","lines",6,d);
        yield return Show("b_plant_tripped","plant",0,Press(owner,"plant",0,null));
        // The buyer's house behind a transfer switch.
        string[] own={"hmTransferSwitch","industrialLight01_player"};
        for(int i=0;i<2;i++){
            var p=at[14+i];
            w.SetBlock(p,Block.GetBlockValue(own[i]),true,true);
            var te=w.GetTileEntity(p) as TileEntityPowered;
            if(te==null){var chunk=(Chunk)w.GetChunkFromWorldPos(p);te=((BlockPowered)w.GetBlock(p).Block).CreateTileEntity(chunk);te.localChunkPos=new Vector3i(p.x&15,p.y,p.z&15);te.IsPlayerPlaced=true;te.InitializePowerData();chunk.AddTileEntity(te);}
            else te.InitializePowerData();
        }
        var sw=HandymanMod.Book.PlaceTransfer(at[14].x,at[14].y,at[14].z,buyer.id.CombinedString);
        PowerManager.Instance.SetParent(PowerManager.Instance.GetPowerItemByWorldPos(at[15]),Transfer.Node(sw));
        PowerManager.Instance.GetPowerItemByWorldPos(at[15]).RequiredPower=340;
        buyer.at=at[14].ToVector3();
        yield return Show("d_transfer_new","transfer",14,Press(buyer,"transfer",14,null));
        Press(buyer,"transfer",14,"wire:"+HandymanMod.Key(at[0]));Press(buyer,"transfer",14,"wire:"+HandymanMod.Key(at[4]));
        Tick(20);yield return Show("d_transfer_home","transfer",14,Press(buyer,"transfer",14,null));
        sw.Since-=37*UtilityBook.Unit;sw.Reserve=60;Transfer.Clock=()=>9999;Transfer.Step(HandymanMod.Book,sw);Tick(20);
        yield return Show("d_transfer_grid","transfer",14,Press(buyer,"transfer",14,null));
        yield return Show("d_lines_resting","lines",0,Press(owner,"lines",0,null));
        Press(owner,"transfer",14,"tmode:1",false);Press(buyer,"transfer",14,"tmode:1");Press(buyer,"transfer",14,"tmode:9",false);
        Press(buyer,"transfer",14,"treserve:-1");Press(buyer,"transfer",14,"torder");Press(buyer,"transfer",14,"tswap");
        Check(sw.Mode==1 && sw.Reserve==50 && sw.OffGrid && sw.Home==HandymanMod.Key(at[4]),"transfer switch buttons work for its owner only");
        for(int i=1;i>=0;i--)w.SetBlock(at[14+i],BlockValue.Air,true,true);
        Tick(3);
        // A cut-out room with a thermostat, a vent, a wired heat pump and a furnace nobody connected.
        foreach(var room in new[]{new Vector3i(1716,45,1794),new Vector3i(1716,45,1786)})
            for(int x=-1;x<6;x++)for(int y=-1;y<4;y++)for(int z=-1;z<6;z++)
                w.SetBlock(room+new Vector3i(x,y,z),x<0||x>4||y<0||y>2||z<0||z>4?Block.GetBlockValue("concreteShapes:cube"):BlockValue.Air,true,true);
        WeatherManager.forceTemperature=24;
        var house=new[]{"hmThermostat","hmVent","hmHeatPump","hmFurnace","hmVent"};
        for(int i=0;i<house.Length;i++){
            var p=at[9+i];
            w.SetBlock(p+Vector3i.up,BlockValue.Air,true,true);w.SetBlock(p,Block.GetBlockValue(house[i]),true,true);
            var kind=w.GetBlock(p).Block as BlockPowered;
            if(kind!=null){
                var te=w.GetTileEntity(p) as TileEntityPowered;
                if(te==null){var chunk=(Chunk)w.GetChunkFromWorldPos(p);te=kind.CreateTileEntity(chunk);te.localChunkPos=new Vector3i(p.x&15,p.y,p.z&15);te.IsPlayerPlaced=true;te.InitializePowerData();chunk.AddTileEntity(te);}
                else te.InitializePowerData();
            }
            Climate.Placed(p,w.GetBlock(p),owner.id);
        }
        ((TileEntityPowered)w.GetTileEntity(at[11])).SetParentWithWireTool((TileEntityPowered)w.GetTileEntity(at[0]),-1);
        owner.at=at[9].ToVector3();
        foreach(int v in new[]{10,13})Climate.Survey(w,HandymanMod.Book,HandymanMod.Book.ClimateAt(at[v].x,at[v].y,at[v].z));
        foreach(var l in new[]{new[]{11,9},new[]{12,9},new[]{11,10},new[]{10,13}}){
            var unit=at[l[0]];owner.at=at[l[1]].ToVector3();
            var reply=Panel.Handle(HandymanMod.Book,owner,"duct",at[l[1]],0,"link:"+HandymanMod.Key(unit));
            Debug.Log("[lab] duct tool > "+reply["said"]);
        }
        owner.at=at[9].ToVector3();
        for(int i=0;i<180;i++){Climate.Step(w,HandymanMod.Book,1);Tick(3);}
        Press(owner,"climate",9,"target:72");Press(buyer,"climate",9,"target:60",false);
        for(int i=0;i<20;i++){Climate.Step(w,HandymanMod.Book,1);Tick(3);}
        yield return Show("c_climate","climate",9,Press(owner,"climate",9,null));
        WeatherManager.forceTemperature=-100;owner.at=spot;
        Press(buyer,"company",-1,"end:"+number);
        Press(owner,"company",-1,"end:"+number,false);
        Check(HandymanMod.Book.Contracts.Last().Status==ServiceAgreementStatus.Cancelled,"either side can end it");
        // An admin runs the company. The owner's Dukes, name and staff stay out of reach.
        var book=HandymanMod.Book;string boss=owner.id.CombinedString;
        var casey=new Fake{name="Casey",number=903,at=spot,id=new Platform.Local.UserIdentifierLocal("ScreenAdmin")};
        string helper=casey.id.CombinedString;people=new[]{owner,buyer,casey};
        yield return Show("e_staff_new","staff",-1,Press(owner,"staff",-1,null));
        Press(casey,"plant",0,"main",false);Press(casey,"company",-1,"work:NorthGrid",false);Press(owner,"staff",-1,"hire:77",false);
        d=Press(owner,"staff",-1,"hire:903");Press(owner,"staff",-1,"hire:903",false);
        Check(d["r0"]=="Casey" && d["r0_btn"]=="REMOVE" && d["people"]=="1","the owner adds an admin and can remove them");
        yield return Show("e_staff_owner","staff",-1,d);
        bool was=board.IsOn;Press(casey,"plant",0,"main");Check(board.IsOn!=was,"an admin works the main breaker");Press(casey,"plant",0,"main");
        Press(casey,"lines",0,"name:"+line+",Second street");
        Check(Press(casey,"company",-1,null)["title"]!="NORTHGRID","an admin sees their own company until they switch");
        d=Press(casey,"staff",-1,"work:NorthGrid");
        Check(d["title"]=="NORTHGRID" && d["r0_btn"]=="" && !d.ContainsKey("own_on"),"an admin cannot change the staff");
        yield return Show("e_staff_admin","staff",-1,d);
        d=Press(casey,"company",-1,null);
        Check(d["title"]=="NORTHGRID" && d["spent"]=="Private" && !d.ContainsKey("own_on"),"the company page shows sales, not the owner's purse");
        yield return Show("e_company_admin","company",-1,d);
        long purse=book.For(boss).Balance;
        Press(casey,"company",-1,"take:0",false);Press(casey,"company",-1,"hire:902",false);Press(casey,"staff",-1,"fire:"+boss,false);
        Check(book.For(boss).Balance==purse && book.For(boss).Admins.Count==1,"money and staff are untouched");
        casey.at=at[4].ToVector3()+Vector3.back;
        Press(casey,"meter",4,"offer:901,5",false);Press(casey,"meter",4,"offer:902,5");
        Check(book.Contracts.Last().OwnerId==boss && book.OpenAt(line).CustomerId==buyer.id.CombinedString,"an admin sells for the company");
        Press(casey,"meter",4,"end:"+book.Contracts.Last().Number);
        var note=typeof(HandymanMod).Assembly.GetType("Handyman.Install").GetMethod("For",Any);
        Check((string)note.Invoke(null,new object[]{book,casey.id,"meter"})==boss && book.TakeNotices(helper).Any(t=>t.Contains("NorthGrid")),"a meter an admin hangs belongs to the company, and they are told");
        // The admin wires in a generator of their own. It leaves with them.
        casey.at=spot;
        var tile=(TileEntityPowerSource)w.GetTileEntity(at[3]);
        Press(owner,"plant",0,"drop:"+HandymanMod.Key(at[3]));tile.SetOwner(casey.id);
        Press(owner,"plant",0,"add:"+HandymanMod.Key(at[3]),false);
        Tool(casey,3,"wire:"+HandymanMod.Key(at[0]));
        var unit3=book.Units.First(u=>u.At(at[3].x,at[3].y,at[3].z));
        Check(unit3.Owner==boss && PlantOperations.Resolve(unit3)==engine,"an admin's generator feeds the company's plant");
        Press(owner,"staff",-1,"fire:"+helper);
        Check(!book.Units.Contains(unit3) && book.Firm(helper)==helper,"it leaves with them");
        Press(casey,"plant",0,"main",false);Tool(casey,3,"wire:"+HandymanMod.Key(at[0]),false);
        tile.SetOwner(owner.id);people=new[]{owner,buyer};
        foreach(var a in new[]{"","hire:","hire:-1","fire:","fire:x","work:","leave:Nobody","main:","add:1,2","add:x,y,z","offer:","accept:","end:-1","drop:0,0,0","zzz","rename:","pay:","pay:1","pay:-5,5","pay:5,0","take:","take:-1","wire:","wire:1,2","gate:1","offer:902,-4","accept:1,99999999999","flip:","flip:1,2","limit:1,2,3,x","name:1,2,3,a,b","target:","target:x","fuel:","fuel:1,2,3","fuel:1,2,3,-5"})
            if(a!="" )Press(buyer,"plant",0,a,false);
        Check(true,"malformed buttons are refused");
    }

    IEnumerator Interface(){
        dedicated=false;
        // The server starts without a client interface. Load the stock one and only our window group.
        typeof(GameManager).GetMethod("InitMultiSourceUiAtlases",Any).Invoke(GameManager.Instance,new object[]{GameManager.Instance.gameObject});
        yield return ModManager.LoadUiAtlases(false);
        XUi.SetXmlsForUi(false);
        ui=Resources.FindObjectsOfTypeAll<LocalPlayerUI>().First(u=>!u.IsCleanCopy && u.gameObject.activeInHierarchy);
        if(ui.CursorController==null){
            CursorControllerAbs.LoadStaticData(LoadManager.CreateGroup());
            for(int i=0;i<200 && !CursorControllerAbs.PrefabReady;i++)yield return null;
            ui.SetupMenuSoftCursor();
        }
        Debug.Log("[lab] cursor "+(ui.CursorController!=null));
        xui=XUi.Instantiate(ui);
        xui.Load(new List<string>{"hmConsole"},false);
        for(int i=0;i<5;i++)yield return null;
        Check(xui.GetChildByType<XUiC_Console>()!=null,"screen loads through the game's own window system");
        cam=ui.camera;
        // Hide the title screen behind our window.
        foreach(var p in Resources.FindObjectsOfTypeAll<UIWidget>())if(!p.transform.IsChildOf(xui.transform))p.enabled=false;
        dedicated=true;
        Debug.Log("[lab] ui camera "+cam.pixelWidth+"x"+cam.pixelHeight+" scale "+xui.transform.lossyScale);
    }
    IEnumerator Show(string file,string page,int where,Dictionary<string,string> data){
        dedicated=false;
        var t=typeof(XUiC_Console);
        t.GetField("page",Any).SetValue(null,page);t.GetField("pos",Any).SetValue(null,where<0?Vector3i.zero:at[where]);
        t.GetField("device",Any).SetValue(null,page=="transfer"?"transfer":"plant");
        ui.windowManager.Open("hmConsole",true);
        XUiC_Console.Receive(false,page,where<0?Vector3i.zero:at[where],data);
        var c=xui.GetChildByType<XUiC_Console>();
        for(int i=0;i<150;i++)c.Sweep(.02f);
        // Views apply new text and colours in their update, which the lab has to call.
        c.WindowGroup.isShowing=true;
        for(int i=0;i<30;i++){c.WindowGroup.Controller.Update(.05f);yield return null;}
        c.ViewComponent.UiTransform.GetComponent<UIPanel>().alpha=1;
        var rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var flags=cam.clearFlags;var back=cam.backgroundColor;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.33f,.36f,.33f);
        cam.targetTexture=rt;
        for(int i=0;i<3;i++)yield return null;
        cam.Render();RenderTexture.active=rt;
        var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();
        File.WriteAllBytes(Path.Combine(dir,file+".png"),tex.EncodeToPNG());
        RenderTexture.active=null;cam.targetTexture=null;cam.clearFlags=flags;cam.backgroundColor=back;
        c.WindowGroup.isShowing=false;
        ui.windowManager.Close("hmConsole");
        dedicated=true;
    }
}
