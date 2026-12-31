using System;
using System.Collections.Generic;
using System.Linq;

namespace Handyman {
    // Someone the owner trusts to run a company. The name is kept because the player may be offline.
    public class Admin {
        public string Player,Name;
    }

    // Who may run a company. A company is known by its owner's id. Admins run the plants, breakers, meters and
    // agreements. The owner's Dukes, the company name and the list of admins stay with the owner.
    // No game code, so the unit tests can check it.
    public sealed partial class UtilityBook {
        public const int StaffLimit=20;

        public bool Runs(string owner,string actor){
            if(owner==null || actor==null)return false;
            Account a;
            return owner==actor || people.TryGetValue(owner,out a) && a.Company!=null && a.Admins.Any(m=>m.Player==actor);
        }
        // Every company this player can work for, their own first.
        public string[] Firms(string actor){
            return new[]{actor}.Concat(Accounts.Where(a=>a.Player!=actor && Runs(a.Player,actor)).OrderBy(a=>a.Company,StringComparer.OrdinalIgnoreCase).Select(a=>a.Player)).ToArray();
        }
        // The company this player is working for right now. New plants and meters belong to it.
        public string Firm(string actor){
            var a=For(actor);
            return a.Works!=null && Runs(a.Works,actor)?a.Works:actor;
        }
        public void Work(string actor,string owner){
            Require(Runs(owner,actor),"You do not run that company.");
            For(actor).Works=owner==actor?null:owner;
        }
        public string OwnerOfCompany(string company){
            var a=Accounts.FirstOrDefault(o=>o.Company!=null && String.Equals(o.Company,company,StringComparison.OrdinalIgnoreCase));
            Require(a!=null,"There is no company with that name.");
            return a.Player;
        }
        public void AddAdmin(string owner,string player,string name){
            var a=For(owner);
            Require(a.Company!=null,"Create a company first.");
            Require(!String.IsNullOrWhiteSpace(player) && player!=owner,"Pick another player.");
            Require(!Runs(owner,player),"That player is already an admin.");
            Require(a.Admins.Count<StaffLimit,"A company can have "+StaffLimit+" admins.");
            For(player);
            a.Admins.Add(new Admin{Player=player,Name=String.IsNullOrWhiteSpace(name)?"Player":name});
            Notify(player,"You are now an admin of "+a.Company+". Type /hm and press ADMINS to work for it.");
        }
        // The owner can remove anyone, and an admin can leave. Machines an admin placed go back to that admin.
        public int RemoveAdmin(string actor,string owner,string player){
            var a=For(owner);
            var m=a.Admins.FirstOrDefault(n=>n.Player==player);
            Require(actor==owner || actor==player,"Only the owner can do that.");
            Require(m!=null,"That player is not an admin.");
            var theirs=Units.Where(u=>u.Owner==owner && MachineOwner(u.X,u.Y,u.Z)==player).ToArray();
            foreach(var u in theirs)Bridge(owner,u.X,u.Y,u.Z);
            a.Admins.Remove(m);
            var them=For(player);
            if(them.Works==owner)them.Works=null;
            if(actor==owner)Notify(player,"You are no longer an admin of "+a.Company+".");
            else Notify(owner,m.Name+" is no longer an admin of "+a.Company+".");
            return theirs.Length;
        }
        // The owner and every admin, except whoever caused the news.
        public void Tell(string owner,string text,string except=null){
            if(owner!=except)Notify(owner,text);
            foreach(var m in For(owner).Admins)if(m.Player!=except)Notify(m.Player,For(owner).Company+": "+text);
        }
        void CheckStaff(){
            foreach(var a in Accounts){
                Require(a.Admins!=null && a.Admins.Count<=StaffLimit && (a.Admins.Count==0 || a.Company!=null)
                    && a.Admins.All(m=>m!=null && m.Player!=a.Player && m.Player!=null && people.ContainsKey(m.Player))
                    && a.Admins.Select(m=>m.Player).Distinct().Count()==a.Admins.Count,"Invalid admins.");
            }
        }
    }
}
