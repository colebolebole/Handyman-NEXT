using System;
using System.Linq;
using UnityEngine;

namespace Handyman {
    public static class StationWork {
        public static string Inspect(UtilityBook book,string actor,World world,Vector3 player){
            var site=world.GetPOIAtPosition(player);
            if(site==null || !(site.name.StartsWith("utility_electric_co_01.",StringComparison.Ordinal) || site.name.StartsWith("utility_electric_co_02.",StringComparison.Ordinal)))
                throw new InvalidOperationException("Inspect a generator at an Electric Company or Hybrid Energy site.");
            var min=site.boundingBoxPosition;
            var size=site.boundingBoxSize;
            int x=Mathf.FloorToInt(player.x),y=Mathf.FloorToInt(player.y),z=Mathf.FloorToInt(player.z);
            for(int i=Math.Max(min.x,x-5);i<=Math.Min(min.x+size.x-1,x+5);i++)
            for(int j=Math.Max(min.y,y-5);j<=Math.Min(min.y+size.y-1,y+5);j++)
            for(int k=Math.Max(min.z,z-5);k<=Math.Min(min.z+size.z-1,z+5);k++){
                if(Vector3.Distance(player,new Vector3(i+.5f,j+.5f,k+.5f))>5)continue;
                var block=world.GetBlock(i,j,k);
                if(block.ischild || !(block.Block is BlockQuestActivate))continue;
                var name=block.Block.GetBlockName();
                if(name!="questGeneratorSmall" && name!="questGeneratorLarge")continue;
                if(block.meta2!=(byte)QuestGeneratorController.GeneratorStates.On)continue;
                var r=book.Inspect(actor,site.name.Split('.')[0]+"@"+min.x+","+min.z,min.x,min.z,size.x,size.z);
                return r.Site+" | restart observed. Register a fueled external bank and attach a live service meter. Use /hm commission beside the bank.";
            }
            throw new InvalidOperationException("Stand within 5 m of a generator switched on during Restore Power. Idle scenery does not count.");
        }
        static bool Live(UtilityBook book,string actor,PowerGenerator g,Restoration site){
            if(g==null || (g.BlockID!=HandymanMod.GeneratorBlock && !PlantPool.IsBoard(g)) || !g.IsOn || g.CurrentFuel==0 || g.LastPowerUsed==0)return false;
            foreach(var child in g.Children){
                if(site.InResetChunk(child.Position.x,child.Position.z))continue;
                if(child.BlockID!=HandymanMod.MeterBlock || !child.IsPowered || !child.Children.Any(c=>c.IsPowered && !site.InResetChunk(c.Position.x,c.Position.z)))continue;
                string key=HandymanMod.Key(child.Position);
                if(book.Sites.Any(s=>s.Owner==actor && s.Meter==key))return true;
            }
            return false;
        }
        public static string Commission(UtilityBook book,string actor,Vector3i pos){
            var g=PowerManager.Instance.GetPowerItemByWorldPos(pos) as PowerGenerator;
            var te=g==null?null:g.TileEntity as TileEntityPowerSource;
            if(te==null || PlantOperations.FirmOf(te)!=actor)throw new InvalidOperationException("Stand beside your industrial bank or switchboard.");
            var site=book.Candidate(actor,pos.x,pos.y,pos.z);
            if(!site.ClearOfReset(pos.x,pos.z))throw new InvalidOperationException("Part of this machine sits in a reset chunk. Move it at least one block farther out.");
            if(!Live(book,actor,g,site))throw new InvalidOperationException("Fuel and run the bank. Wire it directly to your meter with a powered load outside reset chunks.");
            var r=book.Connect(actor,pos.x,pos.y,pos.z);
            return r.Site+" | commissioned. Exterior service is live.";
        }
        // One button for the whole job: inspect first, then report the machine that took over.
        public static string Next(UtilityBook book,string actor,string name,World world,Vector3 player){
            var open=book.Projects.FirstOrDefault(p=>p.Owner==actor && p.Unit==null);
            if(open==null){book.Company(actor,name);Inspect(book,actor,world,player);return "Restart recorded. Now build a fuelled generator or switchboard outside, wired to a meter that feeds something, and press this again beside it.";}
            var near=PowerManager.Instance.PowerSources.Where(s=>(s.BlockID==HandymanMod.GeneratorBlock || PlantPool.IsBoard(s)) && Vector3.Distance(s.Position.ToVector3(),player)<8).OrderBy(s=>Vector3.Distance(s.Position.ToVector3(),player)).FirstOrDefault();
            if(near==null)throw new InvalidOperationException("Stand beside the generator or switchboard that powers "+open.Site+".");
            Commission(book,actor,near.Position);
            return "Station back in service. Well done.";
        }
        public static string Status(UtilityBook book,string actor,int number){
            var projects=book.Projects.Where(project=>project.Owner==actor).ToList();
            if(projects.Count==0)return "No inspections yet. Find a restarted generator at an electric company and use /hm inspect.";
            if(number<1 || number>projects.Count)throw new InvalidOperationException("Use /hm site 1 through "+projects.Count+".");
            var r=projects[number-1];
            string state="inspection recorded, waiting for bank";
            if(r.Unit!=null){
                var unit=book.Units.FirstOrDefault(u=>u.Owner==actor && HandymanMod.Key(new Vector3i(u.X,u.Y,u.Z))==r.Unit);
                var g=unit==null?null:PowerManager.Instance.GetPowerItemByWorldPos(new Vector3i(unit.X,unit.Y,unit.Z)) as PowerGenerator;
                state=r.Unit+(Live(book,actor,g,r)?" serving":" offline");
            }
            return number+"/"+projects.Count+" "+r.Site+" | "+state;
        }
    }
}
