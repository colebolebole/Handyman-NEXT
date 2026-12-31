using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

[assembly:AssemblyTitle("Handyman-NEXT Manager")]
[assembly:AssemblyProduct("Handyman-NEXT Manager")]
[assembly:AssemblyVersion("0.1.0.0")]

namespace HandymanManager {
    // The window. Everything that touches game files is in Core.cs.
    public sealed class Panel {
        public readonly Window Window;
        readonly string bundle,userData,memory;
        Game game;ModEntry ours;
        bool filling,dirty,busy;

        public Panel(string bundle,string[] games,string userData,string memory=null){
            this.bundle=bundle;this.userData=userData;this.memory=memory;
            using(var s=typeof(Panel).Assembly.GetManifestResourceStream("Window.xaml"))Window=(Window)XamlReader.Load(s);
            foreach(var g in games)Get<ComboBox>("Games").Items.Add(g);
            Get<ComboBox>("Games").SelectionChanged+=(o,e)=>{var p=Get<ComboBox>("Games").SelectedItem as string;if(p!=null)Open(p);};
            Get<Button>("Browse").Click+=(o,e)=>Browse();
            Get<Button>("Install").Click+=(o,e)=>Install(this.bundle,false);
            Get<Button>("Add").Click+=(o,e)=>{
                var d=new OpenFileDialog{Title="Choose a mod",Filter="Mod zip|*.zip"};
                if(d.ShowDialog(Window)==true)Install(d.FileName,true);
            };
            Get<Button>("Save").Click+=(o,e)=>Try(()=>{if(Store())Say("Settings saved.");});
            Get<Button>("Reset").Click+=(o,e)=>{Show(new Rules());Changed();};
            Get<Button>("Play").Click+=(o,e)=>Play();
            Get<Slider>("Shelter").ValueChanged+=(o,e)=>Changed();
            Get<Slider>("Days").ValueChanged+=(o,e)=>Changed();
            foreach(var n in new[]{"Comfort","Seasons","ShutOff","Hazards"}){Get<CheckBox>(n).Checked+=(o,e)=>Changed();Get<CheckBox>(n).Unchecked+=(o,e)=>Changed();}
            Window.DragOver+=(o,e)=>{e.Effects=!busy && game!=null && e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            Window.Drop+=(o,e)=>{var f=e.Data.GetData(DataFormats.FileDrop) as string[];if(!busy && game!=null && f!=null && f.Length>0)Install(f[0],true);};
            Window.Activated+=(o,e)=>{if(!busy && !dirty && game!=null)Try(Fill);}; // Files may have changed outside.
            Window.Closing+=(o,e)=>{
                if(busy){e.Cancel=true;return;}
                if(!dirty)return;
                var a=MessageBox.Show(Window,"Save your changed settings first?","Handyman-NEXT Manager",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
                if(a==MessageBoxResult.Cancel || a==MessageBoxResult.Yes && !Try(()=>Store()))e.Cancel=true;
            };
            string last=null;
            try{if(memory!=null && File.Exists(memory))last=File.ReadAllText(memory).Trim();}catch(IOException){}catch(UnauthorizedAccessException){}
            if(last!=null && Game.Fits(last))Pick(last);
            else if(games.Length>0)Pick(games[0]);
            else{Fill();Say("7 Days to Die was not found. Choose its folder above.");}
        }
        public T Get<T>(string name) where T:class {return (T)Window.FindName(name);}
        void Pick(string path){
            var c=Get<ComboBox>("Games");
            var same=c.Items.Cast<string>().FirstOrDefault(i=>String.Equals(i,path,StringComparison.OrdinalIgnoreCase));
            if(same==null){c.Items.Add(path);same=path;}
            c.SelectedItem=same;
        }
        void Open(string path){
            // Settings belong to the game they were changed for.
            if(dirty)Try(()=>Store());
            dirty=false;game=new Game(path,userData);
            Try(()=>{Fill();Say(ours==null?"Ready to install Handyman-NEXT.":"");});
            try{if(memory!=null){Directory.CreateDirectory(Path.GetDirectoryName(memory));File.WriteAllText(memory,path);}}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        void Browse(){
            var d=new OpenFileDialog{Title="Find 7DaysToDie.exe or 7DaysToDieServer.exe",Filter="7 Days to Die|7DaysToDie.exe;7DaysToDieServer.exe"};
            if(d.ShowDialog(Window)==true)Pick(Path.GetDirectoryName(d.FileName));
        }
        void Say(string t,bool bad=false){var s=Get<TextBlock>("Status");s.Text=t;s.Foreground=(Brush)Window.FindResource(bad?"Amber":"Cream");}
        static string Plain(Exception e){
            if(e is Trouble)return e.Message;
            if(e is UnauthorizedAccessException)return "Windows did not allow that change. Close anything using the folder, or run this app as administrator.";
            if(e is IOException && e.Message.Contains("denied") || (e.HResult&0xFFFF)==32)return "Something is using that mod's files. Close the game, and any folder or program that has them open, then try again.";
            return "That did not work: "+e.Message;
        }
        static bool Expected(Exception e){return e is Trouble || e is IOException || e is UnauthorizedAccessException || e is System.Xml.XmlException || e is System.ComponentModel.Win32Exception;}
        bool Try(Action a){try{a();return true;}catch(Exception e){if(!Expected(e))throw;Say(Plain(e),true);return false;}}

        void Fill(){
            var list=Get<StackPanel>("List");list.Children.Clear();ours=null;
            var mods=game==null?new System.Collections.Generic.List<ModEntry>():game.Mods();
            ours=game==null?null:game.Handyman();
            foreach(var m in mods)list.Children.Add(Row(m));
            if(mods.Count==0)list.Children.Add(new TextBlock{Text=game==null?"No game chosen.":"No mods yet.",Foreground=(Brush)Window.FindResource("Dim")});
            bool packed=File.Exists(Path.Combine(bundle,"ModInfo.xml")),same=packed && ours!=null && Same();
            var install=Get<Button>("Install");
            install.Content=ours==null?"Install":same?"Reinstall":"Update";
            install.IsEnabled=game!=null && packed;
            Get<TextBlock>("State").Text=game==null?"Choose a game first.":(ours==null?"Not installed.":(ours.On?"Installed and on":"Installed but switched off")+", version "+ours.Version+(packed && !same?". This download has a different version.":"."))+
                (packed?"":" Keep this app beside its Handyman folder to install or update.");
            Get<Button>("Add").IsEnabled=game!=null;
            var play=Get<Button>("Play");play.IsEnabled=game!=null && !game.Server;play.Visibility=game!=null && game.Server?Visibility.Collapsed:Visibility.Visible;
            Rules r=null;
            if(ours!=null)try{r=Rules.From(Game.RulesFile(ours));}catch(Trouble){}catch(IOException){}
            Get<StackPanel>("Settings").IsEnabled=Get<Button>("Reset").IsEnabled=r!=null;
            Show(r??new Rules());dirty=false;Get<Button>("Save").IsEnabled=false;
        }
        // Versions can stay the same between test builds, so compare the program itself.
        bool Same(){
            string a=Path.Combine(bundle,"Handyman.dll"),b=Path.Combine(ours.Folder,"Handyman.dll");
            try{return File.Exists(a) && File.Exists(b) && File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));}catch(IOException){return false;}
        }
        FrameworkElement Row(ModEntry m){
            var text=new StackPanel{Margin=new Thickness(0,0,14,0)};
            text.Children.Add(new TextBlock{Text=m.Title,TextTrimming=TextTrimming.CharacterEllipsis});
            string about=m.Core?"Part of the game. Other mods need it.":m.Twice?"Installed twice. Switch one off.":String.Join(" by ",new[]{m.Version==""?"":"Version "+m.Version,m.Author}.Where(t=>t!="").ToArray());
            if(about=="")about=m.About;
            if(about!="")text.Children.Add(new TextBlock{Text=about,FontSize=12.5,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=(Brush)Window.FindResource(m.Twice?"Amber":"Dim")});
            var c=new CheckBox{Content=text,IsChecked=m.On,IsEnabled=!m.Core,Padding=new Thickness(0),ToolTip=m.About==""?null:m.About};
            System.Windows.Automation.AutomationProperties.SetName(c,m.Title);
            c.Click+=(o,e)=>{
                bool on=c.IsChecked==true;
                bool ok=Try(()=>{if(dirty)Store();game.Switch(m,on);});
                Try(Fill);
                if(ok)Say(m.Title+(on?" is on.":" is off."));
            };
            return new Border{Child=c,Padding=new Thickness(0,9,8,9),BorderThickness=new Thickness(0,0,0,1),BorderBrush=(Brush)Window.FindResource("Line")};
        }
        void Show(Rules r){
            filling=true;
            Get<Slider>("Shelter").Value=r.Shelter;Get<Slider>("Days").Value=r.SeasonDays;
            Get<CheckBox>("Comfort").IsChecked=r.Comfort;Get<CheckBox>("Seasons").IsChecked=r.Seasons;
            Get<CheckBox>("ShutOff").IsChecked=r.ShutOff;Get<CheckBox>("Hazards").IsChecked=r.Hazards;
            filling=false;Words();
        }
        void Changed(){if(filling)return;dirty=ours!=null;Get<Button>("Save").IsEnabled=dirty;Words();if(dirty)Say("Settings changed, not saved yet.");}
        void Words(){
            double s=Get<Slider>("Shelter").Value;int d=(int)Get<Slider>("Days").Value;bool on=Get<CheckBox>("Seasons").IsChecked==true;
            Get<TextBlock>("ShelterText").Text=s.ToString("0.#")+"°F";
            Get<TextBlock>("ShelterNote").Text=s>=30?"Same as the normal game. Heating and cooling hardly matter.":s>=18?"Mild. A roof handles most weather by itself.":s>=6?"A roof helps, but extreme weather needs heating or cooling.":"Harsh. Without heating or cooling, indoors is about as bad as outside.";
            Get<TextBlock>("DaysText").Text=d+(d==1?" day":" days");
            Get<TextBlock>("DaysNote").Text=on?"A full year takes "+d*4+" game days. Winter starts on day "+(d*2+1)+".":"Only used while seasons are on.";
            Get<Slider>("Days").IsEnabled=on;
        }
        bool Store(){
            if(ours==null)return false;
            new Rules{Shelter=Get<Slider>("Shelter").Value,SeasonDays=(int)Get<Slider>("Days").Value,Comfort=Get<CheckBox>("Comfort").IsChecked==true,Seasons=Get<CheckBox>("Seasons").IsChecked==true,
                ShutOff=Get<CheckBox>("ShutOff").IsChecked==true,Hazards=Get<CheckBox>("Hazards").IsChecked==true}.Save(Game.RulesFile(ours));
            dirty=false;Get<Button>("Save").IsEnabled=false;return true;
        }
        async void Install(string source,bool other){
            if(busy || game==null)return;
            if(other && MessageBox.Show(Window,"Mods can run any code on your PC. Only add ones you trust.\n\nAdd "+Path.GetFileName(source)+"?","Add a mod",MessageBoxButton.OKCancel,MessageBoxImage.Warning)!=MessageBoxResult.OK)return;
            if(dirty && !Try(()=>Store()))return;
            var to=game;var root=(UIElement)Window.Content;
            busy=true;root.IsEnabled=false;Say("Installing…");
            string said;bool bad=false;
            try{
                var got=await Task.Run(()=>to.Install(source));
                said=String.Join(", ",got.Select(m=>m.Title).ToArray())+(got.Count==1?" is installed.":" are installed.");
            }catch(Exception e){if(!Expected(e))throw;said=Plain(e);bad=true;}
            finally{busy=false;root.IsEnabled=true;}
            if(Try(Fill))Say(said,bad);
        }
        void Play(){
            Try(()=>{
                if(dirty)Store();
                if(game.Running())throw new Trouble("7 Days to Die is already running.");
                // Mods with code do not load under the game's anti-cheat, so this starts the game without it.
                Process.Start(new ProcessStartInfo(game.Program){WorkingDirectory=game.Root,UseShellExecute=true});
                Say("Starting the game without anti-cheat, which mods need.");
            });
        }
    }
}
