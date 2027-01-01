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
        public int Id; public bool Auto;public DateTime Start;
    }
    static bool OptionalApp(string path,string game,string self){
        if(string.IsNullOrEmpty(path)||NetworkTool(path)||path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))return false;
        string name=Path.GetFileNameWithoutExtension(path);
        string[] essential={"explorer","dwm","cmd","powershell","pwsh","WindowsTerminal","taskmgr","ApplicationFrameHost",
            "Steam","steamwebhelper","EpicGamesLauncher","EpicWebHelper","RemotePlay","XboxPcApp","GamingServices","GameBar",
            "Battle.net","RiotClientServices","RiotClientUx","EADesktop","upc","UbisoftConnect","GalaxyClient","legendary-0.21.1-x64","Shift"};
        return !essential.Contains(name,StringComparer.OrdinalIgnoreCase)&&
            !path.Equals(game,StringComparison.OrdinalIgnoreCase)&&!path.Equals(self,StringComparison.OrdinalIgnoreCase);
    }
    IEnumerable<BackgroundApp> RunningApps(Game game,bool checkLibrary=true){
        int session;
        using(var me=Process.GetCurrentProcess())session=me.SessionId;
        var list=new List<BackgroundApp>();
        foreach(var proc in Process.GetProcesses()){
            using(proc)try{
                if(proc.SessionId!=session||proc.MainWindowHandle==IntPtr.Zero||string.IsNullOrEmpty(proc.MainWindowTitle))continue;
                string path=proc.MainModule.FileName;
                if(!OptionalApp(path,game==null?null:game.Target,ReleaseInfo.Executable))continue;
                if(checkLibrary&&IsGame(path))continue;
                var meta=FileVersionInfo.GetVersionInfo(path);
                if(NetworkTool(proc.MainWindowTitle)||NetworkTool(meta.ProductName)||NetworkTool(meta.FileDescription)||NetworkTool(meta.CompanyName))continue;
                long bytes=proc.WorkingSet64;
                list.Add(new BackgroundApp{File=path,Bytes=bytes,Id=proc.Id,Start=proc.StartTime,
                    Auto=AutomaticCandidate(path,meta.ProductName,IsIconic(proc.MainWindowHandle),bytes)});
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(NotSupportedException){}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return list;
    }
    bool IsGame(string path){
        return lib.Games.Any(g=>string.Equals(g.Target,path,StringComparison.OrdinalIgnoreCase)||string.Equals(g.Icon,path,StringComparison.OrdinalIgnoreCase));
    }
    void SessionSettings(){
        var st=EditorSheet("Программы во время игры");
        var selected=new HashSet<string>(p.CloseApps.Where(x=>!NetworkTool(x)),StringComparer.OrdinalIgnoreCase);
        var keep=new HashSet<string>(p.KeepApps,StringComparer.OrdinalIgnoreCase);
        int mode=p.SessionMode;
        var apps=RunningApps(null).GroupBy(x=>x.File,StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x=>x.Key,x=>x.OrderByDescending(a=>a.Bytes).First(),StringComparer.OrdinalIgnoreCase);
        var labels=new List<Action>();
        Action refresh=()=>{foreach(var redraw in labels)redraw();};
        var row=Put(st,Row(),0,0,0,9);
        var names=new[]{"Автоматически","Мой список","Выключено"};
        for(int i=0;i<3;i++){
            int n=i;var label=T(names[i],14,white,650);
            var b=Put(row,Keyed(Btn(label,()=>{mode=n;refresh();},166,40,hover),"mode-app-"+n),0,0,8);
            labels.Add(()=>{b.Background=B(mode==n?Tint:hover);label.Foreground=B(mode==n?shadeAccent:white);});
        }
        StoreText(st,"При запуске из SHIFT в любом режиме лаунчер дождётся игры, попросит выбранные программы закрыться и откроет их после выхода. Автовыбор учитывает только знакомые свёрнутые приложения от 64 МБ. Zapret и VPN исключены.");
        StoreText(st,"Нажмите на программу, чтобы изменить правило. Сохраните работу заранее. Содержимое окон и документы могут не восстановиться.");
        EditorButtons(st,"Сохранить",()=>{
            p.SessionMode=mode;p.CloseApps=selected.ToList();p.KeepApps=keep.ToList();Save();CloseSheet();Note("Программы во время игры  ·  "+names[mode]);
        });
        Option(st,"Сбросить исключения и ручной выбор",()=>{selected.Clear();keep.Clear();refresh();});
        if(apps.Count+selected.Count+keep.Count==0)StoreText(st,"Сейчас нет подходящих открытых окон.");
        foreach(string path in apps.Keys.Union(selected,StringComparer.OrdinalIgnoreCase).Union(keep,StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(k=>apps.ContainsKey(k)?apps[k].Bytes:0)){
            var line=T("",14,white,600);line.Margin=M(12);
            Action redraw=()=>{
                var app=apps.ContainsKey(path)?apps[path]:null;
                bool auto=mode==0&&app!=null&&app.Auto;
                bool close=mode!=2&&(selected.Contains(path)||auto&&!keep.Contains(path));
                string state=mode==2?"Выключено":keep.Contains(path)?"Оставить":selected.Contains(path)?"Закрыть":auto?"Авто · закрыть":"Пропустить";
                line.Text=Path.GetFileName(path)+"   ·   "+(app==null?"закрыто":app.Bytes/1048576+" МБ")+"   ·   "+state;
                line.Foreground=B(close?shadeAccent:white);
            };
            labels.Add(redraw);
            var b=Put(st,Btn(line,()=>{
                if(mode==2){Note("Сначала включите режим");return;}
                if(!keep.Remove(path)){
                    if(selected.Remove(path)||mode==0&&apps.ContainsKey(path)&&apps[path].Auto)keep.Add(path);
                    else selected.Add(path);
                }
                refresh();
            },double.NaN,39,hover,10,path),0,1,8,2);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
        }
        refresh();
    }
}
