using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Shift {
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackageFamilyName(IntPtr process,ref uint length,StringBuilder family);

    // Unknown programs are never automatically selected. Never target network tools,
    // including entries left in the manual list by previous releases.
    static readonly string[] networkTools={
        "zapret","запрет","winws","windivert","goodbyedpi","byedpi","dpi-bypass","vpn","впн",
        "wireguard","wintun","openconnect","tunnel","tailscale","zerotier","outline","cloudflare","warp",
        "hiddify","amnezia","v2ray","xray","nekoray","nekobox","throne","sing-box","singbox","clash",
        "mihomo","happ","forticlient","anyconnect","surfshark","proton","mullvad","windscribe","adguard",
        "psiphon","lantern","proxifier","proxy","прокси","shadowsocks","tor browser","tunsafe","radmin",
        "hamachi","wstunnel","cisco secure","openforti","tun2socks","netch","wireproxy","nekoclient","open-vpn","hidemy","outlineclient","dnscrypt"
    };
    static bool NetworkTool(string text){
        return text!=null&&networkTools.Any(word=>text.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0);
    }
    static bool AutomaticCandidate(string path,string product,bool minimized,long bytes){
        if(!minimized||bytes<64L*1024*1024||NetworkTool(path)||NetworkTool(product)||string.IsNullOrEmpty(product))return false;
        // Only ordinary desktop clients with a persistent workspace and no document arguments.
        string name=Path.GetFileNameWithoutExtension(path);
        string[] names={"Telegram","Slack","WhatsApp","Viber","Notion","Trello","Todoist","Deezer","Spotify","Pinterest","Messenger","Element"};
        return names.Contains(name,StringComparer.OrdinalIgnoreCase)&&product.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0;
    }
    sealed class LaunchWatch {
        internal Game Game;
        internal Process Direct;
        internal string Path;
        internal DateTime Started;
        internal bool Confirmed;
        internal int Hits,Misses;
        internal bool Alive(){
            if(Direct!=null){
                try{if(!Direct.HasExited)return true;}catch(InvalidOperationException){}
                return false;
            }
            if(Game.Platform=="Steam"&&Game.Id.StartsWith("steam:")){
                string key=@"HKEY_CURRENT_USER\Software\Valve\Steam\Apps\"+Game.Id.Substring(6);
                if(Convert.ToString(Registry.GetValue(key,"Running",0))=="1")return true;
            }
            bool xbox=Game.Platform=="Xbox";
            if(!xbox&&string.IsNullOrEmpty(Game.Folder))return false;
            string folder=xbox?null:Game.Folder.TrimEnd('\\')+"\\";
            string family=xbox?Game.Target.Split('!')[0]:null;
            int session;
            using(var me=Process.GetCurrentProcess())session=me.SessionId;
            var processes=Process.GetProcesses();
            try{
                foreach(var proc in processes)try{
                    if(proc.SessionId!=session||proc.MainWindowHandle==IntPtr.Zero)continue;
                    if(xbox){
                        uint len=256;var buffer=new StringBuilder((int)len);
                        if(GetPackageFamilyName(proc.Handle,ref len,buffer)==0&&buffer.ToString().Equals(family,StringComparison.OrdinalIgnoreCase))return true;
                    }else{
                        string exe=proc.MainModule.FileName;
                        if(exe.StartsWith(folder,StringComparison.OrdinalIgnoreCase)&&!exe.Equals(ReleaseInfo.Executable,StringComparison.OrdinalIgnoreCase)
                            &&proc.StartTime.ToUniversalTime()>=Started.AddSeconds(-5))return true;
                    }
                }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(NotSupportedException){}
            }finally{foreach(var proc in processes)proc.Dispose();}
            return false;
        }
    }
    sealed class ClosedApp {
        internal string Path;
        internal DateTime Stamp;
        internal Process Original;
    }
    readonly List<ClosedApp> returning=new List<ClosedApp>();
    readonly List<LaunchWatch> sessions=new List<LaunchWatch>();
    readonly DispatcherTimer watchTimer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2)};
    bool checkingSessions;
    void InitSessions(){
        watchTimer.Tick+=CheckSessions;
        Closing+=delegate{
            watchTimer.Stop();
            foreach(var item in sessions)if(item.Direct!=null)item.Direct.Dispose();
            sessions.Clear();RestoreApps();
        };
    }
    bool OptimizeLaunch(Game game){
        return game.Installed&&!game.Tool&&p.SessionMode!=2&&(p.AutoApps||p.CloseApps.Count!=0);
    }
    void WatchGame(Game game,Process launched,string directPath=null){
        bool direct=game.Platform=="Windows"||game.Platform=="PlayStation";
        if(testing||!OptimizeLaunch(game)
            ||(direct&&launched==null)){
            if(launched!=null)launched.Dispose();return;
        }
        try{
            if(direct){
                string actual=launched.MainModule.FileName;
                if(!OptionalApp(actual,null,ReleaseInfo.Executable)&&game.Platform!="PlayStation"){launched.Dispose();return;}
                directPath=actual;
            }else if(launched!=null)launched.Dispose();
            sessions.Add(new LaunchWatch{Game=game,Direct=direct?launched:null,Path=directPath,Started=DateTime.UtcNow});
            watchTimer.Start();
        }catch(Exception){if(launched!=null)launched.Dispose();}
    }
    async void CheckSessions(object sender,EventArgs args){
        if(checkingSessions)return;
        checkingSessions=true;
        try{
            foreach(var item in sessions.ToArray()){
                bool alive;
                try{alive=await Task.Run(()=>item.Alive());}catch{alive=false;}
                if(!sessions.Contains(item))continue;
                if(alive){
                    item.Misses=0;
                    if(!item.Confirmed&&++item.Hits>=2){
                        item.Confirmed=true;
                        if(sessions.Count(s=>s.Confirmed)==1&&p.SessionMode!=2){
                            var apps=await Task.Run(()=>RunningApps(null,false).ToArray());
                            if(sessions.Contains(item)&&p.SessionMode!=2)FreeApps(item,apps);
                        }
                    }
                    continue;
                }
                item.Hits=0;
                if(item.Confirmed?++item.Misses<(item.Direct==null?3:1):item.Direct==null&&DateTime.UtcNow-item.Started<TimeSpan.FromMinutes(3))continue;
                sessions.Remove(item);if(item.Direct!=null)item.Direct.Dispose();
            }
            if(sessions.Count==0)RestoreApps();
            if(sessions.Count==0)watchTimer.Stop();
        }catch(Exception){RestoreApps();}
        finally{checkingSessions=false;}
    }
    void FreeApps(LaunchWatch watch,IEnumerable<BackgroundApp> apps){
        foreach(var app in apps){
            if(!WantsClose(app)||!OptionalApp(app.File,watch.Path,ReleaseInfo.Executable)||IsGame(app.File))continue;
            if(watch.Game.Platform!="Windows"&&watch.Game.Folder!=null&&app.File.StartsWith(watch.Game.Folder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))continue;
            if(returning.Any(c=>c.Path.Equals(app.File,StringComparison.OrdinalIgnoreCase)))continue;
            Process proc=null;
            try{
                proc=Process.GetProcessById(app.Id);
                if(proc.StartTime!=app.Start||!proc.MainModule.FileName.Equals(app.File,StringComparison.OrdinalIgnoreCase)
                    ||NetworkTool(proc.MainWindowTitle)||proc.MainWindowHandle==IntPtr.Zero)continue;
                if(!p.CloseApps.Contains(app.File,StringComparer.OrdinalIgnoreCase)&&!IsIconic(proc.MainWindowHandle))continue;
                var entry=new ClosedApp{Original=proc,Path=app.File,Stamp=File.GetLastWriteTimeUtc(app.File)};
                if(proc.CloseMainWindow()){returning.Add(entry);proc=null;}
            }catch(Exception){}finally{if(proc!=null)proc.Dispose();}
        }
    }
    bool WantsClose(BackgroundApp app){
        if(p.SessionMode==2||NetworkTool(app.File)||p.KeepApps.Contains(app.File,StringComparer.OrdinalIgnoreCase))return false;
        return p.CloseApps.Contains(app.File,StringComparer.OrdinalIgnoreCase)||(p.AutoApps&&app.Auto);
    }
    static bool StillRunning(string path){
        var others=Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path));
        try{
            foreach(var other in others)try{
                if(other.MainModule.FileName.Equals(path,StringComparison.OrdinalIgnoreCase))return true;
            }catch(Exception){return true;}
            return false;
        }finally{foreach(var other in others)other.Dispose();}
    }
    void RestoreApps(){
        int failures=0;
        foreach(var entry in returning){
            try{
                if(!entry.Original.HasExited||StillRunning(entry.Path)||NetworkTool(entry.Path))continue;
                if(!File.Exists(entry.Path)||File.GetLastWriteTimeUtc(entry.Path)!=entry.Stamp){failures++;continue;}
                using(var started=Process.Start(new ProcessStartInfo(entry.Path){
                    UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(entry.Path),WindowStyle=ProcessWindowStyle.Minimized
                })){}
            }catch(Exception){failures++;}
            finally{entry.Original.Dispose();}
        }
        returning.Clear();
        if(failures>0&&!exiting)Note("Не удалось вернуть программ  ·  "+failures);
    }
}
