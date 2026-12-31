using System;
using System.IO;
using System.Linq;
using System.Windows;
using Microsoft.Win32;

namespace HandymanManager {
    static class Program {
        [STAThread] static void Main(){
            var app=new Application();
            app.DispatcherUnhandledException+=(o,e)=>{MessageBox.Show("Something unexpected went wrong.\n\n"+e.Exception.Message,"Handyman-NEXT Manager",MessageBoxButton.OK,MessageBoxImage.Error);e.Handled=true;};
            string steam=null;
            using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))if(k!=null)steam=k.GetValue("SteamPath") as string;
            string bundle=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Handyman");
            string memory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HandymanManager","game.txt");
            app.Run(new Panel(bundle,Game.Find(steam).ToArray(),Game.UserData,memory).Window);
        }
    }
}
