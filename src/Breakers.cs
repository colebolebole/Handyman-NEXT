using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace Handyman {
    // Breakers sit where a switchboard or wall panel hands power to each of its wires.
    static class Breakers {
        sealed class Line {internal int watts,over;}
        static readonly Dictionary<PowerItem,Line> lines=new Dictionary<PowerItem,Line>();
        static readonly HashSet<PowerItem> panels=new HashSet<PowerItem>();
        static UtilityBook last; // Breakers stay as they were if accounting is suspended.
        static UtilityBook Book {get{return HandymanMod.Book??last;}}
        internal static void Reset(){lines.Clear();panels.Clear();last=HandymanMod.Book;}

        internal static bool IsWallPanel(PowerItem i){return i!=null && HandymanMod.PanelBlock>0 && i.BlockID==HandymanMod.PanelBlock;}
        internal static bool Has(PowerItem i){return IsWallPanel(i) || PlantPool.IsBoard(i);}
        internal static string Key(PowerItem i){return HandymanMod.Key(i.Position);}
        internal static Breaker Of(PowerItem child){
            var book=Book;
            return book==null || book.Breakers.Count==0 || child.Parent==null?null:book.BreakerAt(Key(child.Parent),Key(child));
        }
        internal static bool Open(PowerItem child){var b=Of(child);return b!=null && b.Open;}
        internal static string Label(PowerItem child){
            var b=Of(child);
            return b!=null && b.Name!=null?b.Name:"Line "+(child.Parent.Children.IndexOf(child)+1);
        }
        static bool Live(PowerItem panel){var s=panel as PowerSource;return s==null?panel.IsPowered:s.IsOn;}
        internal static int Watts(PowerItem child){
            Line l;
            return Live(child.Parent) && !Open(child) && lines.TryGetValue(child,out l)?l.watts:0;
        }
        static Line State(PowerItem child){
            Line l;
            if(!lines.TryGetValue(child,out l))lines.Add(child,l=new Line());
            return l;
        }
        internal static void Feed(PowerItem child,ref ushort left){
            var line=State(child);
            if(Open(child)){child.HandleDisconnect();line.watts=0;return;}
            ushort had=left;
            child.HandlePowerReceived(ref left);
            line.watts=had-left;
        }
        static PowerSource Feeder(PowerItem i){
            for(int depth=0;(i=i.Parent)!=null && depth<65535;depth++)if(i is PowerSource)return (PowerSource)i;
            return null;
        }
        // Runs before a source update is measured. A trip has to force a fresh traversal.
        internal static void Tick(PowerSource source){
            if(!source.IsOn || HandymanMod.Book==null)return;
            last=HandymanMod.Book;
            if(last.Breakers.Count==0)return;
            if(PlantPool.IsBoard(source))Check(source);
            foreach(var p in panels)if(Feeder(p)==source)Check(p);
        }
        static void Check(PowerItem panel){
            foreach(var child in panel.Children){
                var b=Of(child);
                var line=State(child);
                if(b==null || b.Limit==0 || b.Open || !Live(panel)){line.over=0;continue;}
                if(!BreakerMath.Step(ref line.over,line.watts,b.Limit))continue;
                last.TripLine(b.Panel,b.Line,line.watts,Label(child),Place(last,panel),OwnerOf(last,panel));
                HandymanMod.Changed=true;
                panel.SendHasLocalChangesToRoot();
            }
        }
        internal static string OwnerOf(UtilityBook b,PowerItem panel){var p=panel.Position;var u=b.Units.FirstOrDefault(n=>n.At(p.x,p.y,p.z));return u!=null?u.Owner:b.MachineOwner(p.x,p.y,p.z);}
        internal static string Place(UtilityBook b,PowerItem panel){
            var p=panel.Position;
            var u=b.Units.FirstOrDefault(n=>n.At(p.x,p.y,p.z));
            return u==null?(IsWallPanel(panel)?"the breaker panel at ":"the switchboard at ")+Key(panel):u.Name;
        }
        // A plant answers to its company. A wall panel also answers to the owner's allies, who share the house.
        internal static bool May(UtilityBook b,PowerItem panel,string actor){
            string owner=OwnerOf(b,panel);
            if(owner==null || b.Runs(owner,actor))return owner!=null;
            return IsWallPanel(panel) && Friend(owner,actor);
        }
        // The owner, or someone on the owner's ally list.
        internal static bool Friend(string owner,string actor){
            if(owner==actor)return owner!=null;
            if(owner==null || actor==null || GameManager.Instance==null)return false;
            var all=GameManager.Instance.GetPersistentPlayerList();
            var data=all==null?null:all.GetPlayerData(PlatformUserIdentifierAbs.FromCombinedString(owner,false));
            var other=PlatformUserIdentifierAbs.FromCombinedString(actor,false);
            return data!=null && other!=null && data.IsAlly(other);
        }
        // Forget lines that were unwired, so a new wire never starts out tripped.
        internal static bool Prune(UtilityBook book){
            foreach(var p in lines.Keys.Where(c=>c.Parent==null).ToArray())lines.Remove(p);
            panels.RemoveWhere(p=>PowerManager.Instance.GetPowerItemByWorldPos(p.Position)!=p);
            return book.DropBreakers(b=>{
                if(book.Parked(b))return false;
                var child=HandymanMod.MeterNode(b.Line);
                return child==null || !Has(child.Parent) || Key(child.Parent)!=b.Panel;
            });
        }

        [HarmonyPatch(typeof(PowerItem),"HandlePowerReceived")]
        static class WallPanel {
            static bool Prefix(PowerItem __instance,ref ushort __0){
                if(!IsWallPanel(__instance))return true;
                panels.Add(__instance);
                ushort take=Math.Min(__0,__instance.RequiredPower);
                bool on=take==__instance.RequiredPower;
                if(on!=__instance.isPowered){
                    __instance.isPowered=on;
                    __instance.IsPoweredChanged(on);
                    if(__instance.TileEntity!=null)__instance.TileEntity.SetModified();
                }
                __0-=take;
                foreach(var child in __instance.Children){
                    if(on && __0>0)Feed(child,ref __0);
                    else{child.HandleDisconnect();State(child).watts=0;}
                }
                return false;
            }
        }
    }
}
