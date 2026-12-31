using System;
using System.IO;
using System.Linq;
using Handyman;

// Who may run a company, and what stays with its owner.
static class StaffCases {
    static int checks;
    static void Check(bool ok,string what){if(!ok)throw new Exception("Staff: "+what);checks++;}
    static void Refuse(Action op,string what){
        try{op();}catch(InvalidOperationException){checks++;return;}
        throw new Exception("Staff: allowed but should be refused: "+what);
    }
    // O owns Volt and has admin A. C is a customer. X is nobody.
    static UtilityBook Firm(){
        var b=new UtilityBook();
        b.Found("O","Volt");b.AddAdmin("O","A","Ann");
        b.TakeNotices("A");
        return b;
    }
    static void Joining(){
        var b=new UtilityBook();
        Refuse(()=>b.AddAdmin("O","A","Ann"),"an admin without a company");
        b.Found("O","Volt");
        Refuse(()=>b.AddAdmin("O","O","Me"),"the owner as admin");
        Refuse(()=>b.AddAdmin("O"," ","Me"),"nobody as admin");
        Check(!b.Runs("O","A") && b.Runs("O","O") && !b.Runs(null,"A") && !b.Runs("O",null),"before joining");
        b.AddAdmin("O","A","Ann");
        Check(b.Runs("O","A") && !b.Runs("A","O"),"one way only");
        Check(b.TakeNotices("A").Single().Contains("Volt"),"the new admin is told");
        Refuse(()=>b.AddAdmin("O","A","Ann"),"the same admin twice");
        for(int i=1;i<UtilityBook.StaffLimit;i++)b.AddAdmin("O","P"+i,null);
        Refuse(()=>b.AddAdmin("O","Q","Q"),"too many admins");
    }
    static void Working(){
        var b=Firm();
        Check(b.Firm("A")=="A","your own company first");
        Refuse(()=>b.Work("X","O"),"working for strangers");
        b.Work("A","O");Check(b.Firm("A")=="O","working for Volt");
        Check(b.Firms("A").SequenceEqual(new[]{"A","O"}) && b.Firms("O").SequenceEqual(new[]{"O"}),"list of companies");
        Check(b.OwnerOfCompany("vOLT")=="O","found by name");
        Refuse(()=>b.OwnerOfCompany("None"),"an unknown company");
        b.Work("A","A");Check(b.Firm("A")=="A","back to your own");
    }
    static void Selling(){
        var b=Firm();
        b.Placed("m","O");b.Deposit("C",10);
        Refuse(()=>b.Offer("X","C","m",100),"a stranger selling");
        Refuse(()=>b.SwitchMeter("X","m",false),"a stranger switching the meter");
        b.SwitchMeter("A","m",false);b.SwitchMeter("A","m",true);
        var c=b.Offer("A","C","m",100);
        Check(c.OwnerId=="O","the company sells, not the admin");
        Refuse(()=>b.Get("X",1),"a stranger reading it");
        Check(b.Get("A",1)==c,"an admin reads it");
        Refuse(()=>b.Accept("A",1),"an admin accepting for the customer");
        b.Accept("C",1);
        Check(b.TakeNotices("O").Length==1 && b.TakeNotices("A").Single().StartsWith("Volt: "),"both hear of the customer");
        for(int i=0;i<3;i++)b.Deliver("m",10000);
        Check(b.For("O").Balance==3*UtilityBook.Unit && b.For("A").Balance==0,"the owner is paid");
        Refuse(()=>b.Withdraw("A",1),"an admin taking the owner's Dukes");
        Refuse(()=>b.Cancel("X",1),"a stranger ending it");
        b.Cancel("A",1);
        Check(c.EndReason=="ended by supplier","who ended it");
        Check(b.TakeNotices("A").Length==0 && b.TakeNotices("O").Length==1 && b.TakeNotices("C").Any(t=>t.Contains("ended by supplier")),"everyone else is told");
        // An admin can also be a customer of the company.
        b.Deposit("A",5);
        var d=b.Offer("O","A","m",1);
        b.Accept("A",d.Number);b.Cancel("A",d.Number);
        Check(d.EndReason=="ended by customer","an admin leaving as a customer");
        var e=b.Offer("A",null,"m",1);
        Refuse(()=>b.Cancel("C",e.Number),"a passer-by withdrawing a public offer");
        b.Cancel("A",e.Number);
    }
    static void Leaving(string path){
        var b=Firm();
        b.Found("A","Ohm");b.Work("A","O");
        b.RecordOwner(1,0,0,"O");b.RecordOwner(2,0,0,"A");b.RecordOwner(3,0,0,"O");
        for(int x=1;x<=3;x++)b.RegisterUnit("O","Main",x,0,0);
        b.Units[2].Wire="2,0,0"; // The third machine runs through the admin's.
        Refuse(()=>b.Bridge("X",3,0,0),"a stranger removing a machine");
        File.Delete(path);
        b.Save(path);b=UtilityBook.Load(path);
        Check(b.Runs("O","A") && b.Firm("A")=="O" && b.For("O").Admins[0].Name=="Ann","admins survive a restart");
        Refuse(()=>b.RemoveAdmin("X","O","A"),"a stranger removing an admin");
        b.AddAdmin("O","B","Bob");
        Refuse(()=>b.RemoveAdmin("B","O","A"),"one admin removing another");
        Refuse(()=>b.RemoveAdmin("O","O","X"),"removing someone who is no admin");
        Check(b.RemoveAdmin("O","O","A")==1,"their machine leaves");
        Check(b.Units.Count==2 && b.Units[1].Wire==null,"the machine behind it stays connected");
        Check(!b.Runs("O","A") && b.Firm("A")=="A","no longer working there");
        Refuse(()=>b.Bridge("A",3,0,0),"a former admin removing a machine");
        b.RemoveAdmin("B","O","B");
        Check(b.For("O").Admins.Count==0 && b.TakeNotices("O").Any(t=>t.StartsWith("Bob")),"an admin can leave");
        b.AddAdmin("O","A","Ann");b.Bridge("A",3,0,0);b.Cut("A",1,0,0);
        Check(b.Units.Count==0,"an admin runs the plant");
        b.For("O").Admins.Add(new Admin{Player="O",Name="Me"});
        b.Save(path);Refuse(()=>UtilityBook.Load(path),"a damaged admin list");
        File.Delete(path);File.Delete(path+".bak");
    }
    public static int Run(string path){Joining();Working();Selling();Leaving(path);return checks;}
}
