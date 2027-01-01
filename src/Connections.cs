using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

partial class Shift {
    CancellationTokenSource importing;
    StackPanel storePage;
    string storeStatus="";
    List<StoreTitle> xboxApps;
    bool cinema,returnPad,sleeping;
    void InitStores(){
        Closing+=delegate{if(importing!=null)importing.Cancel();};
        StateChanged+=delegate{if(sleeping&&WindowState!=WindowState.Minimized)Wake();};
        ContentRendered+=delegate{if(!testing&&p.XboxSync)SyncXbox(false);};
    }
    void ImportOption(StackPanel st){
        Keyed(Option(st,"Импорт игр и PlayStation",Connections,false,"\uE774"),"stores");
    }
    void StoreText(StackPanel st,string label){
        var t=Put(st,T(label,14,muted),11,3,14,10);
        t.TextWrapping=TextWrapping.Wrap;t.LineHeight=20;
    }
    void Connections(){
        settingsOpen=true;ApplyPalette();
        var st=storePage=EditorSheet("Импорт игр и PlayStation");
        if(storeStatus!="")StoreText(st,storeStatus);
        if(importing!=null){Option(st,"Отменить импорт",()=>importing.Cancel(),true);return;}
        Put(st,T("Xbox  ·  "+Total(p.XboxLibrary.Count),17,white,700),11,0,0,4);
        StoreText(st,"Игры Xbox для ПК из меню «Пуск». После импорта SHIFT проверяет список при запуске и по F5.");
        Keyed(Option(st,"Найти игры Xbox",()=>SyncXbox(true),true,"\uE72C"),"xbox");
        if(xboxApps!=null)Option(st,"Выбрать игры Microsoft Store вручную",ChooseXbox);
        if(p.XboxSync)Option(st,"Отключить импорт Xbox",()=>{p.XboxSync=false;p.XboxLibrary.Clear();ApplyStores("Импорт Xbox отключён");});
        Put(st,T("Epic Games  ·  "+Total(p.EpicLibrary.Count),17,white,700),11,15,0,4);
        StoreText(st,"Вся библиотека аккаунта для Windows, включая неустановленные игры. Для входа SHIFT скачает Legendary 0.21.1 с GitHub (17 МБ). Завершите вход в браузере и окне Legendary.");
        Keyed(Option(st,"Войти в Epic Games и импортировать",()=>SyncEpic(true,null),true,"\uE774"),"epic");
        if(File.Exists(StoreImport.ToolPath))Option(st,"Обновить список из Legendary",()=>SyncEpic(false,null));
        Option(st,"Открыть экспорт Legendary (.json)",()=>{
            var d=new OpenFileDialog{Filter="Legendary list --json|*.json"};
            if(d.ShowDialog(this)==true)SyncEpic(false,d.FileName);
        });
        if(p.EpicLibrary.Count>0)Option(st,"Убрать каталог Epic из SHIFT",()=>{p.EpicLibrary.Clear();ApplyStores("Установленные игры сохранены. Сеанс Legendary остаётся активным.");});
        Put(st,T("PlayStation",17,white,700),11,15,0,4);
        StoreText(st,"Подключите PS4 или PS5 через PS Remote Play. Вход в PSN и выбор консоли выполняются в приложении Sony.");
        Option(st,RemotePath()==null?"Скачать PS Remote Play с сайта Sony":"Подключить консоль",PlayStation,true);
        Option(st,"Указать RemotePlay.exe",()=>{
            var d=new OpenFileDialog{Filter="PS Remote Play|RemotePlay.exe"};
            if(d.ShowDialog(this)==true&&Path.GetFileName(d.FileName).Equals("RemotePlay.exe",StringComparison.OrdinalIgnoreCase)){
                p.RemotePlay=d.FileName;Save();Connections();
            }
        });
    }
    string RemotePath(){
        return new[]{p.RemotePlay,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Sony\PS Remote Play\RemotePlay.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Sony\PS Remote Play\RemotePlay.exe")}
            .FirstOrDefault(f=>File.Exists(f)&&string.Equals(Path.GetFileName(f),"RemotePlay.exe",StringComparison.OrdinalIgnoreCase));
    }
    void PlayStation(){
        try{
            var path=RemotePath();
            if(path==null){Process.Start("https://remoteplay.dl.playstation.net/remoteplay/lang/ru/ps5_win.html");return;}
            var remote=Process.Start(new ProcessStartInfo(path){WorkingDirectory=Path.GetDirectoryName(path),UseShellExecute=true});
            CloseSheet();WatchGame(new Game{Platform="PlayStation",Target=path},remote,path);AfterLaunch();
        }catch{Note("Не удалось открыть PS Remote Play");}
    }
    void EpicClientHelp(){
        var st=Sheet("Нужен Epic Games Launcher");
        StoreText(st,"Установите клиент Epic Games, войдите в свой аккаунт и снова выберите игру.");
        Option(st,"Скачать с сайта Epic Games",()=>{try{Process.Start("https://store.epicgames.com/ru/download");}catch{Note("Не удалось открыть браузер");}},true);
    }
    void ChooseXbox(){
        var st=EditorSheet("Игры Microsoft Store");
        var selected=new List<StoreTitle>(p.XboxLibrary);
        EditorButtons(st,"Применить",()=>{p.XboxLibrary=selected;p.XboxSync=true;ApplyStores("Xbox  ·  "+Total(selected.Count));});
        StoreText(st,"Отметьте игры, которые Windows не распознала автоматически.");
        foreach(var app in xboxApps.Where(a=>a.Manual)){
            var line=T("",14,white,600);line.Margin=M(12);
            Action redraw=()=>line.Text=(selected.Any(g=>g.Key==app.Key)?"✓    ":"+    ")+app.Title;
            redraw();
            var b=Put(st,Btn(line,()=>{if(selected.RemoveAll(g=>g.Key==app.Key)==0)selected.Add(app);redraw();},double.NaN,39,hover),0,1,8,2);
            b.HorizontalContentAlignment=HorizontalAlignment.Left;
        }
    }
    void ApplyStores(string message){
        storeStatus=message;
        bool open=modal&&modalBody==storePage;
        if(!testing&&!lib.Save())storeStatus="Не удалось сохранить импорт";
        if(!testing){var id=cur==null?p.Selection:cur.Id;lib.Scan();ClearImages();p.Selection=id;cur=null;Render();}
        if(open)Connections();else Note(storeStatus);
    }
    void SyncXbox(bool interactive){SyncStore(true,interactive,false,null);}
    void SyncEpic(bool signIn,string input){SyncStore(false,true,signIn,input);}
    async void SyncStore(bool xbox,bool interactive,bool login,string input){
        if(importing!=null||testing)return;
        var job=importing=new CancellationTokenSource();
        var token=job.Token;
        storeStatus=xbox?"Ищу игры Xbox…":"Загружаю каталог Epic Games…";
        if(interactive)Connections();
        bool changed=false;
        try{
            var games=await Task.Run(()=>{
                if(xbox)return StoreImport.Xbox(token);
                if(input==null)return StoreImport.Epic(login,token);
                if(new FileInfo(input).Length>96L*1024*1024)throw new InvalidDataException();
                return Library.ParseEpic(File.ReadAllText(input));
            },token);
            token.ThrowIfCancellationRequested();
            if(xbox){
                xboxApps=games;
                var selected=StoreImport.XboxGames(games,p.XboxLibrary);
                changed=interactive||!selected.Select(x=>x.Key+x.Title+x.Image).SequenceEqual(p.XboxLibrary.Select(x=>x.Key+x.Title+x.Image));
                p.XboxLibrary=selected;p.XboxSync=true;
                storeStatus=selected.Count==0?"Игры Xbox не найдены. Проверьте список Microsoft Store.":"Xbox  ·  "+Total(selected.Count);
            }else{
                p.EpicLibrary=games;changed=true;storeStatus="Epic Games  ·  "+Total(games.Count);
            }
        }catch(Exception e){
            storeStatus=token.IsCancellationRequested?"Импорт отменён":xbox?"Windows не вернула список приложений. Предыдущий каталог сохранён.":
                input!=null?"Проверьте экспорт legendary list --json":e is InvalidDataException?"Проверьте версию Legendary и наличие игр в аккаунте.":"Не удалось получить каталог Epic. Проверьте интернет и повторите вход.";
        }finally{importing=null;job.Dispose();}
        if(exiting||sleeping)return;
        if(changed)ApplyStores(storeStatus);
        else if(modal&&modalBody==storePage)Connections();
        else if(interactive)Note(storeStatus);
    }
    void ToggleMode(){
        if(modal)CloseSheet();
        SwitchBigScreen();
    }
    void SwitchBigScreen(){
        if(cinema){Fullscreen();return;}
        if(!full)Fullscreen();
        if(!full)return;
        returnPad=usingPad;cinema=true;if(returnPad)HidePadPointer();usingPad=p.Controller.Enabled;actionFocus=-1;LayoutAll();
        if(!modal)Note(p.AutoApps?"Игровой режим   ·   Автовыбор программ включён   ·   F1":"Игровой режим   ·   Start или F1 открывает меню");
    }
    bool GridView{get{return !cinema&&p.GridMode;}}
    int CardSize{get{return cinema?2:p.Scale;}}
    void AfterLaunch(){
        if(!p.Minimize)return;
        WindowState=WindowState.Minimized;
        if(!p.Economy||WindowState!=WindowState.Minimized)return;
        sleeping=true;SettleCards();pad.Stop();minute.Stop();sceneDelay.Stop();warmDelay.Stop();updateTimer.Stop();
        if(importing!=null)importing.Cancel();
        if(updateRequest!=null)updateRequest.Cancel();
        if(resizeTimer!=null)resizeTimer.Stop();
        timer.Stop();toast.Visibility=Visibility.Collapsed;
        ClearImages();sky.Children.Clear();feature.Children.Clear();lane.Children.Clear();tiles.Clear();
        bgBlur=null;
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{
            if(sleeping)GC.Collect(2,GCCollectionMode.Optimized,false);
        }));
    }
    void Wake(){
        sleeping=false;lastButtons=0;
        if(!testing){pad.Start();if(installedUpdate==null)updateTimer.Start();}
        minute.Start();Render();
    }
}
