using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Handyman {
    public static class PlantOperations {
        public static void Register(UtilityBook book,World world,Vector3i pos,PlatformUserIdentifierAbs actor,string name,string owner=null) {
            var tile=world.GetTileEntity(pos) as TileEntityPowerSource;
            owner=owner??(actor==null?null:actor.CombinedString);
            if(tile==null || actor==null || !book.Runs(owner,actor.CombinedString) || !book.Runs(OwnerOf(tile),actor.CombinedString))
                throw new InvalidOperationException("Only the owner of this power source can register it.");
            var node=PowerManager.Instance.GetPowerItemByWorldPos(pos) as PowerSource;
            if(node==null || !HandymanMod.PlantBlock(world.GetBlock(pos).type))throw new InvalidOperationException("Only Handyman-NEXT plant equipment can be registered.");
            if(!book.Runs(owner,OwnerOf(tile)))throw new InvalidOperationException("That machine belongs to someone outside "+(book.For(owner).Company??"this company")+".");
            var board=Board(book,owner,name);
            if(PlantPool.IsBoard(node)){
                if(board!=null)throw new InvalidOperationException("This plant already has a switchboard.");
            }else if(board!=null && !PlantPool.InRange(board,node))
                throw new InvalidOperationException("Too far from the switchboard. Build within "+PlantPool.Range+" m of it.");
            book.RegisterUnit(owner,name,pos.x,pos.y,pos.z);
            PlantPool.Invalidate();
            if(PlantPool.IsBoard(node))node.IsOn=true;
        }
        static PowerGenerator Board(UtilityBook book,string owner,string name){
            return book.Plant(owner,name).Select(Resolve).FirstOrDefault(PlantPool.IsBoard) as PowerGenerator;
        }
        internal static Vector3i At(PlantUnit u){return new Vector3i(u.X,u.Y,u.Z);}
        // Where a machine's wire ends: the machine it runs through, or the switchboard. Null when there is nothing to show.
        internal static string WireEnd(UtilityBook b,PlantUnit u){
            if(HandymanMod.SwitchBlock<=0)return null;
            var node=Resolve(u);
            if(node==null || PlantPool.IsBoard(node))return null;
            if(u.Wire!=null)return u.Wire;
            var board=Board(b,u.Owner,u.Name);
            return board==null?null:HandymanMod.Key(board.Position);
        }
        // Plants from before wires were visible: run each machine's wire through its nearest neighbour on the way to the switchboard.
        public static void Neaten(UtilityBook b){
            foreach(var hub in b.Units.Where(u=>PlantPool.IsBoard(Resolve(u))).ToArray()){
                var done=new List<PlantUnit>{hub};
                foreach(var u in b.Plant(hub.Owner,hub.Name).Where(u=>u!=hub && !PlantPool.IsBoard(Resolve(u))).OrderBy(u=>Gap(u,hub)).ToArray()){
                    var near=done.OrderBy(n=>Gap(n,u)).First();
                    u.Wire=near==hub?null:HandymanMod.Key(At(near));
                    done.Add(u);
                }
            }
        }
        static float Gap(PlantUnit a,PlantUnit b){return (At(a)-At(b)).ToVector3().sqrMagnitude;}
        // A wire pulled between two plant machines, in either direction.
        public static string Connect(UtilityBook b,World world,PlatformUserIdentifierAbs actor,string player,Vector3i one,Vector3i two){
            string me=actor.CombinedString;
            var a=Mine(one,me);var c=Mine(two,me);
            bool boardA=PlantPool.IsBoard(a),boardC=PlantPool.IsBoard(c);
            if(boardA && boardC)throw new InvalidOperationException("Two switchboards cannot feed each other. Wire each machine to one of them.");
            if(Vector3.Distance(one.ToVector3(),two.ToVector3())>PlantPool.Range)throw new InvalidOperationException("That wire is too long. The limit is "+PlantPool.Range+" m.");
            Func<PowerSource,PlantUnit> unit=s=>b.Units.FirstOrDefault(u=>At(u)==s.Position);
            var ua=unit(a);var uc=unit(c);
            PowerSource hub=boardA?a:boardC?c:ua!=null?a:uc!=null?c:null;
            if(hub==null)throw new InvalidOperationException("Start at the switchboard, or at a machine already wired to it.");
            var add=hub==a?c:a;
            var known=add==a?ua:uc;
            if(!PlantPool.IsBoard(hub) && ua!=null && uc!=null)throw new InvalidOperationException("Both machines are already connected.");
            if(add.Parent!=null || add.Children.Count>0)throw new InvalidOperationException("That machine has its own wires to other things. Cut those first.");
            var home=unit(hub);
            if(home==null){
                string firm=StartFor(b,hub.TileEntity as TileEntityPowerSource,me);
                b.Company(firm,player);
                Register(b,world,hub.Position,actor,b.NewPlant(firm),firm);
                home=unit(hub);
            }
            string wire=PlantPool.IsBoard(hub)?null:HandymanMod.Key(hub.Position);
            if(known!=null){
                if(known.Owner!=home.Owner || !String.Equals(known.Name,home.Name,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("That machine belongs to "+known.Name+". Cut its wire first.");
                if(known.Wire==wire)return "Already connected.";
                known.Wire=wire;
                return "Wire moved.";
            }
            Register(b,world,add.Position,actor,home.Name,home.Owner);
            unit(add).Wire=wire;
            return null;
        }
        static PowerSource Mine(Vector3i p,string actor){
            var s=PowerManager.Instance.GetPowerItemByWorldPos(p) as PowerSource;
            var tile=s==null?null:s.TileEntity as TileEntityPowerSource;
            if(tile==null || !HandymanMod.PlantBlock(s.BlockID))throw new InvalidOperationException("That machine cannot join a plant.");
            if(!HandymanMod.Book.Runs(FirmOf(tile),actor))throw new InvalidOperationException("Both machines must be yours, or belong to a company you run.");
            return s;
        }
        internal static string OwnerOf(TileEntityPowerSource tile){
            var known=tile.GetOwner();
            if(known!=null)return known.CombinedString;
            var p=tile.ToWorldPos();
            return HandymanMod.Book==null?null:HandymanMod.Book.MachineOwner(p.x,p.y,p.z);
        }
        // The company a machine works for: its plant's owner, or whoever placed it.
        internal static string FirmOf(TileEntityPowerSource tile){
            var p=tile.ToWorldPos();
            var u=HandymanMod.Book==null?null:HandymanMod.Book.Units.FirstOrDefault(n=>n.At(p.x,p.y,p.z));
            return u!=null?u.Owner:OwnerOf(tile);
        }
        // A new plant belongs to the company its builder is working for, when that company may use the machine.
        internal static string StartFor(UtilityBook b,TileEntityPowerSource tile,string actor){
            string firm=b.Firm(actor),placed=OwnerOf(tile);
            return b.Runs(firm,placed)?firm:placed;
        }
        internal static PowerSource Resolve(PlantUnit unit){
            var p=new Vector3i(unit.X,unit.Y,unit.Z);
            var g=PowerManager.Instance.GetPowerItemByWorldPos(p) as PowerSource;
            if(g==null || !HandymanMod.PlantBlock(g.BlockID))return null;
            var tile=g.TileEntity as TileEntityPowerSource;
            if(tile!=null && HandymanMod.Book!=null && !HandymanMod.Book.Runs(unit.Owner,OwnerOf(tile)))return null; // Placed by someone who left.
            return g;
        }
        static int Available(PowerSource s){
            if(PlantPool.IsBoard(s))return !s.IsOn || s.Children.Count>=9?0:Math.Max(0,PlantPool.Budget((PowerGenerator)s)-s.LastPowerUsed);
            // Wiring a load to a pooled source would take it out of the pool.
            var g=s as PowerGenerator;
            if(g==null || PlantPool.Owns(g) || !g.IsOn || g.CurrentFuel==0 || g.Children.Count>=9)return 0;
            if(RemainingUpdates(g)==0)return 0;
            return Math.Max(0,g.MaxOutput-g.LastPowerUsed);
        }
        // The last refill trips ShouldAutoTurnOff before it can feed the line.
        // The industrial buffer can always supply a full tick between refills.
        public static long RemainingUpdates(PowerGenerator g){
            if(!g.IsOn || g.CurrentFuel==0)return 0;
            int refill=(int)g.OutputPerFuel;
            if(refill<=0 || refill!=g.OutputPerFuel || g.MaxPower-refill<g.MaxOutput ||
                refill<g.MaxOutput || g.CurrentPower>g.MaxPower)return -1;
            long usable=g.CurrentPower+(long)g.CurrentFuel*refill-g.MaxPower;
            if(usable<=0)return 0;
            int draw=g.LastPowerUsed;
            return draw==0 ? -1 : (usable+draw-1)/draw;
        }
        public static bool WatchFuel(UtilityBook book){
            bool changed=false;
            foreach(var unit in book.Units){
                var g=Resolve(unit) as PowerGenerator;
                if(g!=null && !PlantPool.IsBoard(g) && book.ObserveFuel(unit,g.IsOn,g.CurrentFuel,RemainingUpdates(g)))changed=true;
            }
            return changed;
        }
        static string FuelReport(PowerGenerator g){
            if(g.CurrentFuel==0)return "empty, refuel";
            if(!g.IsOn)return "off";
            long ticks=RemainingUpdates(g);
            if(ticks==0)return "refuel before next update";
            if(ticks<0)return g.LastPowerUsed==0?"idle":"on";
            return "on, ~"+ticks+" updates at this load";
        }
        public static string Plan(UtilityBook book,string actor,string name,string[] loads){
            var board=Board(book,actor,name);
            // Offline sources stay in the list. Bank numbers must match /hm plant.
            var banks=board==null?book.Plant(actor,name).Select(Resolve).ToArray():new PowerSource[]{board};
            return PlanPreview.Describe(banks.Select(Available).ToArray(),loads,banks.Select(g=>g==null?0:Math.Max(0,9-g.Children.Count)).ToArray());
        }
        public static string Bank(UtilityBook book,string actor,string name,int number){
            var units=book.Plant(actor,name).ToArray();
            if(number<1 || number>units.Length)throw new InvalidOperationException("No bank at that index. Check /hm plant <name>.");
            var unit=units[number-1];
            var g=Resolve(unit);
            string prefix="B"+number+" at "+unit.X+","+unit.Y+","+unit.Z;
            if(g==null)return prefix+" unavailable.";
            if(PlantPool.IsBoard(g))return prefix+" switchboard | "+PlantPool.Describe((PowerGenerator)g)+" | "+g.Children.Count+"/9 wires.";
            string role=PlantPool.Owns(g)?" | feeding switchboard":"";
            var engine=g as PowerGenerator;
            if(engine==null)return prefix+(g is PowerSolarPanel?" solar | ":" battery | ")+(g.IsOn?"on":"off")+" | "+g.LastPowerUsed+"/"+g.MaxOutput+" W"+role+".";
            if(role!="")return prefix+" | "+FuelReport(engine)+" | fuel "+engine.CurrentFuel+" | "+g.LastPowerUsed+"/"+g.MaxOutput+" W"+role+".";
            return prefix+" | "+FuelReport(engine)+" | fuel "+engine.CurrentFuel+" | "+g.LastPowerUsed+"/"+g.MaxOutput+" W | "+g.Children.Count+"/9 wires | "+Available(g)+" W for new direct loads.";
        }
        public static string Summary(UtilityBook book,string actor,string name) {
            int banks=0,running=0,unavailable=0,empty=0;
            long rated=0,draw=0,online=0,fuel=0;
            var board=Board(book,actor,name);
            foreach(var unit in book.Plant(actor,name)){
                var g=Resolve(unit);
                if(g!=null && g==board)continue;
                banks++;
                if(g==null){unavailable++;continue;}
                rated+=g.MaxOutput;
                var engine=g as PowerGenerator;
                if(engine!=null){fuel+=engine.CurrentFuel;if(engine.CurrentFuel==0)empty++;}
                if(!g.IsOn)continue;
                running++;online+=g.MaxOutput;draw+=g.LastPowerUsed;
            }
            if(board!=null)return name+" | pooled | "+PlantPool.Describe(board)+" | "+running+"/"+banks+" sources on | fuel "+fuel+" | "+empty+" empty, "+unavailable+" missing.";
            if(banks==0)throw new InvalidOperationException("No matching plant. Check /hm plants.");
            return name+" | "+running+"/"+banks+" running | "+draw+" W drawn, "+online+" W switched on, "+rated+" W installed | fuel "+fuel+" | "+empty+" empty, "+unavailable+" missing. Independent lines.";
        }
    }

    [HarmonyPatch(typeof(TileEntityPowerSource),"SetOwner")]
    static class OwnerSet {
        static void Postfix(TileEntityPowerSource __instance,PlatformUserIdentifierAbs __0){
            var b=HandymanMod.Book;
            if(b==null || __0==null || __instance.GetChunk()==null)return;
            var p=__instance.ToWorldPos();
            if(!HandymanMod.PlantBlock(__instance.GetChunk().GetBlock(__instance.localChunkPos).type))return;
            b.RecordOwner(p.x,p.y,p.z,__0.CombinedString);
            HandymanMod.Changed=true;
        }
    }

    [HarmonyPatch(typeof(BlockPowerSource),"OnBlockRemoved")]
    static class BankGone {
        static void Prefix(Vector3i __2,BlockValue __3){
            var b=HandymanMod.Book;
            if(b==null || __3.ischild)return;
            if(b.ForgetOwner(__2.x,__2.y,__2.z))HandymanMod.Changed=true;
            string at=HandymanMod.Key(__2);
            if(b.DropBreakers(l=>l.Panel==at))HandymanMod.Changed=true;
            if(b.DestroyUnit(__2.x,__2.y,__2.z)){
                PlantPool.Invalidate();
                HandymanMod.Flush();
            }
        }
    }
}
