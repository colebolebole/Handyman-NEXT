using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HandymanManager;

// The mod manager against made-up game folders. Nothing here goes near a real game.
static class ManagerCases {
    static int n;
    static void Is(bool ok,string what){n++;if(!ok)throw new Exception("Manager: "+what);}
    static string Refused(Action a){try{a();}catch(Trouble e){return e.Message;}return null;}
    static void Mod(string dir,string name,string extra=null){
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"ModInfo.xml"),"<xml><Name value=\""+name+"\"/><DisplayName value=\""+name+" title\"/><Version value=\"1.2\"/></xml>");
        if(extra!=null)File.WriteAllText(Path.Combine(dir,"note.txt"),extra);
    }
    static string Zip(string at,params string[] files){
        using(var z=ZipFile.Open(at,ZipArchiveMode.Create))for(int i=0;i<files.Length;i+=2)using(var w=new StreamWriter(z.CreateEntry(files[i]).Open()))w.Write(files[i+1]);
        return at;
    }
    static int Main(string[] a){
        if(a.Length>2){ // Prepares a real server's folder for the Manager suite.
            var lab=new Game(a[1]);
            Mod(Path.Combine(a[1],"Mods","Decoy"),"Decoy");
            lab.Install(a[0]);
            new Rules{Shelter=22,Comfort=false,Seasons=true,SeasonDays=14}.Save(Game.RulesFile(lab.Handyman()));
            lab.Switch(lab.Mods().First(m=>m.Name=="Decoy"),false);
            lab.Switch(lab.Handyman(),false);lab.Switch(lab.Handyman(),true);
            lab.Install(a[0]); // Settings must also survive an update.
            return 0;
        }
        string real=a[0],top=Path.Combine(a[1],"m"+Guid.NewGuid().ToString("N"));
        string root=Path.Combine(top,"Steam Library","steamapps","common","7 Days To Die"),user=Path.Combine(top,"user");
        Directory.CreateDirectory(root);File.WriteAllText(Path.Combine(root,"7DaysToDie.exe"),"");
        Mod(Path.Combine(root,"Mods","0_TFP_Harmony"),"TFP_Harmony");
        // Finding games.
        string steam=Path.Combine(top,"steam");Directory.CreateDirectory(Path.Combine(steam,"steamapps"));
        File.WriteAllText(Path.Combine(steam,"steamapps","libraryfolders.vdf"),"\"libraryfolders\"\n{\n \"0\" { \"path\"  \""+steam.Replace("\\","\\\\")+"\" }\n \"1\" { \"path\"\t\""+Path.Combine(top,"Steam Library").Replace("\\","\\\\")+"\" }\n}");
        Is(Game.Find(steam).SequenceEqual(new[]{root}),"finds the game in a second Steam library");
        Is(!Game.Find(Path.Combine(top,"none")).Any() && !Game.Fits(top) && !Game.Fits("") && !Game.Fits(null) && !Game.Fits("a|b") && Game.Fits(root),"knows a game folder");
        var g=new Game(root,user);
        Is(g.Mods().Count==1 && g.Mods()[0].Core && g.Handyman()==null,"a clean game has one built-in mod");
        Is(Refused(()=>g.Switch(g.Mods()[0],false))!=null,"the built-in mod stays on");
        // Install the real thing.
        var got=g.Install(real);
        var ours=g.Handyman();
        Is(got.Count==1 && ours.On && ours.Folder==Path.Combine(root,"Mods","Handyman") && ours.Title=="Handyman-NEXT","installs Handyman");
        Func<string,int> count=d=>Directory.GetFiles(d,"*",SearchOption.AllDirectories).Length;
        Is(count(ours.Folder)==count(real) && !Directory.Exists(Path.Combine(root,Game.Away)),"every file arrives and nothing is left over");
        // Settings.
        string file=Game.RulesFile(ours),before=File.ReadAllText(file);
        var r=Rules.From(file);
        Is(r.Shelter==10 && r.Comfort && r.Seasons && r.SeasonDays==7 && r.ShutOff && r.Hazards,"reads the shipped settings");
        r.Save(file);Is(File.ReadAllText(file)==before,"saving without a change leaves the file alone");
        r.Shelter=22.5;r.Comfort=false;r.Seasons=false;r.SeasonDays=14;r.ShutOff=false;r.Hazards=false;
        var was=System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("de-DE"); // Commas for decimals.
        r.Save(file);var back=Rules.From(file);
        System.Threading.Thread.CurrentThread.CurrentCulture=was;
        Is(back.Shelter==22.5 && !back.Comfort && !back.Seasons && back.SeasonDays==14 && !back.ShutOff && !back.Hazards,"settings survive saving in any language");
        string[] x=before.Split('\n'),y=File.ReadAllText(file).Split('\n');
        Is(x.Length==y.Length && Enumerable.Range(0,x.Length).Count(i=>x[i]!=y[i])==6 && y.Any(l=>l.Contains("value=\"22.5\"")),"only the six settings change, "+Enumerable.Range(0,Math.Min(x.Length,y.Length)).Count(i=>x[i]!=y[i]));
        foreach(var bad in new Action[]{()=>r.Shelter=31,()=>r.Shelter=Double.NaN,()=>{r.Shelter=5;r.SeasonDays=0;},()=>r.SeasonDays=101}){bad();Is(Refused(()=>r.Save(file))!=null,"refuses impossible settings");}
        Is(!Directory.GetFiles(Path.GetDirectoryName(file)).Any(f=>f.EndsWith(".new")),"no temporary files stay");
        // Updating keeps them, from a folder or the released zip.
        g.Install(real);back=Rules.From(file);
        Is(back.Shelter==22.5 && back.SeasonDays==14 && !back.Seasons && !back.ShutOff && !back.Hazards,"an update keeps the settings");
        string pack=Path.Combine(top,"Handyman-1.zip");
        string stage=Path.Combine(top,"stage");Directory.CreateDirectory(stage);
        foreach(var f in Directory.GetFiles(real,"*",SearchOption.AllDirectories)){string to=Path.Combine(stage,"Handyman",f.Substring(real.TrimEnd('\\').Length+1));Directory.CreateDirectory(Path.GetDirectoryName(to));File.Copy(f,to);}
        File.WriteAllText(Path.Combine(stage,"README.md"),"hello");ZipFile.CreateFromDirectory(stage,pack);
        g.Install(pack);
        Is(Rules.From(file).Shelter==22.5 && !File.Exists(Path.Combine(root,"Mods","README.md")),"installs from the released zip");
        string old=File.ReadAllText(file);
        File.WriteAllText(file,System.Text.RegularExpressions.Regex.Replace(old,"\\s*<property name=\"Hm(Season|ShutOff|Hazards)[^>]*/>",""));
        g.Install(real);back=Rules.From(file);
        Is(back.Shelter==22.5 && !back.Comfort && back.Seasons && back.SeasonDays==7 && back.ShutOff && back.Hazards,"settings an older version lacked get their defaults");
        // On and off.
        g.Switch(g.Handyman(),false);
        Is(!g.Handyman().On && !Directory.Exists(Path.Combine(root,"Mods","Handyman")) && Directory.Exists(Path.Combine(root,Game.Away,"Handyman")),"off moves it out of the game's sight");
        Is(Rules.From(Game.RulesFile(g.Handyman())).Shelter==22.5,"settings stay while it is off");
        g.Switch(g.Handyman(),true);
        Is(g.Handyman().On && !Directory.Exists(Path.Combine(root,Game.Away)),"on brings it back and tidies up");
        g.Switch(g.Handyman(),false);g.Install(real);
        Is(g.Handyman().On && g.Mods().Count(m=>m.Ours)==1,"installing over a switched off copy turns it on, once");
        // Other mods.
        g.Install(Zip(Path.Combine(top,"flat.zip"),"ModInfo.xml","<xml><Name value=\"Flat: one\"/></xml>","a.txt","1"));
        Is(File.Exists(Path.Combine(root,"Mods","Flat_ one","a.txt")),"a zip without a folder gets one");
        g.Install(Zip(Path.Combine(top,"two.zip"),"Pack/Alpha/ModInfo.xml","<xml><Name value=\"Alpha\"/></xml>","Pack/Beta/ModInfo.xml","<xml><ModInfo><Name value=\"Beta\"/></ModInfo></xml>"));
        Is(new[]{"Alpha","Beta"}.All(t=>g.Mods().Any(m=>m.Name==t && m.On)),"a zip can hold several mods, old and new style");
        g.Switch(g.Mods().First(m=>m.Name=="Alpha"),false);Mod(Path.Combine(root,"Mods","Alpha"),"Other");
        Is(Refused(()=>g.Switch(g.Mods().First(m=>m.Name=="Alpha"),true))!=null && g.Mods().Any(m=>m.Name=="Other"),"never overwrites another folder");
        // The second Mods folder.
        Mod(Path.Combine(user,"Mods","Gamma"),"Gamma","one");
        var gamma=g.Mods().First(m=>m.Name=="Gamma");g.Switch(gamma,false);
        Is(Directory.Exists(Path.Combine(user,Game.Away,"Gamma")),"mods in the user folder switch off in place");
        string next=Path.Combine(top,"Gamma");Mod(next,"Gamma","two");g.Install(next);
        Is(File.ReadAllText(Path.Combine(user,"Mods","Gamma","note.txt"))=="two" && !Directory.Exists(Path.Combine(root,"Mods","Gamma")),"an update stays where the mod was");
        Mod(Path.Combine(root,"Mods","Gamma2"),"Gamma");Is(g.Mods().Count(m=>m.Twice)==2,"warns about the same mod twice");
        Directory.CreateDirectory(Path.Combine(root,"Mods","junk"));Directory.CreateDirectory(Path.Combine(root,"Mods","broken"));File.WriteAllText(Path.Combine(root,"Mods","broken","ModInfo.xml"),"<xml");
        Is(g.Mods().Any(m=>m.Name=="broken" && m.About.Contains("damaged")) && !g.Mods().Any(m=>m.Name=="junk"),"a broken mod is listed, a stray folder is not");
        // Bad input changes nothing.
        Func<string> state=()=>String.Join("|",Directory.GetFiles(top,"*",SearchOption.AllDirectories).OrderBy(f=>f).Select(f=>f+new FileInfo(f).Length).ToArray());
        string evil=Zip(Path.Combine(top,"evil.zip"),"X/ModInfo.xml","<xml><Name value=\"X\"/></xml>","../../../../escaped.txt","no");
        string empty=Zip(Path.Combine(top,"empty.zip"),"readme.txt","no mod");
        string fake=Path.Combine(top,"fake.zip");File.WriteAllText(fake,"not a zip");
        string harmony=Zip(Path.Combine(top,"harmony.zip"),"0_TFP_Harmony/ModInfo.xml","<xml><Name value=\"TFP_Harmony\"/></xml>");
        string clash=Path.Combine(top,"other","Alpha");Mod(clash,"Third");
        string then=state();
        foreach(var bad in new[]{evil,empty,fake,harmony,clash,Path.Combine(top,"stage")}){string why=Refused(()=>g.Install(bad));Is(why!=null,"refuses "+Path.GetFileName(bad));Is(state()==then,"and changes nothing for "+Path.GetFileName(bad)+": "+why);}
        // A file in use stops an update half way. The old copy must still be there.
        using(File.Open(Path.Combine(root,"Mods","Handyman","Handyman.dll"),FileMode.Open,FileAccess.Read,FileShare.Read)){
            bool failed=false;try{g.Install(real);}catch(IOException){failed=true;}catch(UnauthorizedAccessException){failed=true;}
            Is(failed,"a locked file stops the update");
        }
        Is(g.Handyman()!=null && g.Handyman().On && count(g.Handyman().Folder)==count(real),"and the installed copy is untouched");
        Is(!g.Running(),"a made-up game is not running");
        Directory.Delete(top,true);
        Console.WriteLine("Passed "+n+" manager checks.");
        return 0;
    }
}
