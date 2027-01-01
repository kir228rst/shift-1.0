using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Checks {
    [STAThread] public static int Main(){
        if(Path.GetFileName(ReleaseInfo.Executable).StartsWith("SessionFixture-")){
            var dialog=new Window{Title="SHIFT isolated test",ShowInTaskbar=true,Left=-16000,Top=-16000,Width=80,Height=80,Opacity=0};
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
            timer.Tick+=delegate{dialog.Close();};timer.Start();
            return new Application().Run(dialog);
        }
        string sandbox=Path.Combine(Path.GetTempPath(),"ShiftChecks-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandbox);
        Library.Home=sandbox;Library.Config=Path.Combine(sandbox,"library.xml");
        try{
            var app=new Application();
            var win=new Shift(true){ShowInTaskbar=false,Opacity=0,WindowStartupLocation=WindowStartupLocation.Manual,Left=-12000,Width=1440,Height=844};
            int result=1;
            win.ContentRendered+=delegate{
                try {win.Verify();File.AppendAllText("checks.log","PASS\n");result=0;}
                catch(Exception e){File.AppendAllText("checks.log",e.ToString());}
                finally {win.Close();}
            };
            app.Run(win);
            return result;
        }catch(Exception e){File.AppendAllText("checks.log",e.ToString());return 1;}
        finally{
            foreach(string path in Directory.GetFiles(sandbox))File.Delete(path);
            Directory.Delete(sandbox);
        }
    }
}

partial class Shift {
    static void Check(bool success,string label){
        if(!success)throw new Exception("Failed: "+label);
        File.AppendAllText("checks.log",label+" OK\n");
    }
    void Capture(string name){
        UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var stream=File.Create(name+".png"))png.Save(stream);
    }
    Control FindControl(string id){
        UpdateLayout();
        var controls=ControlsOf(modalBody??root as Panel).ToList();
        var item=controls.Find(c=>c.Uid==id);
        if(item==null)throw new Exception("Missing "+id+" in "+string.Join(" ",controls.Select(c=>c.Uid)));
        return item;
    }
    void Click(string id){
        var b=(Button)FindControl(id);
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        UpdateLayout();
    }
    void Inject(int bits){
        HandleInput(new GamepadState{buttons=(ushort)bits},DateTime.UtcNow);
        HandleInput(new GamepadState(),DateTime.UtcNow);
        UpdateLayout();
    }
    static void CheckUpdates(){
        var v=ReleaseInfo.RunningVersion;
        string tag="v"+VersionLabel(v);
        string digest;
        using(var file=File.OpenRead(ReleaseInfo.Executable))digest=ReleaseInfo.Hash(file);
        var record=new {
            draft=false,prerelease=false,tag_name=tag,
            assets=new[]{new {name="Shift.exe",state="uploaded",digest="sha256:"+digest,
                browser_download_url="https://github.com/"+ReleaseInfo.Repository+"/releases/download/"+tag+"/Shift.exe",
                size=new FileInfo(ReleaseInfo.Executable).Length}}
        };
        var json=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(record);
        var old=new Version(0,8,0,0);
        Check(ReleaseInfo.Parse(json,v)==null&&ReleaseInfo.Parse(json,new Version(99,0,0,0))==null,"No reinstall or downgrade");
        Check(ReleaseInfo.Parse(json.Replace("\"prerelease\":false","\"prerelease\":true"),old)==null,"No preview update");
        Check(ReleaseInfo.Parse(json.Replace("\"draft\":false","\"draft\":true"),old)==null,"No draft update");
        var update=ReleaseInfo.Parse(json,old);
        Check(update.Version==v,"Release tag matches assembly");
        update.Verify(ReleaseInfo.Executable);
        bool denied=false;
        try{ReleaseInfo.Parse(json.Replace("github.com","example.org"),old);}catch(InvalidDataException){denied=true;}
        Check(denied,"Reject untrusted download source");
        denied=false;update.Digest=new string('0',64);
        try{update.Verify(ReleaseInfo.Executable);}catch(InvalidDataException){denied=true;}
        Check(denied,"Reject wrong digest");
        denied=false;update.Digest=digest;update.Version=old;
        try{update.Verify(ReleaseInfo.Executable);}catch(InvalidDataException){denied=true;}
        Check(denied,"Reject wrong binary version");
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
    static extern IntPtr SendTestKey(IntPtr window,int message,IntPtr key,IntPtr flags);
    void VerifyAutoScreen(){
        var connected=new PadSample{Slot=1};
        var unplugged=new PadSample();
        Check(options.AutoBigScreen&&!full&&!cinema,"Auto Big Screen default");
        p.GridMode=true;Go(0);var previous=cur;
        ApplyControllerSample(connected);
        Check(cinema&&full&&autoScreenActive&&!GridView,"Connected controller enters Big Screen");
        ApplyControllerSample(unplugged);
        Check(cinema&&full,"Brief signal drop keeps Big Screen");
        ApplyControllerSample(new PadSample{Slot=2});
        Check(cinema&&full&&autoScreenActive,"Another controller stays connected");
        ApplyControllerSample(unplugged);ApplyControllerSample(unplugged);
        Check(!full&&!cinema&&!usingPad&&GridView&&cur==previous,"Last controller restores grid and selection");
        ApplyControllerSample(connected);ScreenShortcut();ApplyControllerSample(connected);
        Check(!full&&!cinema,"Manual exit respected until reconnection");
        ApplyControllerSample(unplugged);ApplyControllerSample(unplugged);
        ToggleMode();ApplyControllerSample(connected);ApplyControllerSample(unplugged);ApplyControllerSample(unplugged);
        Check(cinema&&full&&!autoScreenActive,"Manual Big Screen survives disconnect");
        ToggleMode();Fullscreen();ApplyControllerSample(connected);
        Check(cinema&&autoScreenActive,"Controller upgrades existing fullscreen");
        ApplyControllerSample(unplugged);ApplyControllerSample(unplugged);
        Check(full&&!cinema&&GridView,"Disconnect restores existing fullscreen");
        Fullscreen();ApplyControllerSample(connected);
        Settings();Click("settings2");Click("auto-screen1");
        Check(!full&&!cinema&&!options.AutoBigScreen&&modal,"Toggle off restores window immediately");
        Check(lib.Save()&&!new Library().P.Controller.AutoBigScreen,"Automatic mode preference persists");
        ApplyControllerSample(connected);Check(!cinema&&!full,"Disabled preference blocks automatic entry");
        Click("auto-screen0");ApplyControllerSample(connected);
        Check(cinema&&autoScreenActive&&modal,"Re-enable with controller already attached");
        Click("on1");Check(!full&&!cinema,"Controller controls off releases automatic mode");
        Click("on0");Cancel();ApplyControllerSample(unplugged);
        p.GridMode=false;Go(0);var before=infoView;
        Move(1);
        Check(before==infoView&&infoView.Name.Text==cur.Name,"Selection controls reused and title updated");
        var game=cur;bool was=game.E.Star;
        infoView.Star.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(game.E.Star!=was&&infoView.Favorite==game.E.Star,"Reused actions target the current game");
        Star(game);Go(0);
    }
    void VerifyScreenInput(){
        var hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
        var f10=new IntPtr(0x79);
        var game=new Game{Platform="Windows",Installed=true};
        Check(!full&&!cinema&&OptimizeLaunch(game),"Standard window optimization");
        Check(!OptimizeLaunch(new Game{Tool=true})&&!OptimizeLaunch(new Game{Installed=false}),"No cleanup on tools or installation");
        p.SessionMode=2;Check(!OptimizeLaunch(game),"Off applies in windowed mode");p.SessionMode=0;
        MainMenu();Click("session-menu");Check(FindControl("mode-app-0")!=null,"Program menu without F10");Cancel();
        usingPad=false;
        SendTestKey(hwnd,0x104,f10,new IntPtr(1));
        Check(cinema&&full&&OptimizeLaunch(game),"System F10 enters gaming mode");
        SendTestKey(hwnd,0x104,f10,new IntPtr(0x40000001));
        Check(cinema&&full,"Holding F10 is ignored");
        SendTestKey(hwnd,0x105,f10,new IntPtr(-1073741823));
        Inject(8);
        Check(padCursorHidden&&System.Windows.Input.Mouse.OverrideCursor==System.Windows.Input.Cursors.None,"Controller hides cursor");
        Check(!MovedPointer(padCursorAt)&&padCursorHidden,"Synthetic movement ignored");
        Check(MovedPointer(new System.Drawing.Point(padCursorAt.X+2,padCursorAt.Y))&&!padCursorHidden&&!usingPad,"Physical movement restores mouse");
        Inject(4);
        Check(padCursorHidden,"Controller hides pointer again");
        SendTestKey(hwnd,0x100,f10,new IntPtr(1));
        SendTestKey(hwnd,0x101,f10,new IntPtr(-1073741823));
        Check(!cinema&&!full&&!padCursorHidden&&System.Windows.Input.Mouse.OverrideCursor==null,"Normal F10 exits and releases cursor");
        Inject(8);Check(!padCursorHidden,"Windowed controller does not hide mouse");usingPad=false;
        Settings();
        SendTestKey(hwnd,0x104,f10,new IntPtr(1));
        Check(modal&&full&&cinema,"F10 preserves open settings");
        SendTestKey(hwnd,0x104,f10,new IntPtr(1));Cancel();
        Check(!full&&!modal,"Settings and fullscreen exit normally");
    }
    void VerifySession(){
        foreach(string name in new[]{"zapret-discord","winws","vpn","WireGuard","OpenVPN","Amnezia","Hiddify","Cloudflare WARP","sing-box","Tailscale","V2RayN","ProtonVPN","GoodbyeDPI","Happ"})
            Check(!OptionalApp(@"D:\Tools\"+name+".exe",null,null),"Protected "+name);
        const long big=90L*1024*1024;
        Check(AutomaticCandidate("Telegram.exe","Telegram Desktop",true,big)&&
            !AutomaticCandidate("Telegram.exe","Telegram Desktop",false,big)&&
            !AutomaticCandidate("Telegram.exe","Telegram Desktop",true,1000)&&
            !AutomaticCandidate("Spotify.exe","Spotify VPN",true,big)&&
            !AutomaticCandidate("other.exe","other",true,big),"Automatic selection guards");
        var dummy=new BackgroundApp{File="Slack.exe",Auto=true};
        Check(WantsClose(dummy),"Automatic mode enabled");
        p.KeepApps.Add(dummy.File);Check(!WantsClose(dummy),"User exception");p.KeepApps.Clear();
        p.SessionMode=1;Check(!WantsClose(dummy),"Manual mode only");
        p.CloseApps.Add(dummy.File);Check(WantsClose(dummy),"Manual opt-in");
        p.SessionMode=2;Check(!WantsClose(dummy),"Disabled mode");
        p.SessionMode=0;p.CloseApps.Clear();
        if(Environment.GetEnvironmentVariable("SHIFT_TEST_WINDOWS")!="1")return;
        string path=Path.Combine(Library.Home,"SessionFixture-"+Guid.NewGuid().ToString("N")+".exe");
        File.Copy(ReleaseInfo.Executable,path);
        using(var proc=Process.Start(new ProcessStartInfo(path){WorkingDirectory=Library.Home,UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden})){
            try{
                proc.WaitForInputIdle(4500);
                for(int n=0;n<50&&proc.MainWindowHandle==IntPtr.Zero;n++){System.Threading.Thread.Sleep(60);proc.Refresh();}
                var watch=new LaunchWatch{Game=new Game{Platform="Windows"},Direct=proc};
                Check(proc.MainWindowHandle!=IntPtr.Zero,"Fixture has live window");
                Check(watch.Alive(),"Test application alive");
                var app=new BackgroundApp{File=path,Id=proc.Id,Start=proc.StartTime};
                p.CloseApps.Add(path);
                FreeApps(watch,new[]{app});
                Check(returning.Count==1&&proc.WaitForExit(3500)&&!watch.Alive(),"Graceful close and exit detected");
                RestoreApps();
                Check(returning.Count==0&&StillRunning(path),"Automatic relaunch verified");
            }finally{
                p.CloseApps.Clear();
                foreach(var child in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(path)))
                    using(child){if(!child.HasExited&&child.MainModule.FileName==path){child.WaitForInputIdle(3500);child.CloseMainWindow();child.WaitForExit(5500);}}
            }
        }
    }
    public void Verify(){
        VerifySession();
        CheckUpdates();
        Check(!OptionalApp(@"D:\Steam\steam.exe",null,"")&&!OptionalApp(@"D:\Game.exe",@"D:\game.exe","")&&p.CloseApps.Count==0,"Protect game and store processes");
        Settings();Click("settings1");Click("session");Capture("session");Click("mode-app-2");Cancel();Check(p.CloseApps.Count==0,"Cancel program selection");
        var fixture=new Library();
        fixture.P.EpicLibrary=Library.ParseEpic(@"[{""app_name"":""TestGame"",""app_title"":""Тест"",""metadata"":{""namespace"":""test"",""id"":""abc""}},{""app_name"":""TestGame"",""app_title"":""Тест""},{""app_name"":""bad/url"",""app_title"":""bad""}]");
        var app=new StoreTitle{Key="Publisher.Name_abc!App",Title="Test Game"};
        var apps=new List<StoreTitle>{app,new StoreTitle{Key="Publisher.Tools_abc!App",Title="Tool",Manual=true}};
        fixture.P.XboxLibrary=StoreImport.XboxGames(apps,new StoreTitle[0]);
        fixture.MergeStores();fixture.MergeStores();
        Check(fixture.Games.Count==2,"Xbox and Epic deduplication");
        var epic=fixture.Games.First(g=>g.Platform=="Epic Games");
        Check(!epic.Installed&&epic.State==PlayState.Download&&epic.Target.EndsWith("test:abc:TestGame?action=install"),"Epic installation target");
        Check(!Library.ValidXbox("bad!abc /argument")&&Library.XboxStart(app.Key).Arguments.EndsWith(app.Key),"Xbox launch identity");
        Check(!Library.TrustedImage("https://cdn1.epicgames.com.example.org/test.jpg"),"Restrict Epic cover hosts");
        if(Environment.GetEnvironmentVariable("SHIFT_TEST_WINDOWS")=="1")
            Check(StoreImport.Xbox(System.Threading.CancellationToken.None).Count>0,"Live Windows apps inventory");
        MainMenu();Click("stores");Capture("connections");Check(FindControl("epic")!=null&&FindControl("xbox")!=null,"Store controls");Cancel();
        var current=ReleaseInfo.RunningVersion;
        var changes=ReleaseNotes.Read(current);
        Check(changes.Added.Count>0&&changes.Fixed.Count>0,"Release notes match the assembly");
        Check(!ReleaseNotes.IsUpgrade(false,null,current)&&ReleaseNotes.IsUpgrade(true,null,current),"First install and legacy upgrade");
        Check(!ReleaseNotes.IsUpgrade(true,current.ToString(),current)&&!ReleaseNotes.IsUpgrade(true,"99.0",current),"Notes once and never after downgrade");
        Check(lib.Games.Count==0&&p.Controller.Enabled,"Isolated profile");
        File.WriteAllText(Library.Config,"<Prefs><Motion>false</Motion></Prefs>");
        var legacy=new Library().P;
        Check(legacy.Controller.AutoBigScreen&&legacy.Controller.Enabled&&!legacy.Motion&&legacy.Controller.Repeat==125,"3.3 profile upgrade");
        var original=lib;lib=new Library();FirstRunNotes();
        Check(notesOpen&&p.LastVersion==current.ToString(),"Upgrade opens changelog");
        Capture("news");Width=874;Height=558;UpdateLayout();Capture("news-small");
        Check(((Border)shade.Child).ActualHeight<=root.ActualHeight,"Notes fit a compact window");
        Confirm();Check(!modal&&lib.Save(),"Dismiss notes and save");
        lib=new Library();checkedNotes=false;FirstRunNotes();Check(!modal,"Second launch stays in library");
        Width=1440;Height=844;UpdateLayout();lib=original;
        foreach(var f in new[]{regular,medium,semi,bold,heading,titleFace,logoFace}){
            GlyphTypeface t;
            Check(new Typeface(f,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out t)
                &&t.CharacterToGlyphMap.ContainsKey((int)'Я')&&t.FontUri.ToString().StartsWith("pack:"),f.Source);
        }
        Go(0);
        var monitor=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(this).Handle).Bounds;
        var dpi=VisualTreeHelper.GetDpi(this);
        Click("fullscreen");UpdateLayout();
        Check(full&&Math.Abs(ActualWidth*dpi.DpiScaleX-monitor.Width)<2&&Math.Abs(ActualHeight*dpi.DpiScaleY-monitor.Height)<2,"Fullscreen covers the monitor");
        Click("fullscreen");Check(!full&&WindowState==WindowState.Normal,"Restore normal window");
        Click("add-game");Capture("add");
        Cancel();Check(!modal&&lib.Games.Count==0,"Add dialog can be cancelled");
        Settings();Click("settings3");
        Check(p.AutoUpdate&&((TextBlock)((Button)FindControl("update-now")).Content).Text=="Проверить и обновить","Update panel and default");
        Capture("updates");Click("notes-show");Check(notesOpen,"Reopen notes manually");Cancel();
        Check(modal&&settingsTab==3&&!notesOpen&&FindControl("notes-show")!=null,"Back to updates");
        var toggle=ControlsOf(modalBody).OfType<Button>().First(btn=>btn.Content is Grid&&
            ((Grid)btn.Content).Children.OfType<TextBlock>().Any(label=>label.Text=="Автообновление"));
        toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!p.AutoUpdate&&lib.Save()&&!new Library().P.AutoUpdate,"Auto-update switch persists");
        p.AutoUpdate=true;Cancel();
        Settings();Click("settings2");
        bool enabled=options.Enabled;options.Enabled=false;ApplyControllerSample(new PadSample{Slot=1});options.Enabled=enabled;lastButtons=0;
        Capture("controller");Cancel();Capture("library");
        Width=874;Height=558;UpdateLayout();Go(0);Capture("compact");
        AddGames();Capture("add-small");Cancel();Settings();Click("settings2");Capture("controller-small");Cancel();
        Width=1440;Height=844;UpdateLayout();
        string a=Path.Combine(Library.Home,"a.exe"),b=Path.Combine(Library.Home,"b.exe");
        string moved=Path.Combine(Library.Home,"moved.exe");
        File.Copy(typeof(Shift).Assembly.Location,a);File.Copy(a,b);
        Import(new[]{a});
        ((TextBox)FindControl("game-name")).Text="Тест";
        ((TextBox)FindControl("arguments")).Text="-windowed";
        Click("edit:Сюжетные");
        Click("edit:Соревновательные");
        ((TextBox)FindControl("tag-input")).Text="С друзьями";
        Click("tag-add");Click("commit");
        var first=cur;
        Check(first!=null&&first.Name=="Тест"&&first.State==PlayState.Ready&&first.E.Types=="Сюжетные|Соревновательные|С друзьями","Import and custom tags");
        var command=Library.Start(first);
        Check(command.FileName==a&&command.WorkingDirectory==Library.Home&&command.Arguments=="-windowed","Executable launch parameters");
        first.E.Last=100;first.E.Star=true;
        Import(new[]{a,a});Click("commit");
        Check(lib.Games.Count==1,"Duplicate import");
        Import(new[]{a,b});Click("edit:Соревновательные");Click("commit");
        Check(lib.Games.Count==2&&Types(first).Length==3&&lib.Games[1].E.Types=="Соревновательные","Batch merge");
        File.Move(a,moved);
        Availability.Check(first);Check(first.State==PlayState.Check,"Moved file detected");
        Launch(first);Check(modal&&pending==null,"Repair action instead of launch");
        Cancel();
        lib.StoreLocal(first,moved,first.Name,null,"-windowed",Types(first));
        Check(first.State==PlayState.Ready&&first.E.Last==100&&first.E.Star&&first.E.Id==first.Id&&first.Target==moved,"Rebind retains history");
        Launch(first);Check(pending==first&&modal,"Launch confirmation");
        Cancel();Check(pending==null,"Cancel launch");
        Properties(first);UpdateLayout();Check(modal,"Game properties");Cancel();
        OpenPicker();Click("tag:Сюжетные");Click("tag:Соревновательные");Click("and");
        Check(suggestions.Matches.Count==1&&suggestions.Current==first,"Both highlighted tags");
        Click("or");Check(suggestions.Matches.Count==2,"Any highlighted tag");
        var previous=suggestions.Current;NextPick();Check(previous!=suggestions.Current,"No shuffle repeat");
        Click("mode1");Check(suggestions.Current==first,"Least recent first");
        Click("mode2");var lastPick=suggestions.Current;NextPick();Check(suggestions.Current!=lastPick,"Random without repeats");
        Click("mode0");Check(draft.Strategy==0&&suggestions.Current==first,"Personal ranking favors favorites");
        Click("view");Check(shown.Count==2&&collection!=null,"Presentation of picks");Cancel();
        Similar(first);Check(suggestions.Current!=first,"Similar game excludes source");Cancel();
        Settings();Click("settings2");
        Click("slot2");Click("stick1");Click("confirm1");Click("search1");
        ((Slider)FindControl("deadzone")).Value=30;
        ((Slider)FindControl("repeat")).Value=195;
        Check(options.Device==2&&options.Stick==1&&options.DeadZone==30&&options.Repeat==195,"Device, stick, threshold, repeat");
        Check(options.Remap(4096)==8192&&options.Remap(8192)==4096&&options.Remap(32768)==16384,"Controller bindings");
        Check(lib.Save(),"Save isolated profile");
        var restored=new Library().P;
        Check(restored.Controller.Device==2&&restored.Controller.DeadZone==30&&restored.Controller.SwapSearch&&
           restored.Items.Any(x=>x.File==moved&&x.Arguments=="-windowed"&&x.Star),"Persistent settings and local games");
        Click("pad-test");Inject(8192);Check(padTest&&pending==null,"Input test never launches");
        Inject(32);Check(!padTest&&settingsTab==2,"Back exits input test");
        Click("on1");Cancel();
        Inject(8192);Check(pending==null,"Disabled controller ignores input");
        Settings();Click("settings2");Click("on0");Cancel();Go(0);
        Inject(8192);Check(pending==cur,"Swap confirm");Inject(4096);Check(!modal,"Swap cancel");
        int before=index;
        HandleInput(new GamepadState{rx=5000},DateTime.UtcNow);Check(index==before,"Dead zone");
        HandleInput(new GamepadState{rx=21000},DateTime.UtcNow);Check(index==1,"Right stick input");
        Inject(0);
        Settings();Click("settings2");Click("pad-reset");
        Check(options.Device==0&&!options.SwapConfirm&&options.Stick==0&&options.Repeat==125,"Independent controller reset");
        Cancel();usingPad=false;Go(0);
        VerifyScreenInput();VerifyAutoScreen();
        p.GridMode=true;ToggleMode();Check(cinema&&full&&!GridView,"Console mode overrides grid");
        ToggleMode();Check(!cinema&&!full&&GridView,"Exit console mode restores grid");
        p.GridMode=false;Go(0);var startGame=cur;
        AfterLaunch();Check(sleeping&&tiles.Count==0&&pixelBytes==0&&!minute.IsEnabled&&!updateTimer.IsEnabled,"Suspend launcher while gaming");
        WindowState=WindowState.Normal;UpdateLayout();Check(!sleeping&&cur==startGame&&tiles.Count>0&&minute.IsEnabled,"Restore library on return");
        Check(MatchesTag(first,"сюжетные"),"Case insensitive tags");
        Check(pixelBytes<=CacheLimit&&imageIndex.Count==images.Count,"Bounded image cache");
        var empty=lib.Games[1];empty.E.Hidden=true;var q=new PlayFilter();
        Check(!q.Includes(empty),"Hidden game excluded");
        Check(lib.Save()&&lib.Save(),"Save a previous copy");
        File.WriteAllText(Library.Config,"<Prefs");
        var recovered=new Library();
        Check(recovered.P.Items.Any(x=>x.File==moved&&x.Star)&&recovered.Save()&&new Library().P.Items.Count==2,"Automatic profile recovery");
        File.WriteAllText(Library.Config,"<Prefs><Sort>73</Sort><Blur>-12</Blur><Custom>bad</Custom></Prefs>");
        var safe=new Library().P;
        Check(safe.Sort==5&&safe.Blur==0&&safe.Custom==null&&Library.Since(long.MaxValue).Length>0,"Bad settings and timestamps");
    }
}
