using System;
using System.Collections.Generic;

namespace Handyman {
    public sealed partial class UtilityBook {
        public const int NoticeLimit=10;
        // Roughly how much warning an operator gets before a loaded bank stops.
        public const int LowFuelUpdates=2000;

        // Stored with the account so a player who was offline still finds out.
        public void Notify(string player,string text){
            var list=For(player).Notices;
            list.Add(text);
            if(list.Count>NoticeLimit)list.RemoveRange(0,list.Count-NoticeLimit);
        }
        public string[] TakeNotices(string player){
            Account a;
            if(!people.TryGetValue(player,out a) || a.Notices.Count==0)return new string[0];
            var result=a.Notices.ToArray();
            a.Notices.Clear();
            return result;
        }
        void NotifyEnd(ServiceAgreement c,bool wasActive,string actor){
            string text="Agreement #"+c.Number+" at "+c.MeterId+" "+(wasActive?"stopped billing: ":"withdrawn: ")+c.EndReason+".";
            bool live=wasActive && c.EndReason!="meter removed";
            Tell(c.OwnerId,text+(live?ShutOff?" The line is off.":" The line is still live and unbilled.":""),actor);
            if(c.CustomerId!=null && actor!=c.CustomerId)Notify(c.CustomerId,text);
        }

        // Called on a slow poll. One warning per tank and one report when it runs dry.
        // remaining is negative when there is no estimate, such as on an idle line.
        // Returns true when stored state changed.
        public bool ObserveFuel(PlantUnit u,bool on,int fuel,long remaining){
            string bank=u.Name+" bank at "+u.X+","+u.Y+","+u.Z;
            if(fuel==0){
                if(u.Fuel==FuelWatch.Unseen)return false;
                u.Fuel=FuelWatch.Unseen;
                Tell(u.Owner,bank+" is out of fuel. Its line is down.");
                return true;
            }
            if(!on || remaining<0)return false;
            if(remaining>LowFuelUpdates){
                // A lighter load alone must not rearm the warning. Require a refill.
                if(u.Fuel==FuelWatch.Running || (u.Fuel==FuelWatch.Low && fuel<=u.WarnedFuel))return false;
                u.Fuel=FuelWatch.Running;
                return true;
            }
            if(u.Fuel==FuelWatch.Low)return false;
            u.Fuel=FuelWatch.Low;
            u.WarnedFuel=fuel;
            Tell(u.Owner,bank+" is low on fuel, about "+remaining+" updates left at this load.");
            return true;
        }
    }
    public enum FuelWatch { Unseen=0, Running=1, Low=2 }
}
