using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ScreenPoint=System.Drawing.Point;

partial class Shift {
    bool padCursorHidden;
    ScreenPoint padCursorAt;
    Cursor previousCursor;

    void InitBigScreenInput(){
        SourceInitialized+=delegate{
            var source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if(source!=null)source.AddHook(ScreenKey);
        };
        PreviewMouseMove+=(s,e)=>{
            if(!padCursorHidden)return;
            // WPF can synthesize mouse moves as the carousel travels under the pointer.
            if(!MovedPointer(System.Windows.Forms.Cursor.Position))e.Handled=true;
        };
        PreviewMouseDown+=delegate{RestorePointer();};
        PreviewMouseWheel+=delegate{UsePointer();};
        Deactivated+=delegate{RestorePointer();};
        StateChanged+=delegate{if(WindowState==WindowState.Minimized)RestorePointer();};
        Closed+=delegate{RestorePointer();};
    }

    // Windows reserves unmodified F10 for the menu bar. Handle it on this window only.
    IntPtr ScreenKey(IntPtr hwnd,int message,IntPtr key,IntPtr flags,ref bool handled){
        const int down=0x100,up=0x101,sysDown=0x104,sysUp=0x105;
        if(key.ToInt64()!=0x79||(message!=down&&message!=up&&message!=sysDown&&message!=sysUp)
            ||(flags.ToInt64()&(1L<<29))!=0||Keyboard.Modifiers!=ModifierKeys.None)return IntPtr.Zero;
        handled=true;
        if((message==down||message==sysDown)&&(flags.ToInt64()&(1L<<30))==0)
            ScreenShortcut();
        return IntPtr.Zero;
    }
    void ScreenShortcut(){
        if(changingMode||sleeping)return;
        RestorePointer();
        if(notesOpen)CloseSheet();
        SwitchBigScreen();
    }
    void HidePadPointer(){
        if(!full||padCursorHidden||(!IsActive&&!testing)||WindowState==WindowState.Minimized)return;
        padCursorAt=System.Windows.Forms.Cursor.Position;
        previousCursor=Mouse.OverrideCursor;
        padCursorHidden=true;
        Mouse.OverrideCursor=Cursors.None;
    }
    void RestorePointer(){
        if(!padCursorHidden)return;
        padCursorHidden=false;
        if(Mouse.OverrideCursor==Cursors.None)Mouse.OverrideCursor=previousCursor;
        previousCursor=null;
    }
    bool MovedPointer(ScreenPoint current){
        if(padCursorHidden&&current==padCursorAt)return false;
        UsePointer();return true;
    }
    void UsePointer(){
        RestorePointer();
        if(!usingPad)return;
        usingPad=false;Footer();Heading();
    }
}
