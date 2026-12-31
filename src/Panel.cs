using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Handyman {
    // The server side of every screen. A page is a flat list of names and values that the window
    // shows as they are, so no rule or number is ever worked out on a client.
    internal static class Panel {
        internal const int Rows=6,Goals=7;
        const double Hour=PowerManager.UPDATE_TIME_SEC/3600.0;
        const string Good="121,206,110",Warn="248,185,73",Bad="222,82,62",Idle="130,130,124",New="80,220,204";
        static int taken; // Items the last button moved: out of the pack when positive, into it when negative.
        static string takenItem;
        static string N(double v){return Math.Round(v).ToString("N0",CultureInfo.InvariantCulture);}
        static string Part(double v){return (Double.IsNaN(v)?0:Math.Max(0,Math.Min(1,v))).ToString("0.###",CultureInfo.InvariantCulture);}
        internal static double Kwh(long wattUpdates){return wattUpdates*Hour/1000;}
        // Dukes an hour for a steady 500 W at this rate.
        internal static string Hourly(long rate){return N(rate*500/Hour/UtilityBook.Unit);}
        // Real time, not game time. Every estimate assumes that nothing changes from now on.
        internal static string Span(double updates){
            double m=updates*Hour*60;
            if(Double.IsNaN(m) || m>43200)return "over 30 days";
            return m<1?"under a minute":m<90?N(m)+" min":m<2880?N(m/60)+" h":N(m/1440)+" days";
        }
        // Watt-updates a customer can still buy, by balance or by the limit they set.
        internal static double Afford(UtilityBook b,ServiceAgreement c){
            double money=UtilityBook.ShutOff?b.For(c.CustomerId).Balance:Double.PositiveInfinity;
            if(c.LimitMicroCredits>0)money=Math.Min(money,c.LimitMicroCredits-c.TotalMicroCredits);
            return c.MicroCreditsPerWattTick==0?Double.PositiveInfinity:Math.Max(0,money)/c.MicroCreditsPerWattTick;
        }
        static string Who(UtilityBook b,string id){
            string company=b.For(id).Company;
            if(company!=null)return company;
            foreach(var p in Commands.Online())if(p.Id.CombinedString==id)return p.Name;
            return "Offline player";
        }

        internal static Dictionary<string,string> Handle(UtilityBook b,Commands.Participant who,string page,Vector3i pos,int sheet,string act){
            string said=null;
            bool ok=true;
            taken=0;takenItem="ammoGasCan";
            if(b!=null && !String.IsNullOrEmpty(act))try{
                said=Act(b,who,pos,act);
                if(page=="duct")HandymanMod.Changed=true; // Saved with the next regular save. Nothing here is money.
                else{HandymanMod.Flush();PlantPool.Invalidate();}
                b=HandymanMod.Book;
                if(b==null)taken=0; // The save failed, so nothing may change hands.
            }catch(InvalidOperationException e){said=e.Message;ok=false;}
            catch(ArgumentException e){said=e.Message;ok=false;}
            catch(Exception e){Debug.LogError("[Handyman] Panel error "+e);said="That did not work. The server log has the details.";ok=false;}
            var d=Page(b,who,page,pos,sheet,said,ok);
            if(taken!=0){d["take"]=taken.ToString();d["take_item"]=takenItem;}
            return d;
        }
        static void Close(Commands.Participant who,Vector3i pos){
            if(Vector3.Distance(who.Position(),pos.ToVector3()+Vector3.one*.5f)>12)throw new InvalidOperationException("Move closer to the machine.");
        }
        static Vector3i Point(string text){
            var p=text.Split(',');
            int x,y,z;
            if(p.Length!=3 || !Int32.TryParse(p[0],out x) || !Int32.TryParse(p[1],out y) || !Int32.TryParse(p[2],out z))throw new InvalidOperationException("Unknown machine.");
            return new Vector3i(x,y,z);
        }
        static int Whole(string text){
            int n;
            if(!Int32.TryParse(text,out n) || n<0)throw new InvalidOperationException("Use a whole number.");
            return n;
        }
        static PowerSource Source(Vector3i p,string actor){
            var s=PowerManager.Instance.GetPowerItemByWorldPos(p) as PowerSource;
            if(s==null || !Mine(s,actor))throw new InvalidOperationException("Only the owner can do that.");
            return s;
        }
        static bool Mine(PowerSource s,string actor){
            var t=s.TileEntity as TileEntityPowerSource;
            return t!=null && HandymanMod.Book!=null && HandymanMod.Book.Runs(PlantOperations.FirmOf(t),actor);
        }
        static PlantUnit Unit(UtilityBook b,Vector3i p){return b.Units.FirstOrDefault(u=>u.At(p.x,p.y,p.z));}

        static string Act(UtilityBook b,Commands.Participant who,Vector3i pos,string act){
            string actor=who.Id.CombinedString,op=act,arg="";
            int cut=act.IndexOf(':');
            if(cut>=0){op=act.Substring(0,cut);arg=act.Substring(cut+1);}
            if(op=="rename"){b.Company(actor,who.Name);b.Rename(actor,arg.Trim());return "Your company is now "+arg.Trim()+".";}
            if(op=="hire"){
                if(b.Firm(actor)!=actor)throw new InvalidOperationException("Only the owner can add admins. Work for your own company first.");
                var target=who.Find(Whole(arg));
                if(target==null || target.Id==null)throw new InvalidOperationException("That player went offline.");
                b.Company(actor,who.Name);
                b.AddAdmin(actor,target.Id.CombinedString,target.Name);
                return target.Name+" is now an admin of "+b.For(actor).Company+".";
            }
            if(op=="fire"){
                int gone=b.RemoveAdmin(actor,actor,arg);
                return "Admin removed."+(gone==0?"":" "+gone+(gone==1?" machine":" machines")+" they placed left your plants.");
            }
            if(op=="work"){
                string firm=b.OwnerOfCompany(arg);
                b.Work(actor,firm);
                return "You are now working for "+b.For(firm).Company+". New plants, panels and meters belong to it.";
            }
            if(op=="home"){b.Work(actor,actor);return "You are working for yourself.";}
            if(op=="leave"){
                string firm=b.OwnerOfCompany(arg);
                b.RemoveAdmin(actor,firm,actor);
                return "You left "+b.For(firm).Company+".";
            }
            if(op=="pay"){
                var p=arg.Split(',');
                if(p.Length!=2)throw new InvalidOperationException("Unknown amount.");
                int want=Whole(p[0]),have=Whole(p[1]);
                taken=b.Deposit(actor,want==0?have:Math.Min(want,have));takenItem="casinoCoin";
                return "Added "+N(taken)+" Dukes to your balance.";
            }
            if(op=="take"){
                int want=Whole(arg),got=b.Withdraw(actor,want==0?Int32.MaxValue:want);
                taken=-got;takenItem="casinoCoin";
                return "Took out "+N(got)+" Dukes.";
            }
            if(op=="station")return StationWork.Next(b,b.Firm(actor),who.Name,GameManager.Instance.World,who.Position());
            if(op=="end"){
                var c=b.Get(actor,Whole(arg));
                b.Cancel(actor,c.Number);
                return c.TotalDeliveredWattTicks==0?"Agreement ended.":UtilityBook.ShutOff?"Agreement ended. The line is off.":"Agreement ended. The line stays live until you disconnect it.";
            }
            if(op=="accept"){
                var p=arg.Split(',');
                int cap=p.Length>1?Whole(p[1]):0;
                b.Accept(actor,Whole(p[0]),cap==0?(int?)null:cap);
                return "Signed up. Your power is on, and you pay for what you use.";
            }
            Close(who,pos);
            if((op=="wire" || op=="unwire") && Transfer.Ready(pos))
                return op=="wire"?Transfer.Connect(b,pos,Point(arg),actor):Transfer.Cut(b,pos,actor);
            if(op=="tmode" || op=="treserve" || op=="torder" || op=="tswap")return Transfer.Act(b,pos,actor,op,arg);
            if(op=="wire" || op=="unwire"){
                if(op=="unwire"){int off=b.Cut(actor,pos.x,pos.y,pos.z);return off==1?"Wire removed.":"Wire removed, along with "+(off-1)+(off==2?" machine":" machines")+" wired through it.";}
                string note=PlantOperations.Connect(b,GameManager.Instance.World,who.Id,who.Name,Point(arg),pos);
                if(note!=null)return note;
                var fresh=Unit(b,pos);
                var made=Unit(b,Point(arg));
                var node=PlantOperations.Resolve(PlantPool.IsBoard(PlantOperations.Resolve(fresh)) || made!=null && b.Units.IndexOf(made)>b.Units.IndexOf(fresh)?made:fresh);
                string stop=Snag(node);
                if(stop==null && !node.IsOn)node.IsOn=true;
                return "Connected to "+fresh.Name+"."+(stop==null?"":" It still "+stop+".");
            }
            if(op=="link" || op=="cut" || op=="fix"){
                var here=b.ClimateAt(pos.x,pos.y,pos.z);
                if(here==null)throw new InvalidOperationException("That is not climate equipment.");
                if(op=="fix"){
                    var torn=here.Is(ClimateMath.Vent) && Breakers.Friend(here.Owner,actor)?b.Torn(here):null;
                    if(torn==null)return "";
                    torn.Break=0;return "Duct repaired.";
                }
                if(op=="cut"){
                    if(!Breakers.Friend(here.Owner,actor))throw new InvalidOperationException("Only the owner can do that.");
                    int cuts=b.Unlink(here);
                    return cuts==0?"Nothing is linked here.":cuts==1?"Link removed.":cuts+" links removed.";
                }
                var p=Point(arg);
                return Climate.Link(b,For(here,actor),b.ClimateAt(p.x,p.y,p.z),here);
            }
            var world=GameManager.Instance.World;
            if(op=="target" || op=="mode"){
                var t=Thermostat(b,pos);
                actor=For(t,actor);
                if(op=="mode"){int m=b.NextMode(actor,t.X,t.Y,t.Z);return "Set to "+Modes[m].ToLowerInvariant()+".";}
                return "Holding "+b.SetTarget(actor,t.X,t.Y,t.Z,Whole(arg))+"\u00b0F.";
            }
            if(op=="fuel"){
                var p=arg.Split(',');
                if(p.Length!=4)throw new InvalidOperationException("Unknown furnace.");
                var at=Point(p[0]+","+p[1]+","+p[2]);
                if(Vector3.Distance(who.Position(),at.ToVector3()+Vector3.one*.5f)>8)throw new InvalidOperationException("Stand next to the furnace to fill it.");
                taken=b.Refuel(For(b.ClimateAt(at.x,at.y,at.z),actor),at.x,at.y,at.z,Whole(p[3]));
                return "Added "+N(taken)+" gasoline.";
            }
            if(op=="offer"){
                var p=arg.Split(',');
                if(p.Length!=2)throw new InvalidOperationException("Pick a customer first.");
                string seller=b.Installer(HandymanMod.Key(pos));
                if(seller==actor)b.Company(actor,who.Name);
                if(Whole(p[0])==0){
                    b.Offer(actor,null,HandymanMod.Key(pos),Whole(p[1]));
                    return "For sale. Anyone can sign up at this meter."+(UtilityBook.ShutOff?" The line turns on when they do.":"");
                }
                var target=who.Find(Whole(p[0]));
                if(target==null || target.Id==null)throw new InvalidOperationException("That player went offline.");
                var c=b.Offer(actor,target.Id.CombinedString,HandymanMod.Key(pos),Whole(p[1]));
                target.Send((b.For(c.OwnerId).Company??who.Name)+" offers you power, about "+Hourly(c.MicroCreditsPerWattTick)+" Dukes an hour at 500 W. Open the meter or type /hm to answer.");
                return "Offer sent to "+target.Name+".";
            }
            if(op=="gate"){
                bool open=arg=="1";
                b.SwitchMeter(actor,HandymanMod.Key(pos),open);
                return open?"This line is on. Whatever it feeds runs on you.":"This line is off.";
            }
            if(op=="start"){
                string firm=PlantOperations.StartFor(b,(TileEntityPowerSource)Source(pos,actor).TileEntity,actor);
                b.Company(firm,who.Name);
                PlantOperations.Register(b,world,pos,who.Id,arg.Trim(),firm);
                return arg.Trim()+" is ready. Add your machines on the right.";
            }
            if(op=="main"){
                var board=Source(pos,actor);
                if(!PlantPool.IsBoard(board))throw new InvalidOperationException("Stand at your switchboard.");
                board.IsOn=!board.IsOn;
                return board.IsOn?"Main breaker closed. The lines are live.":"Main breaker open. Every line is off.";
            }
            if(op=="flip" || op=="limit" || op=="name"){
                var panel=PowerManager.Instance.GetPowerItemByWorldPos(pos);
                if(!Breakers.Has(panel))throw new InvalidOperationException("Stand at a switchboard or breaker panel.");
                if(!Breakers.May(b,panel,actor))throw new InvalidOperationException("Only the owner can do that.");
                var bits=arg.Split(new[]{','},4);
                if(bits.Length<3)throw new InvalidOperationException("Unknown line.");
                var at=Point(bits[0]+","+bits[1]+","+bits[2]);
                var child=PowerManager.Instance.GetPowerItemByWorldPos(at);
                if(child==null || child.Parent!=panel)throw new InvalidOperationException("That line is no longer wired here.");
                string home=HandymanMod.Key(pos),line=HandymanMod.Key(at),rest=bits.Length>3?bits[3].Trim():"";
                if(op=="name"){b.NameLine(home,line,rest);return "Line renamed.";}
                if(op=="limit"){
                    int watts=Whole(rest);
                    b.LimitLine(home,line,watts);
                    return watts==0?Breakers.Label(child)+" has no limit now.":Breakers.Label(child)+" trips above "+N(watts)+" W.";
                }
                var old=Breakers.Of(child);
                bool on=old!=null && old.Open,reset=old!=null && old.Tripped;
                b.SwitchLine(home,line,on);
                if(!reset)b.TellCustomer(line,on?"is switched on again.":"was switched off by the supplier. You are not billed while it is off.",actor);
                panel.SendHasLocalChangesToRoot();
                return Breakers.Label(child)+(reset?" reset. It trips again if the load is still too high.":on?" is on.":" is off.");
            }
            if(op=="add" || op=="drop" || op=="run"){
                var home=Unit(b,pos);
                if(home==null || !b.Runs(home.Owner,actor) || !PlantPool.IsBoard(PlantOperations.Resolve(home)))throw new InvalidOperationException("Set up this switchboard first.");
                var at=Point(arg);
                if(op=="drop"){
                    var u=Unit(b,at);
                    if(u==null || u.Owner!=home.Owner || u.Name!=home.Name)throw new InvalidOperationException("That machine is not part of this plant.");
                    b.Bridge(actor,at.x,at.y,at.z);
                    return "Removed from "+home.Name+".";
                }
                var s=Source(at,actor);
                if(op=="add"){
                    // Run the wire from the nearest machine that is already connected.
                    var close=b.Plant(home.Owner,home.Name).Where(u=>PlantOperations.Resolve(u)!=null).OrderBy(u=>(PlantOperations.At(u)-at).ToVector3().sqrMagnitude).First();
                    PlantOperations.Register(b,world,at,who.Id,home.Name,home.Owner);
                    if(close!=home)Unit(b,at).Wire=HandymanMod.Key(PlantOperations.At(close));
                }
                string snag=Snag(s);
                if(snag==null && !s.IsOn)s.IsOn=true;
                return (op=="add"?"Added to "+home.Name+".":"Started.")+(snag==null?"":" It still "+snag+".");
            }
            throw new InvalidOperationException("Unknown button.");
        }
        // What stops a machine from working, in the words a player would use.
        static string Snag(PowerSource s){
            bool fitted=s.Stacks.Any(i=>!i.IsEmpty());
            if(s is PowerSolarPanel)return fitted?null:"needs solar cells";
            var g=s as PowerGenerator;
            if(g==null)return fitted?null:"needs Grid Cells";
            return !fitted?"needs engines":g.CurrentFuel==0?"needs fuel":null;
        }

        internal static Dictionary<string,string> Page(UtilityBook b,Commands.Participant who,string page,Vector3i pos,int sheet,string said,bool ok){
            var d=new Dictionary<string,string>();
            d["page"]=page;d["sheet"]=sheet.ToString();
            if(said!=null){d["said"]=said;d["said_rgb"]=ok?Good:Bad;}
            if(b==null){d["title"]="ACCOUNTS OFFLINE";d["next"]="The server paused all accounts. An administrator should check the log.";return d;}
            if(page=="duct" || page=="wire"){d["ok"]=ok?"true":"";return d;}
            string actor=who.Id.CombinedString;
            var me=b.For(actor);
            d["me"]=me.Company??who.Name;
            d["credits"]=N(me.Balance/(double)UtilityBook.Unit);
            if(page=="plant")Plant(b,actor,pos,sheet,d);
            else if(page=="lines")Lines(b,actor,pos,d);
            else if(page=="transfer")Transfer.Show(b,actor,pos,id=>Who(b,id),d);
            else if(page=="climate")Air(b,actor,pos,sheet,d);
            else if(page=="meter")Meter(b,who,actor,pos,d);
            else if(page=="staff")Staff(b,who,actor,sheet,d);
            else Company(b,actor,sheet,d);
            return d;
        }

        static void Plant(UtilityBook b,string actor,Vector3i pos,int sheet,Dictionary<string,string> d){
            var board=PowerManager.Instance.GetPowerItemByWorldPos(pos) as PowerGenerator;
            if(!PlantPool.IsBoard(board)){d["title"]="NO SWITCHBOARD HERE";return;}
            var unit=Unit(b,pos);
            var f=PlantPool.Read(board)??new PlantPool.Flow();
            d["title"]=unit==null?"NEW SWITCHBOARD":unit.Name.ToUpperInvariant();
            d["load"]=Part(f.Budget==0?0:f.Used/(double)f.Budget);
            d["watts"]=N(f.Used)+" W";
            d["ready"]="of "+N(f.Budget)+" W ready";
            int tripped=board.Children.Count(c=>{var k=Breakers.Of(c);return k!=null && k.Tripped;});
            d["lines"]=tripped>0?tripped+(tripped==1?" breaker":" breakers")+" tripped":board.Children.Count+" of 9 lines wired";
            d["lines_rgb"]=tripped>0?Bad:Idle;
            d["main_on"]=board.IsOn?"true":"false";
            d["battery"]=Part(f.Size==0?0:f.Left/f.Size);
            d["fuel"]=Part(f.TankMax==0?0:f.Tank/f.TankMax);
            Bar(d,"sun",f.Sun,f.SunMax,f.SunCount==0?"No solar arrays":f.SunMax==0?"No sunlight right now":f.SunCount+(f.SunCount==1?" array":" arrays")+", free power");
            Bar(d,"cell",f.Cell,f.CellMax,f.CellCount==0?"No battery racks":f.Size==0?"No Grid Cells fitted":N(100*f.Left/f.Size)+"% charged"+(f.Cell>0?", lasts "+Span(f.Stored/f.Cell):f.Charging>0 && f.Room>0?", full in "+Span(f.Room/f.Charging):""));
            Bar(d,"gen",f.Fuel,f.FuelMax,f.FuelCount==0?"No generators":f.Tank==0?"Out of fuel":"Fuel "+N(100*f.Tank/f.TankMax)+"%"+(f.Fuel>0?", lasts "+Span(f.Joules/f.Fuel):f.Used>0?", good for "+Span(f.Joules/f.Used):", standing by"));
            if(!Mine(board,actor)){d["next"]="This plant belongs to "+(unit==null?"someone else":Who(b,unit.Owner))+". You can look, but not touch.";return;}
            d["mine"]="true";
            d["main_do"]="main";
            d["main_btn"]=board.IsOn?"MAIN OFF":"MAIN ON";
            if(unit==null){
                string firm=PlantOperations.StartFor(b,(TileEntityPowerSource)board.TileEntity,actor);
                int n=b.Units.Where(u=>u.Owner==firm).Select(u=>u.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()+1;
                d["setup"]="This switchboard joins every machine you wire to it into one supply.";
                d["setup_head"]="NAME THIS PLANT";d["setup_btn"]="START PLANT";d["setup_do"]="start";d["setup_name"]="Plant-"+n;
                d["next"]=firm==actor?"Keep the suggested name or type your own.":"This plant will belong to "+Who(b,firm)+", because you are working for it.";
                return;
            }
            var list=new List<string[]>();
            int sun=0,cell=0,gen=0;
            foreach(var u in b.Plant(unit.Owner,unit.Name)){
                var s=PlantOperations.Resolve(u);
                if(PlantPool.IsBoard(s))continue;
                string at=u.X+","+u.Y+","+u.Z;
                if(s==null){list.Add(new[]{"Missing machine","It was at "+at,Bad,"REMOVE","drop:"+at,"hm_gen"});continue;}
                string name=s is PowerSolarPanel?"Solar "+ ++sun:s is PowerGenerator?"Generator "+ ++gen:"Battery "+ ++cell;
                string snag=Snag(s),colour=Good,detail,label="REMOVE",act="drop:"+at;
                bool wired=s.Children.Count>0 || s.Parent!=null;
                if(snag!=null){detail=Char.ToUpperInvariant(snag[0])+snag.Substring(1);colour=Bad;}
                else if(wired){detail="Has its own wire, so it runs alone";colour=Warn;}
                else if(!PlantPool.InRange(board,s)){detail="Too far, keep it within "+PlantPool.Range+" m";colour=Bad;}
                else if(!s.IsOn){detail="Switched off";colour=Idle;label="START";act="run:"+at;}
                else detail=Detail(s,ref colour);
                list.Add(new[]{name,detail,colour,label,act,Icon(s)});
            }
            int joined=list.Count;
            // Suggest machines standing nearby, so nobody has to type coordinates or commands.
            foreach(var s in PowerManager.Instance.PowerSources){
                if(!HandymanMod.PlantBlock(s.BlockID) || PlantPool.IsBoard(s) || !Mine(s,actor) || !PlantPool.InRange(board,s) || Unit(b,s.Position)!=null || !b.Runs(unit.Owner,PlantOperations.OwnerOf((TileEntityPowerSource)s.TileEntity)))continue;
                list.Add(new[]{s is PowerSolarPanel?"Solar array":s is PowerGenerator?"Generator":"Battery rack",N(Vector3.Distance(board.Position.ToVector3(),s.Position.ToVector3()))+" m away, not connected",New,"ADD","add:"+HandymanMod.Key(s.Position),Icon(s)});
            }
            Sheet(d,list,sheet);
            d["list"]=joined+" machine"+(joined==1?"":"s")+" connected";
            d["next"]=list.Count>joined?"Press ADD to connect the machines standing nearby, or run a wire from each with the wire tool.":
                joined==0?"Build a generator, solar array or battery rack nearby and run a wire from it to this switchboard.":
                !board.IsOn?"Close the main breaker to feed your lines.":
                f.Budget==0?"Nothing is producing. Fix the machines marked red.":
                tripped>0?"A breaker tripped. Press BREAKERS to see which line and why.":
                f.Shed || f.Used>=f.Budget?"Overloaded. Add a machine or remove some load.":
                board.Children.Count==0?"Wire this switchboard to a meter or a light with the wire tool.":
                f.SunCount==0?"Tip: solar arrays run for free by day.":
                f.CellCount==0?"Tip: a battery rack saves spare sunlight for the night.":
                f.FuelCount==0?"Tip: a generator covers long, dark days.":
                f.Tank>0 && f.Tank<.15*f.TankMax?"Fuel is low. Top up the generators.":"Running smoothly.";
        }
        static int Loads(PowerItem i,int depth=0){
            int n=1;
            if(depth<100)foreach(var c in i.Children)n+=Loads(c,depth+1);
            return n;
        }
        // Every wire leaving a switchboard or wall panel, each with its own breaker.
        static void Lines(UtilityBook b,string actor,Vector3i pos,Dictionary<string,string> d){
            var panel=PowerManager.Instance.GetPowerItemByWorldPos(pos);
            if(!Breakers.Has(panel)){d["title"]="NO BREAKERS HERE";d["next"]="This panel has no circuit yet. Run a wire to it.";return;}
            bool wall=Breakers.IsWallPanel(panel),mine=Breakers.May(b,panel,actor),fed=wall?panel.IsPowered:((PowerSource)panel).IsOn;
            var unit=Unit(b,pos);
            d["title"]=unit==null?"BREAKER PANEL":unit.Name.ToUpperInvariant()+" BREAKERS";
            if(mine)d["mine"]="true";
            int total=0,tripped=0,starved=0;
            for(int i=0;i<Math.Min(9,panel.Children.Count);i++){
                var c=panel.Children[i];
                var k=Breakers.Of(c);
                int watts=Breakers.Watts(c),limit=k==null?0:k.Limit;
                bool trip=k!=null && k.Tripped,off=k!=null && k.Open;
                string key="l"+i,at=HandymanMod.Key(c.Position);
                total+=watts;
                d[key+"_on"]="true";
                d[key]=Breakers.Label(c);
                d[key+"_wired_on"]="true";
                d[key+"_load"]=N(watts)+" W";
                d[key+"_max"]=limit==0?"No limit":N(limit)+" W";
                d[key+"_fill"]=Part(limit==0?0:watts/(double)limit);
                int more=Loads(c)-1;
                var deal=b.OpenAt(at);
                var kind=c.BlockID<Block.list.Length?Block.list[c.BlockID]:null;
                string what=(kind==null?"Device":kind.GetLocalizedBlockName())+(more==0?"":" + "+more+" more");
                if(deal!=null && deal.Status==ServiceAgreementStatus.Accepted)what="Customer: "+Who(b,deal.CustomerId);
                string note=what,colour=Good;
                if(trip){note="TRIPPED, over "+N(limit)+" W";colour=Bad;tripped++;}
                else if(off){note="Switched off";colour=Idle;}
                else if(!fed){note="Panel has no power";colour=Idle;}
                else if(!c.IsPowered && c.RequiredPower>0){note="Not enough power left for this line";colour=Warn;starved++;}
                else if(limit>0 && watts>limit){note="Overloaded, about to trip";colour=Bad;}
                else if(limit>0 && watts>limit*.85){note="Close to its limit";colour=Warn;}
                d[key+"_note"]=note;d[key+"_rgb"]=colour;
                if(!mine)continue;
                d[key+"_can_on"]="true";
                d[key+"_btn"]=trip?"RESET":off?"TURN ON":"TURN OFF";
                d[key+"_do"]="flip:"+at;
                d[key+"_less_do"]="limit:"+at+","+BreakerMath.Next(limit,-1);
                d[key+"_more_do"]="limit:"+at+","+BreakerMath.Next(limit,1);
                d[key+"_at"]=at;
            }
            // A house resting on its other supply still has its wire here.
            int used=Math.Min(9,panel.Children.Count);
            foreach(var t in b.Transfers.Where(t=>t.Parked==HandymanMod.Key(pos)).Take(9-used)){
                string key="l"+used++,at=t.X+","+t.Y+","+t.Z;
                var k=b.BreakerAt(HandymanMod.Key(pos),at);
                d[key+"_on"]="true";d[key]=k!=null && !String.IsNullOrEmpty(k.Name)?k.Name:"Transfer switch";
                d[key+"_note"]="Resting on its other supply";d[key+"_rgb"]=Idle;
            }
            for(int i=used;i<9;i++){
                d["l"+i+"_on"]="true";d["l"+i]="Spare";d["l"+i+"_note"]="Run a wire from here to use it";d["l"+i+"_rgb"]=Idle;
            }
            d["lines_total"]=N(total)+" W on "+panel.Children.Count+(panel.Children.Count==1?" line":" lines");
            d["next"]=!mine?"These breakers belong to "+(Breakers.OwnerOf(b,panel)==null?"someone else":Who(b,Breakers.OwnerOf(b,panel)))+". You can look, but not touch.":
                panel.Children.Count==0?"Run a wire from here to a light, a device or another panel. Each wire gets its own breaker.":
                tripped>0?"Turn something off on the tripped line, or raise its limit. Then press RESET.":
                !fed?(wall?"No power is reaching this panel.":"The main breaker is off."):
                starved>0?"The supply is too small for everything. Turn a line off, or add power.":
                "Set a limit and the line switches itself off when it draws too much.";
        }
        static readonly string[] Modes={"AUTO","HEAT","COOL","OFF"};
        static ClimatePart Thermostat(UtilityBook b,Vector3i pos){
            var p=b.ClimateAt(pos.x,pos.y,pos.z);
            var t=p==null?null:b.ThermostatFor(p);
            if(t==null)throw new InvalidOperationException("Place a thermostat within "+ClimateMath.Reach+" m first.");
            return t;
        }
        // People who share a house share its climate control.
        static string For(ClimatePart p,string actor){return p!=null && Breakers.Friend(p.Owner,actor)?p.Owner:actor;}
        static string F(double heat){return N(heat)+"\u00b0F";}
        // One page for the whole home, whichever machine was opened.
        static void Air(UtilityBook b,string actor,Vector3i pos,int sheet,Dictionary<string,string> d){
            var part=b.ClimateAt(pos.x,pos.y,pos.z);
            d["title"]="CLIMATE CONTROL";
            if(part==null){d["next"]="Nobody owns this machine yet. Pick it up and place it again.";return;}
            var t=b.ThermostatFor(part);
            bool mine=Breakers.Friend(part.Owner,actor);
            var near=part.Is(ClimateMath.Vent)?part:Climate.VentFor(b,Climate.At(part).ToVector3());
            double reading=70;
            var home=b.Climate.Where(p=>!p.Is(ClimateMath.Thermostat) && (t==null?p==part:b.ThermostatFor(p)==t)).ToArray();
            double outside=Climate.Weather(part);
            d["outside"]=F(outside);
            d["season"]=Outdoors.Now;
            int way=t==null?0:Climate.Way(t),watts=0,wrong=0,vents=0,units=0,gaps=0;
            if(t!=null){
                double now=Climate.ReadingFor(b,t);
                reading=now;
                d["indoor"]=F(now);d["indoor_dial"]=Part(Climate.Scale(now));d["target_dial"]=Part(Climate.Scale(t.Target));
                d["target"]=F(t.Target);d["mode"]=Modes[t.Mode];
                if(mine){
                    d["mine"]="true";
                    d["cooler_do"]="target:"+Math.Max(ClimateMath.Coldest,t.Target-1);
                    d["warmer_do"]="target:"+Math.Min(ClimateMath.Hottest,t.Target+1);
                    d["mode_do"]="mode";
                }
            }
            var list=new List<string[]>();
            foreach(var p in home.Where(p=>!p.Is(ClimateMath.Vent))){
                units++;watts+=Climate.Watts(p);
                string name=p.Is(ClimateMath.Aircon)?"Air conditioner":p.Is(ClimateMath.Pump)?"Heat pump":"Furnace",at=p.X+","+p.Y+","+p.Z,snag=Climate.Snag(p),colour=Good,detail;
                bool gas=p.Is(ClimateMath.Furnace);
                if(snag!=null){detail=snag;colour=Bad;wrong++;}
                else if(Climate.Running(p))detail=(way>0?"Heating":"Cooling")+" at "+N(100*Climate.Level(p))+"%, "+N(Climate.Watts(p))+" W"+(Climate.Limited(p)?", low supply":"");
                else{detail=(t!=null && t.Mode==3?"Off, standby ":"Resting, ")+N(Climate.Watts(p))+" W";colour=Idle;}
                if(gas && snag==null){
                    double minute=Climate.Level(p)*ClimateMath.Burn*60;
                    detail+=", tank "+N(100*p.Fuel/ClimateMath.Tank)+"%"+(minute>0?" for "+N(p.Fuel/minute)+" min":"");
                    if(p.Fuel<ClimateMath.Tank*.15)colour=Warn;
                }
                bool fill=gas && mine && p.Fuel<=ClimateMath.Tank-1;
                list.Add(new[]{name,detail,colour,fill?"FILL":"",fill?"fuel:"+at:"",gas?"hm_flame":p.Is(ClimateMath.Pump)?"hm_pump":"hm_cool"});
            }
            int room=0;string few=null,leak=null;
            foreach(var g in home.Where(p=>p.Is(ClimateMath.Vent)).GroupBy(p=>p.Room??p.X+"/"+p.Y+"/"+p.Z)){
                var v=g.First();
                vents+=g.Count();
                string fault=b.Torn(v)!=null?"Duct broken. Click it with the Duct Tool":!b.Served(v)?"No duct from a unit yet. Use the Duct Tool":Climate.RoomFault(v),colour=Good,detail;
                if(v.Room==null || !b.Served(v)){detail=fault??"Measuring the room";colour=fault==null || fault.StartsWith("Meas")?Idle:Bad;if(colour==Bad)wrong++;}
                else{
                    detail=(near!=null && near.Room==v.Room?"Here: ":"")+F(v.Heat)+", "+N(v.Cells)+" m\u00b3, "+(v.Depth>=1?"underground, ":"")+(v.Gaps==0?"sealed":v.Gaps+(v.Gaps==1?" gap":" gaps")+" to the outside");
                    double lost=g.Average(p=>b.LossTo(p));
                    if(lost>=.03)detail+=", duct loses "+N(100*lost)+"%";
                    if(v.Gaps>0){
                        colour=Warn;gaps+=v.Gaps;
                        var hole=Climate.HoleIn(v);
                        if(leak==null && hole!=null)leak="Air escapes "+Climate.Where(pos,hole.Value)+". Close the door or seal the hole.";
                    }
                    else if(t!=null && way!=0){
                        int need=ClimateMath.VentsNeeded(v.Walls,0,Climate.Shell(v),t.Target);
                        if(need>g.Count()){colour=Warn;few=few??"Room "+(room+1)+" needs "+need+" vents to hold "+F(t.Target)+" in this weather.";}
                    }
                }
                list.Add(new[]{"Room "+ ++room+(g.Count()>1?", "+g.Count()+" vents":""),detail,colour,"","","hm_vent"});
            }
            Sheet(d,list,sheet);
            d["list"]=units+(units==1?" unit, ":" units, ")+vents+(vents==1?" vent":" vents");
            d["climate_watts"]=N(watts)+" W";
            d["state"]=t==null?"NO THERMOSTAT":t.Mode==3?"SWITCHED OFF":way>0?"HEATING":way<0?"COOLING":"RESTING";
            d["state_rgb"]=t==null?Bad:way>0?"222,120,62":way<0?"98,170,214":Idle;
            bool heat=home.Any(p=>p.Is(ClimateMath.Pump) || p.Is(ClimateMath.Furnace)),cool=home.Any(p=>p.Is(ClimateMath.Pump) || p.Is(ClimateMath.Aircon));
            d["next"]=t==null?"Not linked yet. Click the unit, the thermostat and each vent with the Duct Tool, in any order.":
                !mine?"This home belongs to "+Who(b,part.Owner)+". You can look, but not touch.":
                t.Mode==3?"Climate control is off. Press MODE to switch it on.":
                units==0?"Link an air conditioner, heat pump or furnace with the Duct Tool.":
                vents==0?"Put a vent in every room and run a duct to it with the Duct Tool.":
                wrong>0?"Fix the lines marked red.":
                gaps>0?leak??"Air is escaping. Close doors and seal holes to save power.":
                t.Mode==1 && cool && reading>t.Target+3 && outside>t.Target?"Set to heat only. Press MODE for automatic to allow cooling.":
                t.Mode==2 && heat && reading<t.Target-3 && outside<t.Target?"Set to cool only. Press MODE for automatic to allow heating.":
                !cool && outside>t.Target+5?"A furnace only heats. Add an air conditioner or heat pump for hot days.":
                !heat && outside<t.Target-5?"An air conditioner only cools. Add a furnace or heat pump for cold days.":
                few!=null?few:
                home.Any(p=>Climate.Limited(p))?"Power is short, so units run gently. A bigger supply works faster.":
                way!=0 && home.Where(p=>Climate.Running(p)).All(p=>Climate.Level(p)>.99) && home.Any(p=>Climate.Running(p))?"Working at full power. If it stays that way, add another unit.":
                "Doors closed, rooms sealed. Running smoothly.";
        }
        static string Icon(PowerSource s){return s is PowerSolarPanel?"hm_sun":s is PowerGenerator?"hm_gen":"hm_batt";}
        static string Detail(PowerSource s,ref string colour){
            if(s is PowerSolarPanel){
                if(((PowerSolarPanel)s).HasLight)return N(s.LastPowerUsed)+" of "+N(s.MaxOutput)+" W";
                colour=Idle;
                return "Waiting for sunlight";
            }
            var g=s as PowerGenerator;
            if(g!=null){
                if(g.CurrentFuel<.15*g.MaxFuel)colour=Warn;
                return N(g.LastPowerUsed)+" of "+N(g.MaxOutput)+" W, fuel "+N(100.0*g.CurrentFuel/g.MaxFuel)+"%"+(g.LastPowerUsed>0?" for "+Span(g.CurrentFuel*(double)g.OutputPerFuel/g.LastPowerUsed):"");
            }
            double left=0,size=0;
            PlantPool.Cells(s,ref left,ref size);
            if(left<.2*size)colour=Warn;
            return N(s.LastPowerUsed)+" of "+N(s.MaxOutput)+" W, "+N(100*left/size)+"% charged";
        }
        static void Bar(Dictionary<string,string> d,string key,int now,int max,string note){
            d[key]=N(now)+" W";d[key+"_fill"]=Part(max==0?0:now/(double)max);d[key+"_note"]=note;
        }
        static void Sheet(Dictionary<string,string> d,List<string[]> list,int sheet){
            int sheets=Math.Max(1,(list.Count+Rows-1)/Rows);
            sheet=Math.Max(0,Math.Min(sheet,sheets-1));
            d["sheet"]=sheet.ToString();
            if(sheets>1){d["sheets"]=(sheet+1)+" / "+sheets;d["sheets_on"]="true";}
            for(int i=0;i<Rows && sheet*Rows+i<list.Count;i++){
                var r=list[sheet*Rows+i];
                string k="r"+i;
                d[k+"_on"]="true";d[k]=r[0];d[k+"_note"]=r[1];d[k+"_rgb"]=r[2];d[k+"_btn"]=r[3];d[k+"_do"]=r[4];d[k+"_icon"]=r[5];
            }
        }

        static void Meter(UtilityBook b,Commands.Participant who,string actor,Vector3i pos,Dictionary<string,string> d){
            var node=PowerManager.Instance.GetPowerItemByWorldPos(pos);
            d["title"]="SERVICE METER";
            if(node==null || node.BlockID!=HandymanMod.MeterBlock){d["next"]="This meter has no circuit yet. Run a wire to it from your plant.";return;}
            int watts,net;
            string why=SourceTick.Measure(node,out watts,out net),key=HandymanMod.Key(pos);
            d["output"]=Part(net/3000.0);
            d["watts"]=N(net)+" W";
            d["ready"]=why==null?"flowing now":why=="No metered draw"?"nothing switched on":why.ToLowerInvariant();
            d["total"]=Kwh(HandymanMod.Total(pos)).ToString("N2",CultureInfo.InvariantCulture)+" kWh";
            string installer=b.Installer(key);
            var c=b.OpenAt(key);
            bool selling=b.Runs(installer,actor),buying=c!=null && c.CustomerId==actor;
            if(selling)d["mine"]="true";
            if(selling || buying)d["trace"]=Reports.Trace(node);
            d["owner"]=installer==null?"Unknown installer":Who(b,installer);
            if(c==null){
                d["deal"]="NO CUSTOMER";d["deal_rgb"]=Idle;
                if(!selling){d["next"]="This line is not sold to anyone. Ask "+d["owner"]+" for an offer.";return;}
                d["offer_on"]="true";
                bool shut=b.Closed(key);
                if(UtilityBook.ShutOff){d["gate_on"]="true";d["gate_do"]=shut?"gate:1":"gate:0";d["gate_btn"]=shut?"TURN LINE ON":"TURN LINE OFF";}
                d["gate_note"]=shut?"This line is off":"This line is on, and nobody pays for it";
                int n=1;
                d["p0"]="Anyone";d["p0_id"]="0";
                foreach(var p in Commands.Online())if(p.Id.CombinedString!=installer && n<16){d["p"+n]=p.Name;d["p"+n+"_id"]=p.Number.ToString();n++;}
                d["people"]=n.ToString();
                d["next"]="Set a price and put this line up for sale. Customers sign up here at the meter.";
                return;
            }
            bool live=c.Status==ServiceAgreementStatus.Accepted;
            if(c.Public && !selling)buying=true; // Anyone but the seller may take it.
            d["deal"]=c.Unpaid?"OFF, NOT PAID":live?"SELLING POWER":c.Public?"FOR SALE":"OFFER WAITING";d["deal_rgb"]=c.Unpaid?Bad:live?Good:Warn;
            if(!selling && !buying){d["next"]="This line already has a customer.";return;}
            if(buying && live && !c.Unpaid)d["deal"]="BUYING POWER";
            d["deal_on"]="true";
            d["customer"]=c.Public?"Anyone":buying?"You":Who(b,c.CustomerId);
            d["price"]="About "+Hourly(c.MicroCreditsPerWattTick)+" Dukes an hour at 500 W";
            d["now"]=live?N(net*c.MicroCreditsPerWattTick/Hour/UtilityBook.Unit)+" Dukes an hour right now"+(buying && net>0 && !c.Unpaid?", lasts "+Span(Afford(b,c)/net):""):"Not billing yet";
            d["paid"]=(c.TotalMicroCredits/(double)UtilityBook.Unit).ToString("N2",CultureInfo.InvariantCulture)+" Dukes for "+Kwh(c.TotalDeliveredWattTicks).ToString("N2",CultureInfo.InvariantCulture)+" kWh";
            d["cap"]=c.LimitMicroCredits>0?"Stops at "+N(c.LimitMicroCredits/(double)UtilityBook.Unit)+" Dukes":"No spending limit";
            if(!(c.Public && buying)){d["end_btn"]=live?"END AGREEMENT":buying?"DECLINE":"STOP SELLING";d["end_do"]="!end:"+c.Number;d["end_on"]="true";}
            if(buying)d["pay_on"]="true";
            bool broke=UtilityBook.ShutOff && b.For(actor).Balance<UtilityBook.Unit;
            if(buying && !live){d["accept_on"]="true";d["accept_do"]="accept:"+c.Number;d["next"]=broke?"Add some Dukes first. You only pay for the power you use.":"Set a spending limit if you want one, then sign up.";}
            else d["next"]=c.Unpaid?buying?"Your balance is empty. Add Dukes to turn the power back on.":"The customer ran out of Dukes. The line turns on again when they pay.":!live?c.Public?"Waiting for a customer to sign up here.":"Waiting for "+d["customer"]+" to accept.":why==null?"Power is flowing and being billed.":"Connected. Billing resumes when something draws power.";
        }

        // Who runs the company, and which company this player is working for.
        static void Staff(UtilityBook b,Commands.Participant who,string actor,int sheet,Dictionary<string,string> d){
            string firm=b.Firm(actor);
            var a=b.For(firm);
            bool own=firm==actor;
            d["title"]=a.Company==null?"YOUR COMPANY":a.Company.ToUpperInvariant();
            var firms=b.Firms(actor);
            // Your own company stays on top. Past six, /hm work <company> reaches the rest.
            for(int i=0;i<Math.Min(Rows,firms.Length);i++){
                string k="f"+i,id=firms[i],name=b.For(id).Company;
                bool now=id==firm,mine=id==actor;
                d[k+"_on"]="true";
                d[k]=name??"Your own company";d[k+"_icon"]="ui_game_symbol_electric_power";
                d[k+"_note"]=(mine?"You own it":"You are an admin. Owner: "+(Named(id)??"offline"))+(now?", working here":"");
                d[k+"_rgb"]=now?Good:Idle;
                if(!now){d[k+"_btn"]="WORK HERE";d[k+"_do"]=mine?"home":"work:"+name;}
                else if(!mine){d[k+"_btn"]="LEAVE";d[k+"_do"]="!leave:"+name;}
            }
            d["firms"]=firms.Length+(firms.Length==1?" company":" companies");
            var list=new List<string[]>();
            foreach(var m in a.Admins){
                string online=Named(m.Player);
                list.Add(new[]{online??m.Name,online!=null?"Online":"Offline",online!=null?Good:Idle,own?"REMOVE":"",own?"!fire:"+m.Player:"","hm_admin"});
            }
            Sheet(d,list,sheet);
            d["list"]=a.Admins.Count==0?"No admins yet":a.Admins.Count+" of "+UtilityBook.StaffLimit+" admins";
            if(!own){d["next"]="Only the owner can add or remove admins. The owner's Dukes stay theirs.";return;}
            d["own_on"]="true";
            int n=0;
            foreach(var p in Commands.Online()){
                string id=p.Id.CombinedString;
                if(b.Runs(actor,id) || n>=16)continue;
                d["p"+n]=p.Name;d["p"+n+"_id"]=p.Number.ToString();n++;
            }
            d["people"]=n.ToString();
            d["next"]=n==0?"Players must be online to be added.":"Admins can run your plants, breakers, meters and customers. They cannot touch your Dukes.";
        }
        static string Named(string id){foreach(var p in Commands.Online())if(p.Id.CombinedString==id)return p.Name;return null;}

        static readonly string[] Ranks={"APPRENTICE","LINE WORKER","OPERATOR","PLANT ENGINEER","GRID CHIEF"};
        static readonly double[] Steps={0,1,10,50,200};
        static void Company(UtilityBook b,string player,int sheet,Dictionary<string,string> d){
            string actor=b.Firm(player); // The company being worked for. What its owner buys at home stays private.
            bool own=actor==player;
            var me=b.For(actor);
            if(own)d["own_on"]="true";
            d["staff_btn"]="ADMINS"+(me.Admins.Count==0?"":" "+me.Admins.Count);
            d["title"]=me.Company==null?"YOUR COMPANY":me.Company.ToUpperInvariant();
            var sales=b.Contracts.Where(c=>c.OwnerId==actor).ToArray();
            var buys=b.Contracts.Where(c=>c.CustomerId==actor).ToArray();
            double kwh=Kwh(sales.Sum(c=>c.TotalDeliveredWattTicks));
            int rank=0;
            while(rank+1<Steps.Length && kwh>=Steps[rank+1])rank++;
            d["rank"]=Ranks[rank];
            d["rank_no"]="GRADE "+(rank+1);
            d["rank_fill"]=Part(rank+1==Steps.Length?1:(kwh-Steps[rank])/(Steps[rank+1]-Steps[rank]));
            d["rank_note"]=rank+1==Steps.Length?"Top grade reached":(Steps[rank+1]-kwh).ToString("N1",CultureInfo.InvariantCulture)+" kWh sold to reach "+Ranks[rank+1].ToLowerInvariant();
            d["sold"]=kwh.ToString("N2",CultureInfo.InvariantCulture)+" kWh";
            d["earned"]=N(sales.Sum(c=>c.TotalMicroCredits)/(double)UtilityBook.Unit);
            d["spent"]=!own?"Private":N(buys.Sum(c=>c.TotalMicroCredits)/(double)UtilityBook.Unit);
            d["customers"]=sales.Where(c=>c.Status==ServiceAgreementStatus.Accepted).Select(c=>c.CustomerId).Distinct().Count().ToString();

            var sources=b.Units.Where(u=>u.Owner==actor).Select(PlantOperations.Resolve).Where(s=>s!=null).ToArray();
            var goals=new[]{
                sources.Any(PlantPool.IsBoard),sources.Any(s=>!PlantPool.IsBoard(s)),
                sources.Any(s=>s is PowerSolarPanel) && sources.Any(s=>s is PowerBatteryBank) && sources.Any(s=>s is PowerGenerator && !PlantPool.IsBoard(s)),
                kwh>0 || sources.Any(s=>s.LastPowerUsed>0),sales.Any(c=>c.Status==ServiceAgreementStatus.Accepted || c.TotalDeliveredWattTicks>0),kwh>=1,
                b.Projects.Any(p=>p.Owner==actor && p.Unit!=null)};
            var text=new[]{"Build a switchboard","Wire a machine to it","Combine sun, battery and generator","Send power down a line","Sign your first customer","Sell 1 kWh","Revive a power station"};
            var help=new[]{"Craft a switchboard, place it and open it.","Run a wire from a generator, solar array or battery rack to the switchboard.","Wire all three kinds of machine to one plant.","Wire a light or a meter to your switchboard and switch it on.","Put a meter on a line, open it and set a price. Customers sign up at the meter.","Keep a customer supplied. 500 W takes about two hours.",
                "Finish a Restore Power job at an electric company. Stand by its running generator and press REPORT."};
            int first=-1;
            for(int i=0;i<Goals;i++){
                d["g"+i]=text[i];
                d["g"+i+"_icon"]=goals[i]?"hm_done":"hm_todo";
                if(!goals[i] && first<0)first=i;
                d["g"+i+"_rgb"]=goals[i]?Good:first==i?Warn:Idle;
            }
            d["goals"]=goals.Count(g=>g)+" of "+Goals+" done";
            d["next"]=first<0?"Every job is done. The county runs on you.":"Next job: "+help[first];

            var list=new List<string[]>();
            foreach(var c in b.Contracts.Where(c=>c.OwnerId==actor || own && c.CustomerId==actor).OrderBy(c=>c.Status==ServiceAgreementStatus.Cancelled).ThenByDescending(c=>c.Number)){
                bool sell=c.OwnerId==actor,live=c.Status==ServiceAgreementStatus.Accepted,gone=c.Status==ServiceAgreementStatus.Cancelled;
                string sum=N(c.TotalMicroCredits/(double)UtilityBook.Unit)+" Dukes";
                list.Add(new[]{sell && c.CustomerId==null?"For sale":(sell?"To ":"From ")+Who(b,sell?c.CustomerId:c.OwnerId),gone?"Closed, "+sum:c.Unpaid?"Off, not paid":live?(sell?"Earned ":"Paid ")+sum:sell?c.Public?"Waiting for a customer":"Waiting for an answer":"About "+Hourly(c.MicroCreditsPerWattTick)+" an hour at 500 W",
                    gone?Idle:c.Unpaid?Bad:live?Good:Warn,gone?"":live || sell?"END":"ACCEPT",gone?"":live || sell?"!end:"+c.Number:"!accept:"+c.Number,"hm_deal"});
            }
            Sheet(d,list,sheet);
            d["list"]=list.Count==0?"No agreements yet":list.Count+" agreement"+(list.Count==1?"":"s");
        }
    }
}
