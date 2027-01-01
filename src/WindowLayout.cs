using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

partial class Shift {
    [DllImport("user32.dll",SetLastError=true)]
    static extern bool SetWindowPos(IntPtr window,IntPtr order,int x,int y,int w,int h,uint flags);
    WindowChrome savedChrome;
    Rect normalBounds;
    bool sizing,changingMode;
    DispatcherTimer resizeTimer;

    // WPF maximization uses the working area. Borderless mode needs the physical monitor bounds.
    void Fullscreen(){
        if(changingMode)return;
        changingMode=true;
        try{
            var hwnd=new WindowInteropHelper(this).Handle;
            if(hwnd==IntPtr.Zero)return;
            if(!full){
                var monitor=System.Windows.Forms.Screen.FromHandle(hwnd).Bounds;
                oldWindow=WindowState;
                normalBounds=WindowState==WindowState.Normal?new Rect(Left,Top,ActualWidth,ActualHeight):RestoreBounds;
                savedChrome=WindowChrome.GetWindowChrome(this);
                full=true;
                WindowState=WindowState.Normal;
                WindowChrome.SetWindowChrome(this,null);
                WindowStyle=WindowStyle.None;
                ResizeMode=ResizeMode.NoResize;
                MinWidth=0;MinHeight=0;root.Margin=new Thickness(0);
                if(!SetWindowPos(hwnd,IntPtr.Zero,monitor.Left,monitor.Top,monitor.Width,monitor.Height,0x0034)){
                    RestoreWindow();Note("Не удалось перейти в полноэкранный режим");
                }
            }else RestoreWindow();
            UpdateLayout();LayoutAll();
            if(resizeTimer!=null)resizeTimer.Stop();
        }finally{changingMode=false;}
    }
    void RestoreWindow(){
        autoScreenActive=false;
        if(cinema){cinema=false;usingPad=returnPad;actionFocus=-1;}
        RestorePointer();full=false;
        WindowState=WindowState.Normal;ResizeMode=ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(this,savedChrome);
        MinWidth=874;MinHeight=558;
        if(!normalBounds.IsEmpty){
            Left=normalBounds.Left;Top=normalBounds.Top;
            Width=normalBounds.Width;Height=normalBounds.Height;
        }
        WindowState=oldWindow;
    }
    void QueueLayout(){
        if(changingMode||sleeping)return;
        if(testing||width<1){LayoutAll();return;}
        if(resizeTimer==null){
            resizeTimer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(42)};
            resizeTimer.Tick+=delegate{
                resizeTimer.Stop();sizing=true;
                try{LayoutAll();}finally{sizing=false;}
            };
        }
        if(!resizeTimer.IsEnabled)resizeTimer.Start();
    }

    const long CacheLimit=96L*1024*1024;
    long pixelBytes;
    readonly LinkedList<string> recentImages=new LinkedList<string>();
    readonly Dictionary<string,LinkedListNode<string>> imageIndex=new Dictionary<string,LinkedListNode<string>>();
    int CardPixels(){
        double pixels=cw*VisualTreeHelper.GetDpi(this).DpiScaleX;
        return pixels<=360?512:pixels<=560?768:1024;
    }
    void ClearImages(){
        coverCancel.Cancel();coverCancel.Dispose();coverCancel=new System.Threading.CancellationTokenSource();
        generation++;artworkQueue.Clear();sceneTicket++;scene=null;
        images.Clear();recentImages.Clear();imageIndex.Clear();pixelBytes=0;
    }
    void Touch(string key){
        var node=imageIndex[key];
        recentImages.Remove(node);recentImages.AddFirst(node);
    }
    static long Cost(BitmapSource img){return 4L*img.PixelWidth*img.PixelHeight;}
    void CacheImage(string key,BitmapSource img){
        long cost=Cost(img);
        if(cost>CacheLimit)return;
        while(recentImages.Count>0&&(pixelBytes+cost>CacheLimit||recentImages.Count>=100)){
            string last=recentImages.Last.Value;
            pixelBytes-=Cost(images[last]);
            recentImages.RemoveLast();imageIndex.Remove(last);images.Remove(last);
        }
        images[key]=img;imageIndex[key]=recentImages.AddFirst(key);pixelBytes+=cost;
    }
}
