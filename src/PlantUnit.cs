using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Handyman {
    public class PlantUnit {
        public int X,Y,Z;
        public string Owner,Name;
        public FuelWatch Fuel;
        public int WarnedFuel;
        // Input already paid toward the next battery charge step.
        public int Charge;
        public string Wire; // The machine this one is wired through, or null when it runs straight to the switchboard.
        public bool At(int x,int y,int z){return X==x && Y==y && Z==z;}
    }

    // The game forgets who placed a power source once its chunk unloads.
    public class PlacedMachine {
        public int X,Y,Z;
        public string Owner;
    }

    public sealed partial class UtilityBook {
        public List<PlacedMachine> Machines=new List<PlacedMachine>();
        readonly Dictionary<string,PlacedMachine> machines=new Dictionary<string,PlacedMachine>();
        static string Spot(int x,int y,int z){return x+","+y+","+z;}
        public void RecordOwner(int x,int y,int z,string owner){
            ForgetOwner(x,y,z);
            if(String.IsNullOrWhiteSpace(owner))return;
            var m=new PlacedMachine{X=x,Y=y,Z=z,Owner=owner};
            Machines.Add(m);machines.Add(Spot(x,y,z),m);
        }
        public bool ForgetOwner(int x,int y,int z){
            PlacedMachine m;
            if(!machines.TryGetValue(Spot(x,y,z),out m))return false;
            machines.Remove(Spot(x,y,z));
            return Machines.Remove(m);
        }
        public string MachineOwner(int x,int y,int z){
            PlacedMachine m;
            if(machines.TryGetValue(Spot(x,y,z),out m))return m.Owner;
            // Books written before owners were recorded.
            var u=Units.FirstOrDefault(n=>n.At(x,y,z));
            return u==null?null:u.Owner;
        }
        public List<PlantUnit> Units=new List<PlantUnit>();
        public IEnumerable<PlantUnit> Plant(string owner,string name){
            return Units.Where(u=>u.Owner==owner && String.Equals(u.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        // The game adapter checks the vanilla bank owner before calling this.
        public void RegisterUnit(string owner,string name,int x,int y,int z){
            Require(For(owner).Company!=null,"Create a company first.");
            Require(name!=null && Regex.IsMatch(name,@"\A[A-Za-z0-9_-]{2,24}\z"),"Use a plant name with 2-24 letters, numbers, underscores or hyphens.");
            Require(!Units.Any(u=>u.At(x,y,z)),"Bank already registered. Use /hm unbind beside it first.");
            var plant=Plant(owner,name).FirstOrDefault();
            Units.Add(new PlantUnit{Owner=owner,Name=plant==null?name:plant.Name,X=x,Y=y,Z=z});
        }
        public void UnregisterUnit(string actor,int x,int y,int z){
            var unit=Units.FirstOrDefault(u=>u.At(x,y,z));
            Require(unit!=null && Runs(unit.Owner,actor),"No bank registered to you here.");
            ReleaseUnit(x,y,z);
            Units.Remove(unit);
        }
        public bool DestroyUnit(int x,int y,int z){
            var gone=Units.FirstOrDefault(u=>u.At(x,y,z));
            var rest=gone==null?new List<PlantUnit>():Behind(gone);
            foreach(var u in rest)UnregisterUnit(u.Owner,u.X,u.Y,u.Z);
            if(rest.Count>0)Tell(gone.Owner,"A machine in "+gone.Name+" is gone, and "+rest.Count+(rest.Count==1?" machine":" machines")+" wired through it lost the connection.");
            ReleaseUnit(x,y,z);
            return Units.RemoveAll(u=>u.At(x,y,z))>0;
        }
    }
}
