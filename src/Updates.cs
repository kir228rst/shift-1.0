using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

// Stable releases of this repository only. Never accept a URL from local settings.
internal sealed class ReleaseInfo {
    internal const string Repository="kir228rst/shift-1.0";
    internal const string Feed="https://api.github.com/repos/"+Repository+"/releases/latest";
    internal const int Limit=64*1024*1024;
    internal static readonly Version RunningVersion=typeof(Shift).Assembly.GetName().Version;
    internal static readonly string Executable=typeof(Shift).Assembly.Location;
    internal Version Version;
    internal string Digest,Download;
    internal long Size;

    internal static ReleaseInfo Parse(string json,Version current){
        var manifest=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
        if(manifest==null||!(manifest["draft"] is bool)||!(manifest["prerelease"] is bool))throw new InvalidDataException();
        if((bool)manifest["draft"]||(bool)manifest["prerelease"])return null;
        string tag=manifest["tag_name"] as string;
        if(!Regex.IsMatch(tag??"",@"\Av\d{1,4}\.\d{1,4}(\.\d{1,4})?\z"))throw new InvalidDataException();
        var parsed=new Version(tag.Substring(1));
        var target=new Version(parsed.Major,parsed.Minor,Math.Max(0,parsed.Build),0);
        if(target<=current)return null;
        var assets=(System.Collections.IEnumerable)manifest["assets"];
        string expected="https://github.com/"+Repository+"/releases/download/"+tag+"/Shift.exe";
        foreach(Dictionary<string,object> asset in assets){
            if((asset["name"] as string)!="Shift.exe")continue;
            string hash=asset["digest"] as string;
            long bytes=Convert.ToInt64(asset["size"]);
            if((asset["browser_download_url"] as string)!=expected||(asset["state"] as string)!="uploaded"
                 ||bytes<=0||bytes>Limit||!Regex.IsMatch(hash??"",@"\Asha256:[0-9a-fA-F]{64}\z"))throw new InvalidDataException();
            return new ReleaseInfo{Version=target,Size=bytes,Digest=hash.Substring(7),Download=expected};
        }
        throw new InvalidDataException();
    }

    internal static void Fetch(string address,Stream dest,long max,CancellationToken cancel,bool art=false){
        Uri uri=new Uri(address);
        for(int hops=0;hops<5;hops++){
            cancel.ThrowIfCancellationRequested();
            string[] hosts={"github.com","api.github.com","release-assets.githubusercontent.com",
                "objects.githubusercontent.com","github-releases.githubusercontent.com"};
            if(uri.Scheme!=Uri.UriSchemeHttps||!uri.IsDefaultPort||uri.UserInfo!=""||(art?!Library.TrustedImage(uri.AbsoluteUri):!hosts.Contains(uri.Host)))
                throw new InvalidDataException();
            var req=(HttpWebRequest)WebRequest.Create(uri);
            req.UserAgent="SHIFT-Launcher/"+RunningVersion.ToString(3);
            req.AllowAutoRedirect=false;req.Timeout=art?8500:45000;req.ReadWriteTimeout=art?8500:35000;
            req.Accept=art?"image/*":uri.Host=="api.github.com"?"application/vnd.github+json":"application/octet-stream";
            using(cancel.Register(req.Abort))
            using(var response=(HttpWebResponse)req.GetResponse()){
                int code=(int)response.StatusCode;
                if(code==301||code==302||code==303||code==307||code==308){
                    uri=new Uri(uri,response.Headers["Location"]);continue;
                }
                if(code!=200||response.ContentLength>max)throw new InvalidDataException();
                using(var stream=response.GetResponseStream()){
                    var buffer=new byte[65536];int n;
                    while((n=stream.Read(buffer,0,buffer.Length))>0){
                        cancel.ThrowIfCancellationRequested();
                        if(dest.Length+n>max)throw new InvalidDataException();
                        dest.Write(buffer,0,n);
                    }
                }
                return;
            }
        }
        throw new InvalidDataException();
    }
    internal static ReleaseInfo Latest(Version installed,CancellationToken cancel){
        for(int attempt=0;;attempt++){
            try{return ReadLatest(installed,cancel);}
            catch(WebException failure){
                if(attempt!=0||cancel.IsCancellationRequested||failure.Status==WebExceptionStatus.ProtocolError)throw;
                if(cancel.WaitHandle.WaitOne(1200))cancel.ThrowIfCancellationRequested();
            }
        }
    }
    static ReleaseInfo ReadLatest(Version installed,CancellationToken cancel){
        using(var response=new MemoryStream()){
            Fetch(Feed,response,1024*1024,cancel);
            return Parse(Encoding.UTF8.GetString(response.ToArray()),installed);
        }
    }
    internal static string Hash(Stream input){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
    }
    internal static Version CheckIdentity(string path){
        var assembly=AssemblyName.GetAssemblyName(path);
        if(!String.Equals(assembly.Name,"Shift",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        return assembly.Version;
    }
    internal void Verify(string path){
        using(var file=File.OpenRead(path)){
            if(file.Length!=Size||!string.Equals(Hash(file),Digest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException();
        }
        if(CheckIdentity(path)!=Version)throw new InvalidDataException();
    }
    internal void Stage(CancellationToken cancel){
        var directory=Path.GetDirectoryName(Executable);
        string temporary=Path.Combine(directory,".shift-"+Guid.NewGuid().ToString("N")+".tmp");
        string backup=Executable+".shift-previous";
        using(var current=Process.GetCurrentProcess()){
            if(!string.Equals(current.MainModule.FileName,Executable,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException();
        }
        bool ownTemporary=false;
        try{
            // Do not create a partial file during a slow or interrupted network transfer.
            using(var data=new MemoryStream((int)Size)){
                Fetch(Download,data,Size,cancel);cancel.ThrowIfCancellationRequested();
                data.Position=0;
                if(data.Length!=Size||!string.Equals(Hash(data),Digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    ownTemporary=true;data.WriteTo(file);file.Flush(true);
                }
            }
            cancel.ThrowIfCancellationRequested();
            Verify(temporary);
            if((File.GetAttributes(Executable)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            if(CheckIdentity(Executable)!=RunningVersion)throw new IOException();
            if(Version<=RunningVersion)throw new InvalidDataException();
            if(File.Exists(backup))throw new IOException("Backup already exists");
            cancel.ThrowIfCancellationRequested();
            // The currently running image stays mapped until the user quits the app.
            File.Replace(temporary,Executable,backup);
        }finally{
            try{if(ownTemporary&&File.Exists(temporary))File.Delete(temporary);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    internal static void RetireBackup(){
        string backup=Executable+".shift-previous";
        try{
            if(File.Exists(backup)&&(File.GetAttributes(backup)&FileAttributes.ReparsePoint)==0
                &&CheckIdentity(backup)<RunningVersion)File.Delete(backup);
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(BadImageFormatException){}
    }
}

partial class Shift {
    readonly DispatcherTimer updateTimer=new DispatcherTimer(DispatcherPriority.ApplicationIdle);
    CancellationTokenSource updateRequest;
    Version installedUpdate;
    string updateText="Проверка ещё не выполнялась";
    TextBlock updateMessage;
    Button updateButton;
    bool exiting;
    void InitUpdates(){
        if(testing)return;
        updateTimer.Interval=TimeSpan.FromSeconds(5);
        updateTimer.Tick+=delegate{
            updateTimer.Interval=TimeSpan.FromHours(6);
            if(p.AutoUpdate&&installedUpdate==null)CheckForUpdates(false);
        };
        ContentRendered+=delegate{
            ReleaseInfo.RetireBackup();
            updateTimer.Start();
        };
        Closing+=delegate{
            exiting=true;updateTimer.Stop();
            if(updateRequest!=null)updateRequest.Cancel();
        };
    }
    static string VersionLabel(Version v){return v.ToString(v.Build>0?3:2);}
    void UpdateStatus(string message){
        updateText=message;
        if(updateMessage==null||!modal||updateMessage.Parent!=modalBody)return;
        updateMessage.Text=message;
        bool busy=updateRequest!=null;
        updateButton.Content=T(installedUpdate!=null?"Перезапустить SHIFT":busy?"Идёт проверка…":"Проверить и обновить",15,Contrast,700);
        updateButton.IsEnabled=!busy;updateButton.Opacity=busy?.55:1;
    }
    async void CheckForUpdates(bool manual){
        if(testing||exiting||updateRequest!=null||installedUpdate!=null)return;
        var request=new CancellationTokenSource(TimeSpan.FromMinutes(3));
        updateRequest=request;var token=request.Token;
        string result="";
        UpdateStatus("Проверяю GitHub Releases…");
        try{
            var latest=await Task.Run(()=>ReleaseInfo.Latest(ReleaseInfo.RunningVersion,token),token);
            token.ThrowIfCancellationRequested();
            if(latest==null){
                result="Установлена последняя версия  ·  "+DateTime.Now.ToString("HH:mm");
            }else{
                UpdateStatus("Загружаю и проверяю SHIFT "+VersionLabel(latest.Version)+"…");
                await Task.Run(()=>latest.Stage(token),token);
                installedUpdate=latest.Version;updateTimer.Stop();
                result="SHIFT "+VersionLabel(installedUpdate)+" готов. Новая версия откроется при следующем запуске.";
                if(!exiting)Note("Обновление SHIFT готово к перезапуску");
            }
        }catch(Exception e){
            result=token.IsCancellationRequested?(p.AutoUpdate||manual?"Время ожидания истекло":"Автообновление выключено"):
                e is WebException?"GitHub недоступен. Повторите проверку позже.":
                e is InvalidDataException||e is BadImageFormatException?"Проверка релиза не пройдена. Текущая версия сохранена.":
                e is UnauthorizedAccessException?"Нет прав на запись в папку SHIFT. Перенесите приложение в доступную папку.":
                "Не удалось установить обновление. Закройте другие копии SHIFT и повторите проверку.";
        }finally{
            request.Dispose();updateRequest=null;
            if(!exiting)UpdateStatus(result);
        }
    }
    void UpdateSettings(StackPanel st){
        var intro=Put(st,T("SHIFT  "+VersionLabel(ReleaseInfo.RunningVersion),19,white,700),2,3,6,9);
        intro.FontFamily=heading;
        Put(st,T("Стабильные версии  ·  GitHub / kir228rst / shift-1.0",14,muted,500),2,0,6,20);
        Toggle(st,"Автообновление",p.AutoUpdate,()=>{
            p.AutoUpdate=!p.AutoUpdate;
            if(!p.AutoUpdate&&updateRequest!=null)updateRequest.Cancel();
            if(p.AutoUpdate)CheckForUpdates(false);
        });
        var about=Put(st,T("SHIFT проверяет обновления при запуске и раз в 6 часов. Новая версия загружается в фоне и открывается при следующем запуске. Настройки и игры сохраняются.",14,muted),2,6,5,21);
        about.TextWrapping=TextWrapping.Wrap;about.LineHeight=22;
        updateMessage=Put(st,T(updateText,15,white,600),2,0,6,14);
        updateMessage.TextWrapping=TextWrapping.Wrap;
        updateButton=Put(st,Keyed(Btn(T(""),()=>{
            if(installedUpdate==null){CheckForUpdates(true);return;}
            if(!lib.Save()){Note("Не удалось сохранить настройки");return;}
            try{
                Process.Start(new ProcessStartInfo(ReleaseInfo.Executable){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(ReleaseInfo.Executable)});
                Close();
            }catch{Note("Перезапустите SHIFT вручную");}
        },double.NaN,45,accent),"update-now"),0,0,6);
        UpdateStatus(updateText);
        var notes=Option(st,"Что нового в SHIFT "+VersionLabel(ReleaseInfo.RunningVersion),()=>ShowNotes(true),false,"\uE946");
        notes.Uid="notes-show";
    }
}
