using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace Handyman {
    // Storms can bring down long lines, and blasts or smashed ceilings break ducts. Server only. The rule HmHazards turns this off.
    static class Hazards {
        internal static bool On;
        static int pole;
        static readonly HashSet<string> storms=new HashSet<string>();
        static readonly List<Vector3i> smashed=new List<Vector3i>();
        static readonly List<KeyValuePair<float,PowerItem>> falling=new List<KeyValuePair<float,PowerItem>>();
        internal static void Reset(){
            storms.Clear();smashed.Clear();falling.Clear();
            On=MeterGate.Rule("HmHazards");
            pole=Block.GetBlockValue("hmTransmissionPole").type;
        }
        // Short spans hold. A 100 m span has about one chance in five each storm.
        internal static double Chance(double metres){return metres<20?0:Math.Min(.2,metres/100*.2);}
        internal static bool Span(PowerItem i){return i.Parent!=null && (i.BlockID==pole || i.Parent.BlockID==pole);}
        static double Length(PowerItem i){return Vector3.Distance(i.Position.ToVector3(),i.Parent.Position.ToVector3());}
        internal static void Tick(){
            var w=GameManager.Instance.World;
            if(w==null || HandymanMod.Book==null)return;
            if(smashed.Count>0){
                var list=smashed.ToArray();smashed.Clear();
                foreach(var p in list)if(w.GetBlock(p).isair)Climate.Smashed(p);
            }
            if(!On || WeatherManager.Instance==null)return;
            foreach(var b in WeatherManager.Instance.biomeWeather){
                string name=b.biomeDefinition==null?null:b.biomeDefinition.m_sBiomeName;
                if(name==null)continue;
                if(b.stormState<2)storms.Remove(name);
                else if(storms.Add(name))Roll(w,name);
            }
            for(int i=falling.Count-1;i>=0;i--)if(Time.time>=falling[i].Key){
                var line=falling[i].Value;falling.RemoveAt(i);
                if(PowerManager.Instance.GetPowerItemByWorldPos(line.Position)==line && Span(line))Fall(line);
            }
        }
        // At most one line for each supply in a storm, so nobody comes home to a grid in pieces.
        static void Roll(World w,string biome){
            var hit=new HashSet<PowerItem>();
            foreach(var i in PowerManager.Instance.PowerItemDictionary.Values.Where(Span).OrderBy(x=>UnityEngine.Random.value).ToArray()){
                var land=w.GetBiome(i.Position.x,i.Position.z);
                if(land==null || land.m_sBiomeName!=biome || UnityEngine.Random.value>=Chance(Length(i)) || !hit.Add(i.GetRoot()))continue;
                falling.Add(new KeyValuePair<float,PowerItem>(Time.time+UnityEngine.Random.Range(10f,60f),i));
            }
        }
        internal static void Fall(PowerItem line){
            var from=line.Parent;
            var root=line.GetRoot();
            string owner=HandymanMod.Book.MachineOwner(root.Position.x,root.Position.y,root.Position.z);
            var source=root.TileEntity as TileEntityPowerSource;
            if(source!=null)owner=PlantOperations.FirmOf(source);
            line.RemoveSelfFromParent();
            var tile=from.TileEntity;
            if(tile!=null){tile.CreateWireDataFromPowerItem();tile.SendWireData();tile.RemoveWires();tile.DrawWires();}
            Debug.Log("[Handyman] A storm brought down the line from "+HandymanMod.Key(from.Position)+" to "+HandymanMod.Key(line.Position));
            if(owner!=null)HandymanMod.Book.Tell(owner,"The storm brought down your line between "+HandymanMod.Key(from.Position)+" and "+HandymanMod.Key(line.Position)+". Reconnect it with the Transmission Wire Tool.");
            HandymanMod.Changed=true;
        }
        internal static bool Any(){
            var i=PowerManager.Instance.PowerItemDictionary.Values.FirstOrDefault(Span);
            if(i==null)return false;
            Fall(i);return true;
        }
        [HarmonyPatch(typeof(GameManager),"explode")]
        static class Blast {
            static void Postfix(Vector3 __0,ExplosionData __3){
                try{Climate.Blast(__0,Math.Max(1,__3.BlockRadius));}
                catch(Exception e){Debug.LogWarning("[Handyman] Ducts ignored a blast. "+e);}
            }
        }
        // Damage only. Picking up or upgrading a block leaves ducts alone.
        [HarmonyPatch(typeof(Block),"OnBlockDestroyedBy")]
        static class Smash {
            static void Postfix(BlockValueRef __1){if(On && HandymanMod.Book!=null && HandymanMod.Book.Climate.Count>0 && smashed.Count<500)smashed.Add(Position(__1));}
        }
        static Vector3i Position(BlockValueRef r){return r.BlockPosition;}
    }

    [Preserve]
    public class ConsoleCmdHmStorm:ConsoleCmdAbstract {
        public override string[] getCommands(){return new[]{"hmstorm"};}
        public override string getDescription(){return "Brings down one transmission line, as a storm would";}
        public override string getHelp(){return "hmstorm brings down one span between transmission poles, to practise repairs.";}
        public override void Execute(List<string> args,CommandSenderInfo sender){
            var console=SingletonMonoBehaviour<SdtdConsole>.Instance;
            console.Output(HandymanMod.Book==null?"This is not the server.":Hazards.Any()?"One line is down.":"There are no transmission lines.");
        }
    }
}
