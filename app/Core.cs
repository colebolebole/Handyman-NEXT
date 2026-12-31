using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace HandymanManager {
    // A problem the player can do something about. Its message is shown as it is.
    public class Trouble:Exception {public Trouble(string text):base(text){}}

    public sealed class ModEntry {
        public string Name,Title,About,Author,Version,Folder;
        public bool On,Core,Twice;
        public bool Ours {get{return Name==Game.Ours;}}
    }

    // The four server rules. They live on the thermostat block, because servers send that file to every player.
    public sealed class Rules {
        public double Shelter=10;
        public bool Comfort=true,Seasons=true,ShutOff=true,Hazards=true;
        public int SeasonDays=7;
        static readonly CultureInfo Plain=CultureInfo.InvariantCulture;

        // The thermostat block only, so a property of the same name elsewhere is never touched.
        static Match Block(string xml){
            var m=Regex.Match(xml,"<block\\s+name=\"hmThermostat\".*?</block>",RegexOptions.Singleline);
            if(!m.Success)throw new Trouble("This copy of Handyman-NEXT has no settings this app understands. Install it again.");
            return m;
        }
        static Regex Value(string name){return new Regex("(<property\\s+name=\""+name+"\"\\s+value=\")([^\"]*)(\")");}
        static string Read(string block,string name){var m=Value(name).Match(block);return m.Success?m.Groups[2].Value.Trim():null;}
        public static Rules From(string file){
            string b=Block(File.ReadAllText(file)).Value;
            var r=new Rules();double d;int n;string t;
            // Missing or odd values show what the game would use.
            r.Shelter=Double.TryParse(Read(b,"HmShelter"),NumberStyles.Float,Plain,out d) && d>=0 && d<=30?d:30;
            r.SeasonDays=Int32.TryParse(Read(b,"HmSeasonDays"),NumberStyles.None,Plain,out n) && n>=1 && n<=100?n:7;
            t=Read(b,"HmComfort");r.Comfort=t=="true";
            t=Read(b,"HmSeasons");r.Seasons=t=="true";
            r.ShutOff=Read(b,"HmShutOff")!="false";r.Hazards=Read(b,"HmHazards")!="false";
            return r;
        }
        // Brings a player's choices into a newer copy. A rule the old copy never had keeps its new default.
        public static void Carry(string old,string fresh){
            string had;
            try{had=Block(File.ReadAllText(old)).Value;}catch(Trouble){return;}
            var mine=From(old);var next=From(fresh);
            if(Read(had,"HmShelter")!=null)next.Shelter=mine.Shelter;
            if(Read(had,"HmComfort")!=null)next.Comfort=mine.Comfort;
            if(Read(had,"HmSeasons")!=null)next.Seasons=mine.Seasons;
            if(Read(had,"HmSeasonDays")!=null)next.SeasonDays=mine.SeasonDays;
            if(Read(had,"HmShutOff")!=null)next.ShutOff=mine.ShutOff;
            if(Read(had,"HmHazards")!=null)next.Hazards=mine.Hazards;
            next.Save(fresh);
        }
        public void Save(string file){
            if(!(Shelter>=0 && Shelter<=30))throw new Trouble("Roof protection goes from 0 to 30.");
            if(SeasonDays<1 || SeasonDays>100)throw new Trouble("A season lasts 1 to 100 days.");
            byte[] raw=File.ReadAllBytes(file);
            bool mark=raw.Length>2 && raw[0]==0xEF && raw[1]==0xBB && raw[2]==0xBF;
            string xml=new UTF8Encoding(false).GetString(raw,mark?3:0,raw.Length-(mark?3:0));
            var found=Block(xml);
            string b=found.Value;
            foreach(var p in new[]{
                new[]{"HmShelter",Math.Round(Shelter,1).ToString("0.#",Plain)},new[]{"HmComfort",Comfort?"true":"false"},
                new[]{"HmSeasons",Seasons?"true":"false"},new[]{"HmSeasonDays",SeasonDays.ToString(Plain)},
                new[]{"HmShutOff",ShutOff?"true":"false"},new[]{"HmHazards",Hazards?"true":"false"}}){
                var at=Value(p[0]);
                if(at.IsMatch(b))b=at.Replace(b,m=>m.Groups[1].Value+p[1]+m.Groups[3].Value,1);
                else b=b.Insert(b.LastIndexOf("</block>",StringComparison.Ordinal),"  <property name=\""+p[0]+"\" value=\""+p[1]+"\"/>\n    ");
            }
            string next=xml.Substring(0,found.Index)+b+xml.Substring(found.Index+found.Length);
            if(next==xml)return;
            XDocument.Parse(next); // Never leave a file the game cannot read.
            string temp=file+".new";
            File.WriteAllText(temp,next,new UTF8Encoding(mark));
            File.Replace(temp,file,null);
        }
    }

    // One installed game or dedicated server.
    public sealed class Game {
        public const string Ours="Handyman",Harmony="0_TFP_Harmony",Away="Mods switched off";
        public readonly string Root;
        readonly string[] homes; // Every Mods folder the game reads, the one in the game folder first.
        public Game(string root,string userData=null){
            Root=Path.GetFullPath(root);
            var list=new List<string>{Path.Combine(Root,"Mods")};
            if(!String.IsNullOrEmpty(userData))list.Add(Path.Combine(Path.GetFullPath(userData),"Mods"));
            homes=list.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        public static bool Fits(string root){
            try{return !String.IsNullOrWhiteSpace(root) && Exe(root)!=null;}catch(ArgumentException){return false;}
        }
        static string Exe(string root){return new[]{"7DaysToDie.exe","7DaysToDieServer.exe"}.Select(n=>Path.Combine(root,n)).FirstOrDefault(File.Exists);}
        public string Program {get{return Exe(Root);}}
        public bool Server {get{return Path.GetFileName(Program??"")=="7DaysToDieServer.exe";}}
        public static string UserData {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"7DaysToDie");}}

        // Steam lists its libraries in one text file.
        public static IEnumerable<string> Find(string steam){
            if(String.IsNullOrEmpty(steam) || !Directory.Exists(steam))yield break;
            var libraries=new List<string>{steam};
            string list=Path.Combine(steam,"steamapps","libraryfolders.vdf");
            if(File.Exists(list))foreach(Match m in Regex.Matches(File.ReadAllText(list),"\"path\"\\s+\"([^\"]+)\""))libraries.Add(m.Groups[1].Value.Replace("\\\\","\\"));
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var l in libraries)foreach(var name in new[]{"7 Days To Die","7 Days to Die Dedicated Server"}){
                string p;
                try{p=Path.GetFullPath(Path.Combine(l,"steamapps","common",name));}catch(ArgumentException){continue;}
                if(seen.Add(p) && Fits(p))yield return p;
            }
        }

        static string Off(string home){return Path.Combine(Path.GetDirectoryName(home),Away);}
        public List<ModEntry> Mods(){
            var all=new List<ModEntry>();
            foreach(var home in homes)foreach(bool on in new[]{true,false}){
                string dir=on?home:Off(home);
                if(!Directory.Exists(dir))continue;
                foreach(var f in Directory.GetDirectories(dir)){
                    if(Path.GetFileName(f).StartsWith(".",StringComparison.Ordinal))continue;
                    var m=Read(f);
                    if(m==null)continue; // The game ignores these too.
                    m.On=on;m.Core=Path.GetFileName(f)==Harmony || m.Name=="TFP_Harmony";
                    all.Add(m);
                }
            }
            foreach(var g in all.Where(m=>m.On).GroupBy(m=>m.Name).Where(g=>g.Count()>1))foreach(var m in g)m.Twice=true;
            return all.OrderBy(m=>!m.Ours).ThenBy(m=>m.Core).ThenBy(m=>m.Title,StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        static ModEntry Read(string folder){
            string info=Path.Combine(folder,"ModInfo.xml");
            if(!File.Exists(info))return null;
            string leaf=Path.GetFileName(folder);
            var m=new ModEntry{Folder=folder,Name=leaf,Title=leaf,About="",Author="",Version=""};
            try{
                var root=XDocument.Load(info).Root;
                var from=root.Element("ModInfo")??root;
                Func<string,string> v=n=>{var e=from.Element(n);var a=e==null?null:e.Attribute("value");return a==null?"":a.Value.Trim();};
                if(v("Name")!="")m.Name=m.Title=v("Name");
                if(v("DisplayName")!="")m.Title=v("DisplayName");
                m.About=v("Description");m.Author=v("Author");m.Version=v("Version");
            }catch(XmlException){m.About="Its ModInfo.xml is damaged, so the game will not load it.";}
            return m;
        }
        public ModEntry Handyman(){var ours=Mods().Where(m=>m.Ours).ToArray();return ours.FirstOrDefault(m=>m.On)??ours.FirstOrDefault();}
        public static string RulesFile(ModEntry m){return Path.Combine(m.Folder,"Config","blocks.xml");}

        // Files are in use while the game runs, and it reads mods only when it starts.
        public bool Running(){
            foreach(var name in new[]{"7DaysToDie","7DaysToDieServer","7DaysToDie_EAC"})foreach(var p in Process.GetProcessesByName(name))using(p){
                string path;
                try{path=p.MainModule.FileName;}catch(Exception){return true;} // Hidden from us, so assume it is this one.
                if(String.Equals(Path.GetDirectoryName(path),Root,StringComparison.OrdinalIgnoreCase))return true;
            }
            return false;
        }
        void Idle(){if(Running())throw new Trouble(Server?"Stop the server first.":"Close 7 Days to Die first.");}

        public void Switch(ModEntry m,bool on){
            Idle();
            if(m.Core)throw new Trouble("The game needs this one to run other mods. It stays on.");
            string home=HomeOf(m.Folder),to=Path.Combine(on?home:Off(home),Path.GetFileName(m.Folder));
            if(m.On==on)return;
            if(Directory.Exists(to))throw new Trouble("A folder named "+Path.GetFileName(to)+" is already there. Move or delete one of them first.");
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            Directory.Move(m.Folder,to);
            Tidy(Off(home));
        }
        string HomeOf(string folder){
            string parent=Path.GetDirectoryName(folder);
            var home=homes.FirstOrDefault(h=>Same(h,parent) || Same(Off(h),parent));
            if(home==null)throw new Trouble("That mod is not in this game.");
            return home;
        }
        static bool Same(string a,string b){return String.Equals(a.TrimEnd('\\'),b.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
        static void Tidy(string dir){if(Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);}

        // Installs or updates from a folder or a zip. Returns what was installed.
        // Everything is prepared to one side first, so a failure leaves the old copy working.
        public List<ModEntry> Install(string source){
            Idle();
            string side=Path.Combine(Off(homes[0]),".work-"+Guid.NewGuid().ToString("N"));
            var sides=new List<string>{side};
            Directory.CreateDirectory(side);
            try{
                string fresh=Path.Combine(side,"new");
                if(Directory.Exists(source)){
                    if(!File.Exists(Path.Combine(source,"ModInfo.xml")))throw new Trouble("That folder is not a mod. It has no ModInfo.xml.");
                    Copy(source,Path.Combine(fresh,Path.GetFileName(source.TrimEnd('\\','/'))));
                }else Unpack(source,fresh);
                var found=new List<string>();
                Search(fresh,found,0);
                if(found.Count==0)throw new Trouble("There is no mod in that file. A mod has a ModInfo.xml.");
                var done=new List<ModEntry>();
                foreach(var f in found){
                    var m=Read(f);
                    if(m.Name=="TFP_Harmony" || Path.GetFileName(f)==Harmony)continue; // Comes with the game.
                    // A mod at the top of a zip has no folder name of its own.
                    string leaf=Same(f,fresh)?Clean(m.Name):Path.GetFileName(f);
                    var old=Mods().Where(x=>x.Name==m.Name).ToArray();
                    var keep=old.FirstOrDefault(x=>x.On)??old.FirstOrDefault();
                    if(m.Ours && keep!=null && File.Exists(RulesFile(keep)) && File.Exists(RulesFile(m)))
                        Rules.Carry(RulesFile(keep),RulesFile(m));
                    string home=keep==null?homes[0]:HomeOf(keep.Folder),to=keep==null?Path.Combine(home,leaf):Path.Combine(home,Path.GetFileName(keep.Folder));
                    if((keep==null || !keep.On) && Directory.Exists(to))throw new Trouble("Another mod already uses the folder "+Path.GetFileName(to)+".");
                    Directory.CreateDirectory(home);
                    // The other Mods folder can be on another drive, where folders cannot simply be moved.
                    string near=Path.Combine(Off(home),Path.GetFileName(side)),ready=f,was=null;
                    if(!Same(near,side)){sides.Add(near);ready=Path.Combine(near,"new-"+done.Count);Copy(f,ready);}
                    if(keep!=null){was=Path.Combine(near,"old-"+done.Count);Directory.CreateDirectory(near);Directory.Move(keep.Folder,was);}
                    try{Directory.Move(ready,to);}
                    catch{
                        if(was!=null)try{Directory.Move(was,keep.Folder);}
                        catch(Exception e){
                            if(!(e is IOException || e is UnauthorizedAccessException))throw;
                            sides.Remove(near);sides.Remove(side); // Never clean away the only copy.
                            throw new Trouble("The update failed and Windows would not put the old copy back. It is safe in "+was+".");
                        }
                        throw;
                    }
                    m=Read(to);m.On=true;done.Add(m);
                }
                if(done.Count==0)throw new Trouble("That mod already comes with the game.");
                return done;
            }finally{
                foreach(var d in sides)try{if(Directory.Exists(d))Directory.Delete(d,true);Tidy(Path.GetDirectoryName(d));}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        static string Clean(string name){
            var bad=Path.GetInvalidFileNameChars();
            string s=new string(name.Select(c=>bad.Contains(c)?'_':c).ToArray()).Trim(' ','.');
            return s==""?"Mod":s;
        }
        static void Search(string dir,List<string> found,int depth){
            if(File.Exists(Path.Combine(dir,"ModInfo.xml"))){found.Add(dir);return;}
            if(depth<4)foreach(var d in Directory.GetDirectories(dir))Search(d,found,depth+1);
        }
        static void Copy(string from,string to){
            Directory.CreateDirectory(to);
            foreach(var f in Directory.GetFiles(from))File.Copy(f,Path.Combine(to,Path.GetFileName(f)));
            foreach(var d in Directory.GetDirectories(from))Copy(d,Path.Combine(to,Path.GetFileName(d)));
        }
        static void Unpack(string zip,string to){
            const long Most=4L<<30;
            string root=Path.GetFullPath(to)+"\\";
            Directory.CreateDirectory(to);
            try{
                using(var z=ZipFile.OpenRead(zip)){
                    if(z.Entries.Count>50000 || z.Entries.Sum(e=>e.Length)>Most)throw new Trouble("That zip is far too big to be a mod.");
                    foreach(var e in z.Entries){
                        // A zip can name files outside its own folder. Refuse the whole thing.
                        string path=Path.GetFullPath(Path.Combine(root,e.FullName.Replace('/','\\')));
                        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new Trouble("That zip tries to write outside its folder. It was not installed.");
                        if(e.FullName.EndsWith("/",StringComparison.Ordinal) || e.FullName.EndsWith("\\",StringComparison.Ordinal)){Directory.CreateDirectory(path);continue;}
                        Directory.CreateDirectory(Path.GetDirectoryName(path));
                        e.ExtractToFile(path);
                    }
                }
            }catch(InvalidDataException){throw new Trouble("That file is not a zip, or it is damaged.");}
            catch(ArgumentException){throw new Trouble("That zip has file names Windows cannot use.");}
            catch(NotSupportedException){throw new Trouble("That zip has file names Windows cannot use.");}
        }
    }
}
