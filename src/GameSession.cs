using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

partial class Shift {
    sealed class BackgroundApp {
        public string File;
        public long Bytes;
        public int Id;
    }
    static bool OptionalApp(string path,string game,string self){
        if(string.IsNullOrEmpty(path)||path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))return false;
        string name=Path.GetFileNameWithoutExtension(path);
        string[] essential={"explorer","dwm","cmd","powershell","pwsh","WindowsTerminal","taskmgr","ApplicationFrameHost",
            "Steam","steamwebhelper","EpicGamesLauncher","EpicWebHelper","RemotePlay","XboxPcApp","GamingServices","GameBar",
            "Battle.net","RiotClientServices","RiotClientUx","EADesktop","upc","UbisoftConnect","GalaxyClient","legendary-0.21.1-x64","Shift"};
        return !essential.Contains(name,StringComparer.OrdinalIgnoreCase)&&
            !path.Equals(game,StringComparison.OrdinalIgnoreCase)&&!path.Equals(self,StringComparison.OrdinalIgnoreCase);
    }
    IEnumerable<BackgroundApp> RunningApps(Game game){
        int session;
        using(var me=Process.GetCurrentProcess())session=me.SessionId;
        var list=new List<BackgroundApp>();
        foreach(var proc in Process.GetProcesses()){
            using(proc)try{
                if(proc.SessionId!=session||proc.MainWindowHandle==IntPtr.Zero||string.IsNullOrEmpty(proc.MainWindowTitle))continue;
                string path=proc.MainModule.FileName;
                if(!OptionalApp(path,game==null?null:game.Target,ReleaseInfo.Executable))continue;
                if(lib.Games.Any(g=>string.Equals(g.Target,path,StringComparison.OrdinalIgnoreCase)||string.Equals(g.Icon,path,StringComparison.OrdinalIgnoreCase)))continue;
                list.Add(new BackgroundApp{File=path,Bytes=proc.WorkingSet64,Id=proc.Id});
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(NotSupportedException){}
        }
        return list;
    }
    void SessionSettings(){
        var st=EditorSheet("Программы во время игры");
        var selected=new HashSet<string>(p.CloseApps,StringComparer.OrdinalIgnoreCase);
        var apps=RunningApps(null).GroupBy(x=>x.File,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x=>x.Key,x=>x.Sum(a=>a.Bytes),StringComparer.OrdinalIgnoreCase);
        StoreText(st,"Только в игровом режиме (F10). При запуске игры SHIFT попросит выбранные программы закрыться. Сохраните работу заранее. Программы могут запросить подтверждение или остаться в трее.");
        EditorButtons(st,"Сохранить",()=>{p.CloseApps=selected.ToList();Save();CloseSheet();Note("Выбрано программ  ·  "+selected.Count);});
        var labels=new List<Action>();
        Option(st,"Снять все отметки",()=>{selected.Clear();foreach(var redraw in labels)redraw();});
        if(apps.Count==0&&selected.Count==0)StoreText(st,"Сейчас нет подходящих открытых окон.");
        foreach(string path in apps.Keys.Union(selected,StringComparer.OrdinalIgnoreCase).OrderByDescending(k=>apps.ContainsKey(k)?apps[k]:0)){
            var line=T("",14,white,600);line.Margin=M(12);
            Action redraw=()=>{line.Text=(selected.Contains(path)?"✓    ":"+    ")+Path.GetFileName(path)+"   ·   "+(apps.ContainsKey(path)?apps[path]/1048576+" МБ":"закрыто");line.Foreground=B(selected.Contains(path)?shadeAccent:white);};
            labels.Add(redraw);redraw();
            var b=Put(st,Btn(line,()=>{if(!selected.Remove(path))selected.Add(path);redraw();},double.NaN,39,hover,10,path),0,1,8,2);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
        }
    }
    void FreeApps(Game game){
        if(!cinema||testing||p.CloseApps.Count==0)return;
        foreach(var app in RunningApps(game)){
            if(!p.CloseApps.Contains(app.File,StringComparer.OrdinalIgnoreCase))continue;
            try{
                using(var proc=Process.GetProcessById(app.Id)){
                    if(proc.MainModule.FileName.Equals(app.File,StringComparison.OrdinalIgnoreCase))proc.CloseMainWindow();
                }
            }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
        }
    }
}
