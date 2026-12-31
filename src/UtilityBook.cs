using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using System.Text.RegularExpressions;

namespace Handyman {
    public class Account {
        public string Player;
        public string Company;
        public long Balance; // Millionths of a Duke.
        public bool Low; // Already warned.
        public string Season; // The last season notice this player saw.
        public List<string> Notices=new List<string>();
        public List<Admin> Admins=new List<Admin>(); // Players who help run this company.
        public string Works; // Owner of the company this player is working for, or null for their own.
    }
    public class Site {
        public string Meter, Owner;
        public bool Off; // No power passes until someone signs up or the installer switches it on.
    }

    // Main-thread only. One unit is one Duke. Players pay in and take out real Dukes.
    public sealed partial class UtilityBook {
        public const long Unit=1000000;
        public int Version=2;
        internal bool Old; // Just brought over from an older version.
        public List<Account> Accounts=new List<Account>();
        public List<ServiceAgreement> Contracts=new List<ServiceAgreement>();
        public List<Site> Sites=new List<Site>();
        readonly Dictionary<string,ServiceAgreement> open=new Dictionary<string,ServiceAgreement>();
        readonly Dictionary<string,Account> people=new Dictionary<string,Account>();
        readonly Dictionary<string,Site> sites=new Dictionary<string,Site>();

        static void Require(bool ok,string error){if(!ok)throw new InvalidOperationException(error);}
        public Account For(string id){
            Require(!String.IsNullOrWhiteSpace(id),"Missing player.");
            Account a;
            if(!people.TryGetValue(id,out a)){
                a=new Account{Player=id};
                Accounts.Add(a); people.Add(id,a);
            }
            return a;
        }
        public void Found(string actor,string name){
            Require(name!=null && Regex.IsMatch(name,@"\A[A-Za-z0-9_-]{2,24}\z"),"Use 2-24 letters, numbers, underscores or hyphens.");
            Require(!Accounts.Any(other=>String.Equals(other.Company,name,StringComparison.OrdinalIgnoreCase)),"Company name taken.");
            var a=For(actor);
            Require(a.Company==null,"You already own a company.");
            a.Company=name;
        }
        public void Removed(string meter){
            ServiceAgreement c;
            if(open.TryGetValue(meter,out c))End(c,"meter removed",null);
            Site old;
            if(sites.TryGetValue(meter,out old)){sites.Remove(meter);Sites.Remove(old);}
        }
        public void Placed(string meter,string owner){
            Removed(meter);
            if(String.IsNullOrEmpty(owner))return;
            var site=new Site{Meter=meter,Owner=owner};
            Sites.Add(site); sites.Add(meter,site);
        }
        public ServiceAgreement Offer(string actor,string customer,string meter,int rate){
            Site s;
            Require(sites.TryGetValue(meter,out s) && Runs(s.Owner,actor),"Only the meter installer can offer service.");
            string owner=s.Owner;
            Require(For(owner).Company!=null,"Create a company first.");
            Require(!open.ContainsKey(meter),"Meter already has an offer or contract.");
            // No customer means anyone may sign up at the meter.
            var c=new ServiceAgreement(owner,customer??"*",meter,rate);
            if(customer!=null)For(customer);else c.CustomerId=null;
            c.Number=checked(Contracts.Count+1);
            Contracts.Add(c);open.Add(meter,c);
            Switch(meter,true);
            return c;
        }
        internal ServiceAgreement OpenAt(string meter){ServiceAgreement c;return open.TryGetValue(meter,out c)?c:null;}
        internal string Installer(string meter){Site s;return sites.TryGetValue(meter,out s)?s.Owner:null;}
        public ServiceAgreement Get(string actor,int number){
            Require(number>0 && number<=Contracts.Count,"Unknown agreement.");
            var c=Contracts[number-1];
            Require(c.CustomerId==actor || Runs(c.OwnerId,actor) || c.Public,"Private agreement.");
            return c;
        }
        public void Accept(string actor,int number,int? spendingLimit=null){
            var c=Get(actor,number);
            Require(c.OwnerId!=actor && (c.Public || actor==c.CustomerId),"Only the customer can accept.");
            Require(!spendingLimit.HasValue || spendingLimit.Value>0,"Use a positive whole limit.");
            Require(!ShutOff || For(actor).Balance>=Unit,"Add some Dukes to your balance first.");
            c.Accept();
            For(actor);c.CustomerId=actor;
            Switch(c.MeterId,false);
            c.LimitMicroCredits=(long)spendingLimit.GetValueOrDefault()*Unit;
            Tell(c.OwnerId,"A customer signed up at "+c.MeterId+". Billing has started.",actor);
        }
        public void Cancel(string actor,int number){
            var c=Get(actor,number);
            Require(!c.Public || Runs(c.OwnerId,actor),"Only the supplier can withdraw this offer.");
            End(c,actor==c.CustomerId?"ended by customer":"ended by supplier",actor);
        }
        void End(ServiceAgreement c,string reason,string actor){
            bool active=c.Status==ServiceAgreementStatus.Accepted;
            c.Cancel();c.EndReason=reason;c.Unpaid=false;open.Remove(c.MeterId);
            // An ended agreement leaves the line off, so nobody gets free power. A withdrawn offer changes nothing.
            Switch(c.MeterId,active);
            flipped.Add(c.MeterId);
            NotifyEnd(c,active,actor);
        }
        public void Deliver(string meter,int watts){
            ServiceAgreement c;
            if(watts<=0 || !open.TryGetValue(meter,out c) || c.Status!=ServiceAgreementStatus.Accepted)return;
            var buyer=people[c.CustomerId];var seller=people[c.OwnerId];
            long charge=checked(c.MicroCreditsPerWattTick*watts);
            if(c.LimitMicroCredits>0 && charge>c.LimitMicroCredits-c.TotalMicroCredits){End(c,"spending limit",null);return;}
            if(buyer.Balance<charge){if(ShutOff){if(!c.Unpaid)Unpaid(c);}else End(c,"out of Dukes",null);return;}
            long balance=checked(seller.Balance+charge);
            c.RecordDelivery(watts);
            buyer.Balance-=charge;
            seller.Balance=balance;
            WarnLow(buyer,charge);
        }
        public void Save(string path){
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using(var f=new FileStream(path+".new",FileMode.Create,FileAccess.Write,FileShare.None)){
                new XmlSerializer(typeof(UtilityBook)).Serialize(f,this);
                f.Flush(true);
            }
            if(File.Exists(path))File.Replace(path+".new",path,path+".bak");
            else File.Move(path+".new",path);
        }
        public static UtilityBook Load(string path){
            if(!File.Exists(path) && !File.Exists(path+".bak"))return new UtilityBook();
            UtilityBook b;
            using(var r=XmlReader.Create(File.Exists(path)?path:path+".bak",new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))
                b=(UtilityBook)new XmlSerializer(typeof(UtilityBook)).Deserialize(r);
            Require(b.Version==1 || b.Version==2,"Unknown book format.");
            if(b.Version==1)b.FromCredits(File.Exists(path)?path:path+".bak",path+".credits");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var a in b.Accounts){
                if(a.Company!=null)Require(Regex.IsMatch(a.Company,@"\A[A-Za-z0-9_-]{2,24}\z") && names.Add(a.Company),"Invalid company.");
                Require(a.Balance>=0 && !String.IsNullOrWhiteSpace(a.Player),"Invalid account.");
                Require(a.Notices!=null && a.Notices.Count<=NoticeLimit,"Invalid notices.");
                b.people.Add(a.Player,a);
            }
            b.CheckStaff();
            foreach(var s in b.Sites)b.sites.Add(s.Meter,s);
            int i=0;
            foreach(var c in b.Contracts){
                Require(c.Number==++i && c.CustomerId!=c.OwnerId && (c.CustomerId==null?c.Status!=ServiceAgreementStatus.Accepted:b.people.ContainsKey(c.CustomerId)) && b.people.ContainsKey(c.OwnerId)
                    && c.MicroCreditsPerWattTick>=1 && c.MicroCreditsPerWattTick<=100 && c.TotalDeliveredWattTicks>=0
                    && checked(c.TotalDeliveredWattTicks*c.MicroCreditsPerWattTick)==c.TotalMicroCredits,"Invalid agreement.");
                Require(c.LimitMicroCredits>=0 && (c.LimitMicroCredits==0 || c.TotalMicroCredits<=c.LimitMicroCredits),"Invalid limit.");
                if(c.Status==ServiceAgreementStatus.Cancelled)continue;
                Require(b.sites[c.MeterId].Owner==c.OwnerId,"Installer mismatch.");
                b.open.Add(c.MeterId,c);
            }
            foreach(var m in b.Machines){
                Require(!String.IsNullOrWhiteSpace(m.Owner) && !b.machines.ContainsKey(Spot(m.X,m.Y,m.Z)),"Invalid machine owner.");
                b.machines.Add(Spot(m.X,m.Y,m.Z),m);
            }
            b.IndexTransfers();
            b.IndexBreakers();
            b.IndexClimate();
            var positions=new HashSet<string>();
            foreach(var u in b.Units){
                Require(b.people.ContainsKey(u.Owner) && b.people[u.Owner].Company!=null && u.Name!=null && Regex.IsMatch(u.Name,@"\A[A-Za-z0-9_-]{2,24}\z"),"Invalid plant registration.");
                Require(positions.Add(u.X+","+u.Y+","+u.Z),"Duplicate bank.");
            }
            // A wire to something that is gone runs straight to the switchboard instead.
            foreach(var u in b.Units)if(u.Wire!=null && (!positions.Contains(u.Wire) || b.Behind(u).Contains(u) || b.Round(u)))u.Wire=null;
            return b;
        }
        bool Round(PlantUnit u){
            var at=u;
            for(int i=0;at!=null && at.Wire!=null;i++){if(i>Units.Count)return true;at=Units.FirstOrDefault(n=>At(n)==at.Wire);}
            return false;
        }
        // Before version 2 everyone started with free test credits. They were never money, so they do not turn into Dukes.
        void FromCredits(string from,string keep){
            if(!File.Exists(keep))File.Copy(from,keep);
            foreach(var a in Accounts){
                bool buys=Contracts.Any(c=>c.CustomerId==a.Player && c.Status==ServiceAgreementStatus.Accepted);
                a.Balance=0;
                if(a.Notices==null || !buys && a.Company==null)continue;
                a.Notices.Add(buys?"Power is now paid in Dukes. Test credits are gone. Add Dukes at your meter to keep your power on.":"Power is now paid in Dukes. Test credits are gone.");
                if(a.Notices.Count>NoticeLimit)a.Notices.RemoveAt(0);
            }
            Version=2;Old=true;
        }
    }
}
