using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using HandymanManager;
using Panel=HandymanManager.Panel;

// Presses the manager's real buttons against a made-up game, off screen, and photographs the window.
static class ManagerWindow {
    static int n;
    static void Is(bool ok,string what){n++;if(!ok)throw new Exception("Window: "+what);}
    static void Wait(Func<bool> done){
        var until=DateTime.Now.AddSeconds(20);
        while(!done()){
            if(DateTime.Now>until)throw new Exception("Window: gave up waiting");
            var f=new DispatcherFrame();
            var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};t.Tick+=(o,e)=>{t.Stop();f.Continue=false;};t.Start();
            Dispatcher.PushFrame(f);
        }
    }
    static void Photo(Panel p,string file){
        p.Window.UpdateLayout();var c=(FrameworkElement)p.Window.Content;
        int w=(int)(c.ActualWidth+36),h=(int)(c.ActualHeight+36);
        var v=new DrawingVisual();
        using(var d=v.RenderOpen()){d.DrawRectangle(p.Window.Background,null,new Rect(0,0,w,h));d.DrawRectangle(new VisualBrush(c){Stretch=Stretch.None},null,new Rect(18,18,c.ActualWidth,c.ActualHeight));}
        var b=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);b.Render(v);
        var e2=new PngBitmapEncoder();e2.Frames.Add(BitmapFrame.Create(b));using(var s=File.Create(file))e2.Save(s);
    }
    static void Press(Panel p,string name){p.Get<Button>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));}
    [STAThread] static int Main(string[] a){
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext()); // As inside a running app.
        string top=Path.Combine(a[1],"w"+Guid.NewGuid().ToString("N")),root=Path.Combine(top,"7 Days To Die");
        foreach(var m in new[]{new[]{"0_TFP_Harmony","TFP_Harmony","","1.0"},new[]{"Sample","Sample Backpack","Someone","2.1"}}){
            string d=Path.Combine(root,"Mods",m[0]);Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(d,"ModInfo.xml"),"<xml><Name value=\""+m[1]+"\"/><Author value=\""+m[2]+"\"/><Version value=\""+m[3]+"\"/></xml>");
        }
        File.WriteAllText(Path.Combine(root,"7DaysToDie.exe"),"");
        string memory=Path.Combine(top,"game.txt"),rules=Path.Combine(root,"Mods","Handyman","Config","blocks.xml");
        var none=new Panel(a[0],new string[0],null);
        Is(!none.Get<Button>("Install").IsEnabled && !none.Get<Button>("Play").IsEnabled && none.Get<TextBlock>("Status").Text.Contains("not found"),"explains a missing game");
        var p=new Panel(a[0],new[]{root},null,memory);
        p.Window.WindowStartupLocation=WindowStartupLocation.Manual;p.Window.Left=-4000;p.Window.Top=0;p.Window.ShowActivated=false;p.Window.ShowInTaskbar=false;p.Window.Show();
        Is(p.Get<TextBlock>("State").Text=="Not installed." && !p.Get<StackPanel>("Settings").IsEnabled,"starts without Handyman");
        Photo(p,Path.Combine(a[1],"window-new.png"));
        Press(p,"Install");Is(!((UIElement)p.Window.Content).IsEnabled,"locks while installing");
        Wait(()=>((UIElement)p.Window.Content).IsEnabled);
        Is(File.Exists(rules) && p.Get<TextBlock>("State").Text.StartsWith("Installed and on") && (string)p.Get<Button>("Install").Content=="Reinstall","installs: "+p.Get<TextBlock>("Status").Text);
        Is(p.Get<Slider>("Shelter").Value==10 && p.Get<Slider>("Days").Value==7 && !p.Get<Button>("Save").IsEnabled,"shows the installed settings");
        Photo(p,Path.Combine(a[1],"window-ready.png"));
        p.Get<Slider>("Shelter").Value=4;p.Get<Slider>("Days").Value=14;p.Get<CheckBox>("Comfort").IsChecked=false;
        Is(p.Get<Button>("Save").IsEnabled && p.Get<TextBlock>("DaysNote").Text.Contains("day 29") && Rules.From(rules).Shelter==10,"changes wait for Save");
        Photo(p,Path.Combine(a[1],"window-changed.png"));
        Press(p,"Save");var r=Rules.From(rules);
        Is(r.Shelter==4 && r.SeasonDays==14 && !r.Comfort && r.Seasons && !p.Get<Button>("Save").IsEnabled,"Save writes them");
        Press(p,"Reset");Is(p.Get<Slider>("Shelter").Value==10 && Rules.From(rules).Shelter==4,"defaults wait for Save too");
        Func<string,CheckBox> row=t=>p.Get<StackPanel>("List").Children.OfType<Border>().Select(b=>(CheckBox)b.Child).First(c=>System.Windows.Automation.AutomationProperties.GetName(c)==t);
        Is(!row("TFP_Harmony").IsEnabled,"the built-in mod cannot be switched");
        var s=row("Sample Backpack");s.IsChecked=false;s.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Is(!Directory.Exists(Path.Combine(root,"Mods","Sample")) && row("Sample Backpack").IsChecked==false,"switches a mod off");
        Is(Rules.From(rules).Shelter==10,"and saves waiting settings first");
        using(File.Open(Path.Combine(root,"Mods","Handyman","Handyman.dll"),FileMode.Open,FileAccess.Read,FileShare.Read)){
            var h=row("Handyman-NEXT");h.IsChecked=false;h.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }
        Is(row("Handyman-NEXT").IsChecked==true && File.Exists(rules) && p.Get<TextBlock>("Status").Text!="Handyman-NEXT is off.","a failed switch says so and shows the truth: "+p.Get<TextBlock>("Status").Text);
        Photo(p,Path.Combine(a[1],"window-trouble.png"));
        Is(File.ReadAllText(memory)==root,"remembers the game");
        p.Window.Width=900;p.Window.Height=600;Photo(p,Path.Combine(a[1],"window-small.png"));
        p.Window.Close();Directory.Delete(top,true);
        Console.WriteLine("Passed "+n+" window checks.");return 0;
    }
}
