using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;

public class StoreTitle {
    public string Key,Title,Image;
    public bool Manual;
}

public partial class Library {
    internal const string EpicPrefix="com.epicgames.launcher://apps/";
    internal static bool ValidXbox(string id){
        return Regex.IsMatch(id??"",@"\A[A-Za-z0-9._-]{3,170}![A-Za-z0-9._-]{1,128}\z");
    }
    static bool ValidEpic(string key){
        return Regex.IsMatch(key??"",@"\A[A-Za-z0-9._-]{1,180}(:[A-Za-z0-9._-]{1,180}:[A-Za-z0-9._-]{1,180})?\z");
    }
    static string EpicKey(string target){
        if(target==null||!target.StartsWith(EpicPrefix,StringComparison.OrdinalIgnoreCase))return "";
        return Uri.UnescapeDataString(target.Substring(EpicPrefix.Length).Split('?')[0]).Split(':').Last();
    }
    static string CleanName(string name){
        if(string.IsNullOrWhiteSpace(name))return "";
        string clean=Regex.Replace(name.Trim(),@"[\p{Cc}\uFFFE\uFFFF]"," ");
        return clean.Length>220?clean.Substring(0,Char.IsHighSurrogate(clean[219])?219:220):clean;
    }
    internal static bool TrustedImage(string address){
        Uri url;
        return !string.IsNullOrWhiteSpace(address)&&address.Length<1600&&Uri.TryCreate(address,UriKind.Absolute,out url)
            &&url.Scheme=="https"&&url.IsDefaultPort&&url.UserInfo.Length==0
            &&new[]{"cdn1.epicgames.com","cdn2.epicgames.com","cdn2.unrealengine.com","cdn1.unrealengine.com","cdn-0001.qstv.on.epicgames.com"}.Contains(url.Host);
    }
    static string CoverUrl(Dictionary<string,object> meta){
        object raw;
        if(!meta.TryGetValue("keyImages",out raw)||!(raw is System.Collections.IEnumerable))return null;
        var images=((System.Collections.IEnumerable)raw).OfType<Dictionary<string,object>>()
            .Where(item=>TrustedImage(ReadField(item,"url"))).ToList();
        string[] types={"OfferImageWide","DieselStoreFrontWide","DieselGameBox","Thumbnail","OfferImageTall","DieselGameBoxTall"};
        foreach(string type in types){
            var image=images.FirstOrDefault(x=>ReadField(x,"type").Equals(type,StringComparison.OrdinalIgnoreCase));
            if(image!=null)return ReadField(image,"url");
        }
        return null;
    }
    internal static List<StoreTitle> ParseEpic(string json){
        var parser=new JavaScriptSerializer{MaxJsonLength=96*1024*1024};
        var rows=parser.Deserialize<Dictionary<string,object>[]>(json);
        var items=new List<StoreTitle>();
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var row in rows??new Dictionary<string,object>[0]){
            if(row==null)continue;
            string app=ReadField(row,"app_name"),title=CleanName(ReadField(row,"app_title"));
            if(title==""||app.Contains(":")||!ValidEpic(app)||ReadField(row,"is_dlc")=="True")continue;
            object value;
            var meta=row.TryGetValue("metadata",out value)?value as Dictionary<string,object>:null;
            meta=meta??new Dictionary<string,object>();
            if(meta.ContainsKey("mainGameItem")&&meta["mainGameItem"]!=null)continue;
            var key=ReadField(meta,"namespace")+":"+ReadField(meta,"id")+":"+app;
            if(!seen.Add(app))continue;
            items.Add(new StoreTitle{Key=ValidEpic(key)?key:app,Title=title,Image=CoverUrl(meta)});
        }
        if(items.Count==0)throw new InvalidDataException("Пустой каталог Epic Games");
        return items;
    }
    internal void MergeStores(){
        var epic=new Dictionary<string,Game>(StringComparer.OrdinalIgnoreCase);
        foreach(var g in Games.Where(x=>x.Platform=="Epic Games"))epic[EpicKey(g.Target)]=g;
        foreach(var item in P.EpicLibrary){
            if(item==null||!ValidEpic(item.Key)||string.IsNullOrWhiteSpace(item.Title))continue;
            var app=item.Key.Split(':').Last();
            Game game;
            if(!epic.TryGetValue(app,out game)){
                var launch=EpicPrefix+item.Key+"?action=launch";
                string id="epic:"+launch;
                var entry=P.Items.FirstOrDefault(e=>e.Id.StartsWith("epic:",StringComparison.OrdinalIgnoreCase)&&
                    string.Equals(EpicKey(e.Id.Substring(5)),app,StringComparison.OrdinalIgnoreCase));
                game=new Game{Id=entry==null?id:entry.Id,Name=item.Title,Platform="Epic Games",Installed=false,
                    Target=EpicPrefix+item.Key+"?action=install"};
                Put(game);
                epic[app]=game;
            }
            if(TrustedImage(item.Image)&&game.Poster==null){
                game.Wide=item.Image;
                if(game.Poster==null)game.Poster=item.Image;
            }
        }
        foreach(var item in P.XboxLibrary){
            if(item==null||!ValidXbox(item.Key)||string.IsNullOrWhiteSpace(item.Title))continue;
            string img=item.Image;
            if(img!=null&&(!Regex.IsMatch(img,@"\A[A-Za-z]:[\\/]")||!File.Exists(img)))img=null;
            Put(new Game{Id="xbox:"+item.Key,Platform="Xbox",Target=item.Key,Name=item.Title,Poster=img,Wide=img});
        }
    }
    internal static ProcessStartInfo XboxStart(string id){
        if(!ValidXbox(id))throw new InvalidDataException();
        return new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
            @"shell:AppsFolder\"+id){UseShellExecute=false};
    }
}

// Store credentials never go through SHIFT. Legendary owns the browser flow and session.
internal static class StoreImport {
    const string ToolUrl="https://github.com/legendary-gl/legendary/releases/download/0.21.1/legendary_windows_x64.exe";
    const string ToolHash="6be77857dc0a6dd33ea7442ce8b5291944ec6da53757f81ca95b57ce794baf5b";
    internal static string ToolPath{get{return Path.Combine(Library.Home,"legendary-0.21.1-x64.exe");}}
    static bool Verified(string file){
        using(var stream=File.OpenRead(file))return ReleaseInfo.Hash(stream).Equals(ToolHash,StringComparison.OrdinalIgnoreCase);
    }
    internal static void GetTool(CancellationToken token){
        Directory.CreateDirectory(Library.Home);
        string file=ToolPath;
        if(File.Exists(file)){
            if(!Verified(file))throw new InvalidDataException("Legendary");
            return;
        }
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                ReleaseInfo.Fetch(ToolUrl,output,17654404,token);
            token.ThrowIfCancellationRequested();
            if(!Verified(temp))throw new InvalidDataException("Legendary");
            File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static string ReadOutput(ProcessStartInfo info,int seconds,CancellationToken cancel){
        info.UseShellExecute=false;info.CreateNoWindow=true;
        info.RedirectStandardOutput=true;
        info.StandardOutputEncoding=Encoding.UTF8;
        info.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
        using(var proc=Process.Start(info)){
            var output=proc.StandardOutput.ReadToEndAsync();
            var timer=Stopwatch.StartNew();
            while(!proc.WaitForExit(200)){
                if(cancel.IsCancellationRequested||timer.Elapsed.TotalSeconds>seconds){
                    try{proc.Kill();}catch(InvalidOperationException){}
                    cancel.ThrowIfCancellationRequested();throw new TimeoutException();
                }
            }
            cancel.ThrowIfCancellationRequested();
            if(proc.ExitCode!=0)throw new InvalidOperationException();
            return output.GetAwaiter().GetResult().TrimStart('\uFEFF');
        }
    }
    internal static List<StoreTitle> Epic(bool signIn,CancellationToken cancel){
        GetTool(cancel);
        cancel.ThrowIfCancellationRequested();
        using(var locked=File.OpenRead(ToolPath)){
            if(!ReleaseInfo.Hash(locked).Equals(ToolHash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Legendary");
            if(signIn){
                // Only an explicit sign-in opens the interactive console/browser.
                using(var auth=Process.Start(new ProcessStartInfo(ToolPath,"auth"){UseShellExecute=true,WorkingDirectory=Library.Home})){
                    while(!auth.WaitForExit(350))cancel.ThrowIfCancellationRequested();
                    if(auth.ExitCode!=0)throw new InvalidOperationException();
                }
            }
            cancel.ThrowIfCancellationRequested();
            var command=new ProcessStartInfo(ToolPath,"list --platform Windows --include-non-installable --json"){WorkingDirectory=Library.Home};
            return Library.ParseEpic(ReadOutput(command,240,cancel));
        }
    }
    // Query only Windows registrations belonging to this user. Do not execute package files.
    const string AppsScript=@"[Console]::OutputEncoding=[Text.Encoding]::UTF8
$ErrorActionPreference='Stop'
$packages=@{}
foreach($p in Get-AppxPackage -PackageTypeFilter Main){$packages[$p.PackageFamilyName]=$p.InstallLocation}
$items=@(foreach($app in Get-StartApps){
  $key=$app.AppID
  if($key -notmatch '^[A-Za-z0-9._-]+![A-Za-z0-9._-]+$'){continue}
  $dir=$packages[$key.Split('!')[0]]
  if(!$dir){continue}
  $game=$false
  foreach($name in 'MicrosoftGame.config','xboxservices.config','XboxLive.config','Content\MicrosoftGame.config'){
    if(Test-Path -LiteralPath (Join-Path $dir $name) -PathType Leaf -ErrorAction SilentlyContinue){$game=$true;break}
  }
  $art=$null
  $assets=Join-Path $dir 'Assets'
  if(Test-Path -LiteralPath $assets -ErrorAction SilentlyContinue){
    $art=Get-ChildItem -LiteralPath $assets -Filter '*.png' -ErrorAction SilentlyContinue | Where-Object {$_.Name -match 'Wide310x150|Square310x310|Square150x150|StoreLogo'} | Sort-Object -Property Length -Descending | Select-Object -First 1 -ExpandProperty FullName
  }
  [pscustomobject]@{Key=[string]$key;Title=[string]$app.Name;Image=[string]$art;Manual=[bool](!$game)}
})
ConvertTo-Json -InputObject $items -Compress";
    internal static List<StoreTitle> Xbox(CancellationToken cancel){
        string ps=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        var cmd=new ProcessStartInfo(ps,"-NoLogo -NoProfile -NonInteractive -Command \""+AppsScript+"\"");
        string json=ReadOutput(cmd,50,cancel);
        var apps=new JavaScriptSerializer().Deserialize<StoreTitle[]>(json);
        if(apps==null||apps.Length==0)throw new InvalidOperationException();
        return apps.Where(x=>Library.ValidXbox(x.Key)&&!string.IsNullOrWhiteSpace(x.Title))
            .GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(group=>group.First()).OrderBy(x=>x.Title).ToList();
    }
    internal static List<StoreTitle> XboxGames(List<StoreTitle> installed,IEnumerable<StoreTitle> saved){
        var chosen=new HashSet<string>(saved.Where(x=>x!=null&&x.Manual).Select(x=>x.Key),StringComparer.OrdinalIgnoreCase);
        return installed.Where(x=>!x.Manual||chosen.Contains(x.Key)).ToList();
    }
}
