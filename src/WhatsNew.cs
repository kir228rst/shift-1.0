using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

// The same versioned entry is used by the desktop client and GitHub Releases.
// No online content, links or markup are executed by this dialog.
internal sealed class ReleaseNotes {
    internal readonly List<string> Added=new List<string>();
    internal readonly List<string> Fixed=new List<string>();
    internal static ReleaseNotes Read(Version version){
        var notes=new ReleaseNotes();
        using(var reader=new StreamReader(typeof(Shift).Assembly.GetManifestResourceStream("changes.md"))){
            var header="## "+version.ToString(3);
            List<string> group=null;
            bool found=false;
            string line;
            while((line=reader.ReadLine())!=null){
                line=line.Trim();
                if(line.StartsWith("## ")){
                    if(found)break;
                    found=line==header;
                }
                if(!found)continue;
                if(line=="### Новое")group=notes.Added;
                else if(line=="### Исправлено")group=notes.Fixed;
                else if(group!=null&&line.StartsWith("- "))group.Add(line.Substring(2));
            }
        }
        return notes;
    }
    internal static bool IsUpgrade(bool hadProfile,string previous,Version running){
        if(!hadProfile)return false;
        Version before;
        // Versions up to 1.1 wrote a profile but did not record their version.
        if(!Version.TryParse(previous,out before))return true;
        return new Version(before.Major,before.Minor,Math.Max(0,before.Build),Math.Max(0,before.Revision))<running;
    }
}

partial class Shift {
    bool notesOpen,returnToUpdates,notesPending,checkedNotes;
    ScrollViewer notesView;
    void FirstRunNotes(){
        if(checkedNotes)return;
        checkedNotes=true;
        var current=ReleaseInfo.RunningVersion;
        notesPending=ReleaseNotes.IsUpgrade(lib.HadProfile,p.LastVersion,current);
        if(notesPending){
            if(!modal)ShowNotes(false);
        }else if(!lib.HadProfile){
            p.LastVersion=current.ToString();
            Save();
        }
    }
    Grid NotesBanner(){
        var banner=new Grid{Height=132,Background=Gradient(true,"#101217","0","#181B22",".51","#0F1016","1"),ClipToBounds=true};
        var light=new RadialGradientBrush{Center=new Point(.70,.40),GradientOrigin=new Point(.70,.40),RadiusX=.56,RadiusY=1.65};
        light.GradientStops.Add(new GradientStop(C(accent),0));
        light.GradientStops.Add(new GradientStop(C("#00000000"),1));
        Put(banner,new Border{Background=light,Opacity=.38});
        var marks=Put(banner,new Canvas{Width=324,Height=132,IsHitTestVisible=false},0,0,20,0,H.Right,V.Top);
        // Parallel cuts and folded edges, drawn at the actual DPI of the window.
        for(int i=0;i<14;i++){
            var ray=Vector("M0 166 L111 0 L112 0 L1 166 Z",112,166,white);
            ray.Opacity=i<6?.09:.16;
            Canvas.SetLeft(ray,i*20-14);Canvas.SetTop(ray,-17);
            marks.Children.Add(ray);
        }
        for(int i=0;i<3;i++){
            double x=39+i*63;
            var blade=Vector("M0 190 L121 0 H172 L51 190 Z",172,190,accent);
            blade.Fill=Gradient(false,shadeAccent,"0",accent,".49",Tint,"1");
            blade.Opacity=i==0?.48:i==1?.76:1;
            Canvas.SetLeft(blade,x);Canvas.SetTop(blade,-29);
            marks.Children.Add(blade);
            var ridge=Vector("M0 190 L121 0 H123 L2 190 Z",123,190,white);
            ridge.Opacity=.32;
            Canvas.SetLeft(ridge,x);Canvas.SetTop(ridge,-29);
            marks.Children.Add(ridge);
        }
        var copy=Put(banner,new StackPanel(),32,0,100,0,H.Left,V.Center);
        var brand=Put(copy,Row(),1,1,0,10);
        var dash=Put(brand,Box(accent,2),0,0,9,0,H.Left,V.Center);
        dash.Width=4;dash.Height=16;dash.Effect=Glow(accent,10,.5);
        var logo=Put(brand,T("SHIFT  "+VersionLabel(ReleaseInfo.RunningVersion),15,white,700));
        logo.FontFamily=logoFace;
        Put(copy,TitleText("Что нового",31,true),0,0,0,2);
        Put(banner,Keyed(Icon("\uE711","Закрыть",CloseSheet,32,12,white,"#660A0B0F"),"notes-close"),0,14,14,0,H.Right,V.Top);
        return banner;
    }
    void NotesSection(StackPanel content,string label,List<string> lines,bool first){
        if(lines.Count==0)return;
        var title=Put(content,Row(),1,first?0:15,0,10);
        var badge=Put(title,Box(Tint,9,Glyph(first?0xf067:0xf00c,14,shadeAccent)),0,0,11,0,H.Left,V.Center);
        badge.Width=badge.Height=29;
        Put(title,T(label,18,white,700),0,0,0,1,H.Left,V.Center);
        foreach(var line in lines){
            var item=Put(content,new Grid(),0,0,0,8);
            var dot=Put(item,Box("#8791A1",3),13,9,0,0,H.Left,V.Top);
            dot.Width=dot.Height=4;
            var text=Put(item,T(line,15,muted,500),41,0,5,0);
            text.TextWrapping=TextWrapping.Wrap;
            text.LineHeight=22;
        }
    }
    void ShowNotes(bool fromSettings){
        var notes=ReleaseNotes.Read(ReleaseInfo.RunningVersion);
        if(notes.Added.Count+notes.Fixed.Count==0)return;
        bool automatic=notesPending;
        notesPending=false;
        ClearControllerView();DismissPicker();
        settingsOpen=true;ApplyPalette();
        notesOpen=true;returnToUpdates=fromSettings;
        shade.Visibility=Visibility.Visible;
        var shell=new StackPanel();
        var box=Box("#FF15171E",20);
        box.Width=646;box.HorizontalAlignment=H.Center;box.VerticalAlignment=V.Center;
        box.Effect=Glow("#000000",44,.42,14);
        var clip=new Grid();
        clip.Children.Add(shell);box.Child=clip;ClipTo(clip,20);
        Put(shell,NotesBanner());
        var content=new StackPanel();
        notesView=Put(shell,new ScrollViewer{Content=content,Focusable=false,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},29,23,17,8);
        content.Margin=M(0,0,10,0);
        DarkScrollbar(notesView);
        NotesSection(content,"Новое",notes.Added,true);
        NotesSection(content,"Исправления",notes.Fixed,false);
        var bottom=Put(shell,new Grid(),31,8,31,26);
        var caption=fromSettings?"Назад к обновлениям":"К библиотеке";
        var accept=Put(bottom,Keyed(Btn(T(caption,15,Contrast,700),CloseSheet,fromSettings?216:174,46,accent,11),"notes-done"),0,0,0,0,H.Right);
        Put(bottom,T(fromSettings?"Настройки   /   Обновления":"Список доступен в настройках обновлений",14,dim),1,0,196,0,H.Left,V.Center);
        modalBody=shell;typing=null;
        shade.Child=box;ResizeNotes();Enter(box,15);
        Keyboard.ClearFocus();accept.Focus();
        if(automatic){
            p.LastVersion=ReleaseInfo.RunningVersion.ToString();
            Save();
        }
    }
    void ResizeNotes(){
        if(!notesOpen)return;
        ((Border)shade.Child).Width=Math.Min(646,Math.Max(340,width-38));
        notesView.MaxHeight=Math.Max(88,Math.Min(490,height-283));
    }
    void ScrollNotes(int direction,bool pageStep){
        double step=pageStep?notesView.ViewportHeight*.8:56;
        notesView.ScrollToVerticalOffset(notesView.VerticalOffset+step*direction);
    }
}
