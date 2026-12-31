using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Handyman {
    // One switch on one outgoing line. Only lines somebody changed are stored.
    public class Breaker {
        public string Panel,Line,Name;
        public int Limit; // Watts. Zero never trips.
        public bool Off,Tripped;
        internal bool Open {get{return Off || Tripped;}}
    }
    public static class BreakerMath {
        // About three seconds of power updates, so a short surge does not trip anything.
        public const int Delay=20;
        public static bool Step(ref int over,int watts,int limit){
            if(limit<=0 || watts<=limit){over=Math.Max(0,over-1);return false;}
            if(++over<Delay)return false;
            over=0;
            return true;
        }
        public static readonly int[] Ratings={0,50,100,250,500,1000,2000,3000,5000};
        public static int Next(int limit,int step){
            int i=Array.IndexOf(Ratings,limit);
            return Ratings[Math.Max(0,Math.Min(Ratings.Length-1,Math.Max(0,i)+step))];
        }
    }
    public sealed partial class UtilityBook {
        public List<Breaker> Breakers=new List<Breaker>();
        readonly Dictionary<string,Breaker> breakers=new Dictionary<string,Breaker>();
        void IndexBreakers(){
            foreach(var b in Breakers){
                Require(Position(b.Panel) && Position(b.Line) && !breakers.ContainsKey(b.Panel+"|"+b.Line)
                    && Array.IndexOf(BreakerMath.Ratings,b.Limit)>=0 && (b.Name==null || LineName(b.Name)),"Invalid breaker.");
                breakers.Add(b.Panel+"|"+b.Line,b);
            }
        }
        static bool Position(string s){return s!=null && Regex.IsMatch(s,@"\A-?\d{1,9},-?\d{1,9},-?\d{1,9}\z");}
        static bool LineName(string s){return Regex.IsMatch(s,@"\A[A-Za-z0-9_-][A-Za-z0-9 _-]{0,18}[A-Za-z0-9_-]\z");}
        // A line has one feeder, or two behind a transfer switch. A record left by an earlier feeder does not apply.
        public Breaker BreakerAt(string panel,string line){
            Breaker b;
            return breakers.TryGetValue(panel+"|"+line,out b)?b:null;
        }
        Breaker Fit(string panel,string line){
            var b=BreakerAt(panel,line);
            if(b!=null)return b;
            DropBreakers(o=>o.Line==line && !Parked(o));
            b=new Breaker{Panel=panel,Line=line};
            Breakers.Add(b);breakers[panel+"|"+line]=b;
            return b;
        }
        public void NameLine(string panel,string line,string name){
            Require(name!=null && LineName(name),"Use 2 to 20 letters, numbers, spaces, - or _.");
            Require(!Breakers.Any(b=>b.Panel==panel && b.Line!=line && String.Equals(b.Name,name,StringComparison.OrdinalIgnoreCase)),"Another line here has that name.");
            Fit(panel,line).Name=name;
        }
        public void LimitLine(string panel,string line,int watts){
            Require(Array.IndexOf(BreakerMath.Ratings,watts)>=0,"Pick one of the listed limits.");
            Fit(panel,line).Limit=watts;
        }
        // Closing also resets a trip. Nothing else does.
        public void SwitchLine(string panel,string line,bool on){
            var b=Fit(panel,line);
            b.Off=!on;b.Tripped=false;
        }
        public void TripLine(string panel,string line,int watts,string label,string place,string owner){
            var b=Fit(panel,line);
            b.Tripped=true;
            if(owner!=null)Tell(owner,label+" at "+place+" tripped at "+watts+" W. Its limit is "+b.Limit+" W. Turn something off, then reset the breaker.");
            TellCustomer(line,"tripped its breaker at the supplier. You are not billed while it is off.",owner);
        }
        public void TellCustomer(string line,string what,string actor){
            var c=OpenAt(line);
            if(c!=null && c.Status==ServiceAgreementStatus.Accepted && c.CustomerId!=actor)Notify(c.CustomerId,"Your line from "+For(c.OwnerId).Company+" "+what);
        }
        public bool DropBreakers(Func<Breaker,bool> gone){
            var old=Breakers.Where(gone).ToArray();
            foreach(var b in old){Breakers.Remove(b);breakers.Remove(b.Panel+"|"+b.Line);}
            return old.Length>0;
        }
    }
}
