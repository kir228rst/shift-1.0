using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Runtime.InteropServices;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

public class ControllerOptions {
    public bool Enabled=true,AutoBigScreen=true,SwapConfirm,SwapSearch;
    public int Device,Stick,DeadZone=42,Repeat=125;
    public void Normalize(){
        Device=Math.Max(0,Math.Min(4,Device));
        Stick=Math.Max(0,Math.Min(2,Stick));
        DeadZone=Math.Max(10,Math.Min(80,DeadZone));
        Repeat=Math.Max(70,Math.Min(350,Repeat));
    }
    public int Remap(int button){
        if(SwapConfirm&&(button==4096||button==8192))return button==4096?8192:4096;
        if(SwapSearch&&(button==16384||button==32768))return button==16384?32768:16384;
        return button;
    }
    public int Axis(int x,int y){
        if(Stick==2||Math.Max(Math.Abs(x),Math.Abs(y))<=32767*DeadZone/100)return 0;
        if(Math.Abs(x)>Math.Abs(y))return x<0?4:8;
        return y<0?2:1;
    }
}
partial class Shift {
    [StructLayout(LayoutKind.Sequential)]
    struct GamepadState {
        public uint packet;
        public ushort buttons;
        public byte lt,rt;
        public short lx,ly,rx,ry;
    }
    [DllImport("xinput1_4.dll")]
    static extern uint XInputGetState(uint slot,out GamepadState state);
    static readonly int[] PadMasks={8192,4096,32768,16384,16,32,64,128,256,512,1,2,4,8};
    static readonly string[] PadNames={"B","A","Y","X","Start","Back","LS","RS","LB","RB","↑","↓","←","→"};
    ControllerOptions options{get{return p.Controller;}}
    string ConfirmKey{get{return options.SwapConfirm?"B":"A";}}
    string FilterKey{get{return options.SwapSearch?"Y":"X";}}
    string SearchKey{get{return options.SwapSearch?"X":"Y";}}
    int lastButtons,activeDevice;
    DateTime repeatAt;
    bool padTest;
    string connectedText="Поиск контроллера…";
    TextBlock connection,pressed,axes,triggers;
    Border signal;
    void ClearControllerView(){
        padTest=false;
        connection=pressed=axes=triggers=null;
        signal=null;
    }
    void ShowSignal(string text,bool connected){
        connectedText=text;
        if(connection!=null&&connection.Text!=text)connection.Text=text;
        if(signal!=null)signal.Background=connected?readable:B(dim);
    }
    void MonitorInput(GamepadState raw,bool present){
        if(pressed==null)return;
        var keys=new List<string>();
        for(int i=0;i<PadMasks.Length;i++)if((raw.buttons&PadMasks[i])!=0)keys.Add(PadNames[i]);
        pressed.Text=!present?"Нет сигнала":keys.Count==0?"Нажмите любую кнопку":string.Join("    ",keys);
        axes.Text=string.Format("LS    {0,4}%   {1,4}%          RS    {2,4}%   {3,4}%",raw.lx*100/32767,raw.ly*100/32767,raw.rx*100/32767,raw.ry*100/32767);
        triggers.Text=string.Format("LT    {0}%                RT    {1}%",raw.lt*100/255,raw.rt*100/255);
    }
    // Only undo a screen transition that we initiated for this connection.
    // The presence latch survives a manual F10 exit until the next real connection.
    bool padPresent,autoScreenActive,wasFullscreenBeforePad;
    int missingPolls;
    void UpdatePadScreen(bool connected){
        if(changingMode||sleeping||WindowState==WindowState.Minimized)return;
        if(!options.Enabled||!options.AutoBigScreen){
            missingPolls=0;padPresent=false;
            EndPadScreen();
            return;
        }
        if(connected){
            missingPolls=0;
            if(padPresent)return;
            padPresent=true;
            if(cinema)return;
            wasFullscreenBeforePad=full;
            SwitchBigScreen();
            autoScreenActive=cinema;
            return;
        }
        if(!padPresent||++missingPolls<2)return;
        padPresent=false;missingPolls=0;
        EndPadScreen();
        UsePointer();
    }
    void EndPadScreen(){
        if(!autoScreenActive)return;
        autoScreenActive=false;
        if(!cinema)return;
        if(wasFullscreenBeforePad){
            cinema=false;usingPad=returnPad;actionFocus=-1;
            RestorePointer();LayoutAll();
        }else Fullscreen();
    }
    sealed class PadSample {
        internal int Slot;
        internal GamepadState State;
        internal bool Unavailable;
    }
    static PadSample SampleControllers(int device,int previous){
        var result=new PadSample();
        try{
            for(int i=1;i<=4;i++){
                if(device!=0&&device!=i)continue;
                GamepadState raw;
                if(XInputGetState((uint)(i-1),out raw)!=0)continue;
                if(result.Slot==0||i==previous){result.Slot=i;result.State=raw;}
                if(raw.buttons!=0||Math.Abs((int)raw.lx)>20000||Math.Abs((int)raw.ly)>20000||
                   Math.Abs((int)raw.rx)>20000||Math.Abs((int)raw.ry)>20000||raw.lt>32||raw.rt>32){
                    result.Slot=i;result.State=raw;break;
                }
            }
        }catch(DllNotFoundException){result.Unavailable=true;}
        catch(EntryPointNotFoundException){result.Unavailable=true;}
        return result;
    }
    void ApplyControllerSample(PadSample result){
        int slot=result.Slot;
        var sample=result.State;
        bool apiMissing=result.Unavailable;
        if(slot==0)RestorePointer();
        activeDevice=slot;
        string status=apiMissing?"XInput недоступен":slot>0?"Подключён контроллер "+slot:
            options.Device==0?"Геймпад не подключён":"Контроллер "+options.Device+" не подключён";
        if(status!=connectedText||signal!=null&&signal.Background==null)ShowSignal(status,slot>0);
        if(padTest)MonitorInput(sample,slot!=0);
        pad.Interval=TimeSpan.FromMilliseconds(slot==0?650:padTest?35:20);
        UpdatePadScreen(slot!=0);
        HandleInput(sample,DateTime.UtcNow);
    }
    bool polling;
    async void Poll(object sender,EventArgs args){
        if(polling||sleeping||exiting)return;
        if(!IsActive||WindowState==WindowState.Minimized){lastButtons=0;return;}
        if(!options.Enabled&&connection==null&&!padTest){pad.Interval=TimeSpan.FromMilliseconds(500);return;}
        int device=options.Device,previous=activeDevice;
        polling=true;
        try{
            var result=await System.Threading.Tasks.Task.Run(()=>SampleControllers(device,previous));
            if(!exiting&&!sleeping&&IsActive&&WindowState!=WindowState.Minimized&&device==options.Device)
                ApplyControllerSample(result);
        }finally{polling=false;}
    }
    void HandleInput(GamepadState raw,DateTime now){
        int bits=raw.buttons;
        if((bits&15)==0)bits|=options.Stick==1?options.Axis(raw.rx,raw.ry):options.Axis(raw.lx,raw.ly);
        int edge=bits&~lastButtons;lastButtons=bits;
        if(padTest){
            if((edge&32)!=0){settingsTab=2;Preferences();}
            return;
        }
        if(!options.Enabled)return;
        if((edge&15)!=0)repeatAt=now.AddMilliseconds(360);
        else if((bits&15)!=0&&now>=repeatAt){edge|=bits&15;repeatAt=now.AddMilliseconds(options.Repeat);}
        if(edge==0)return;
        HidePadPointer();
        if(!usingPad){usingPad=true;Footer();Heading();}
        foreach(int mask in PadMasks)if((edge&mask)!=0){Command(options.Remap(mask));break;}
    }
    void ControllerStatus(StackPanel parent){
        var line=Put(parent,new Grid(),0,0,6,16);
        var left=Put(line,Row(),1,0,0,0,H.Left,V.Center);
        signal=Put(left,Box(dim,5),0,1,10,0,H.Left,V.Center);signal.Width=signal.Height=9;
        connection=Put(left,T(connectedText,15,white,650));
        ShowSignal(connectedText,activeDevice>0);
        if(!padTest)Put(line,Keyed(Btn(Pair(Glyph(0xf11b,19,shadeAccent),"Проверка",14),TestController,145,38,"#1AFFFFFF"),"pad-test"),0,0,0,0,H.Right,V.Center);
        if(!testing)pad.Interval=TimeSpan.FromMilliseconds(20);
    }
    void TestController(){
        var st=EditorSheet("Проверка геймпада");padTest=true;
        ControllerStatus(st);
        var data=new StackPanel();
        var box=Put(st,Box(back,13,data),0,0,0,16);box.Padding=new Thickness(18);
        pressed=Put(data,T("",18,shadeAccent,700),0,0,0,22,H.Center);
        axes=Put(data,T("",15,white,600),0,0,0,10,H.Center);
        triggers=Put(data,T("",15,muted,600),0,0,0,0,H.Center);
        MonitorInput(new GamepadState(),activeDevice>0);
        var desc=Put(st,T("Здесь кнопки, стики и триггеры только показывают ввод. Back или Esc возвращает к настройкам.",14,muted),0,0,0,17);
        desc.TextWrapping=TextWrapping.Wrap;
        Put(st,Btn(T("К настройкам",15,Contrast,700),()=>{settingsTab=2;Preferences();},double.NaN,42,accent));
    }
    void PadChange(string id,Action update){
        update();options.Normalize();
        if(!options.AutoBigScreen||!options.Enabled)UpdatePadScreen(false);
        if(!options.Enabled){usingPad=false;RestorePointer();}
        Save();Footer();Heading();Preferences();
        modalBody.UpdateLayout();
        var btn=ControlsOf(modalBody).FirstOrDefault(c=>c.Uid==id);
        if(btn!=null){btn.BringIntoView();if(usingPad||InputManager.Current.MostRecentInputDevice is KeyboardDevice)btn.Focus();}
    }
    void Choices(StackPanel parent,string title,string group,string[] names,int current,Action<int> change){
        var row=Put(parent,new Grid(),0,5,6,7);
        Put(row,T(title,14.5,muted,550),2,0,0,0,H.Left,V.Center);
        var values=Put(row,Row(),0,0,0,0,H.Right,V.Center);
        for(int i=0;i<names.Length;i++){
            int n=i;string id=group+i;bool selected=current==i;
            var text=T(names[i],14,selected?shadeAccent:white,600);
            double size=names.Length==5?(i==0?95:52):names.Length==3?(i==2?140:84):154;
            var b=Keyed(Btn(text,()=>PadChange(id,()=>change(n)),size,37,selected?Tint:hover,9),id);
            Put(values,b,6);
        }
    }
    void PadSlider(StackPanel st,string label,string unit,string id,int value,int low,int high,int step,Action<int> set){
        var line=Put(st,new Grid(),2,11,8,2);
        Put(line,T(label,14.5,muted,550),0,0,0,0,H.Left,V.Center);
        var amount=Put(line,T(value+unit,14.5,white,650),0,0,0,0,H.Right,V.Center);
        var slider=Put(st,new Slider{Uid=id,Minimum=low,Maximum=high,Value=value,Height=28,TickFrequency=step,
             SmallChange=step,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Foreground=B(accent),Cursor=Cursors.Hand},0,1,8,1);
        StyleSlider(slider);
        slider.ValueChanged+=delegate{int val=(int)Math.Round(slider.Value);set(val);amount.Text=val+unit;if(!slider.IsMouseCaptureWithin)Save();};
        slider.LostMouseCapture+=delegate{Save();};
    }
    void ControllerSettings(StackPanel st){
        ControllerStatus(st);
        Choices(st,"Управление","on",new[]{"Включено","Выключено"},options.Enabled?0:1,n=>options.Enabled=n==0);
        Choices(st,"Big Screen при подключении","auto-screen",new[]{"Включено","Выключено"},options.AutoBigScreen?0:1,n=>options.AutoBigScreen=n==0);
        Choices(st,"Контроллер","slot",new[]{"Авто","1","2","3","4"},options.Device,n=>options.Device=n);
        Choices(st,"Навигация","stick",new[]{"Левый","Правый","Только крест"},options.Stick,n=>options.Stick=n);
        if(options.Stick!=2)PadSlider(st,"Мёртвая зона стика"," %","deadzone",options.DeadZone,10,80,1,n=>options.DeadZone=n);
        PadSlider(st,"Интервал повтора"," мс","repeat",options.Repeat,70,350,5,n=>options.Repeat=n);
        Choices(st,"Выбор и назад","confirm",new[]{"A  /  B","B  /  A"},options.SwapConfirm?1:0,n=>options.SwapConfirm=n==1);
        Choices(st,"Поиск и фильтры","search",new[]{"Y  /  X","X  /  Y"},options.SwapSearch?1:0,n=>options.SwapSearch=n==1);
        var info=Put(st,T("LB и RB переключают вкладки. LS открывает подбор, RS — действия игры. Start открывает меню.",14,dim),2,10,6,15);
        info.TextWrapping=TextWrapping.Wrap;
        Put(st,Keyed(Btn(T("Сбросить настройки геймпада",14,white,600),()=>PadChange("pad-reset",()=>p.Controller=new ControllerOptions()),double.NaN,40,hover),"pad-reset"),0,0,6);
    }
}
