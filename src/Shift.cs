using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;
using W=System.Windows.FontWeights;
using Shape=System.Windows.Shapes.Path;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:System.Reflection.AssemblyTitle("Shift")]
[assembly:System.Reflection.AssemblyDescription("Shift • Игровая библиотека")]
[assembly:System.Reflection.AssemblyVersion("1.5.0.0")]
partial class Shift:Window {
 const string white="#F5F7FA",muted="#CCD0D8",dim="#9AA2B1",panel="#FA151821",line="#24FFFFFF",clear="Transparent",back="#0D0F14",ink="#07080A",card="#151821",hover="#1D212E",glass="#B812151D";
 static string[] colors={"#FF6A00","#FFB526","#27DDF5","#FA3552","#2EDEA0","#ECEFF5"};
 static string[] themes={"SHIFT Orange","Solar Amber","Cyber Cyan","Crimson Ops","Emerald Pulse","Obsidian Mono"};
 string Tint{get{return "#24"+accent.Substring(1);}}
 string Contrast{get{return Lum(C(accent))>.184?ink:white;}}
 string shadeAccent{get{return VisibleInk(accent);}}
 Grid category=new Grid(),feature=new Grid(),searchBox=new Grid();
 TextBlock clock;
 TextBox search;
 bool searching,usingPad;
 int actionFocus=-1,settingsTab;
 double heroTop,headY;
 DispatcherTimer launchTimer=new DispatcherTimer(),pad=new DispatcherTimer(),minute=new DispatcherTimer();
 Game pending;DateTime startAt;
 Border progress;
 Grid progressBox;
 System.Windows.Media.Effects.BlurEffect bgBlur;


 string[] tabs={"Библиотека","Избранное","Недавние","Программы","Скрытые","Установленные","Не установлены"};
 string[] names={"Все игры","Избранные игры","Недавно запущенные","Программы","Скрытые игры","Установленные игры","Не установлены"};
 string tabTitle{get{return find.Length>0?"Результаты поиска":collection!=null?CollectionName():filter.Length>0?filter:source.Length>0?source:names[page];}}
 int lowerCount;
 int[] selectionTabs={0,5,1,2};
 static Color C(string code){return ((SolidColorBrush)B(code)).Color;}
 static LinearGradientBrush Fade(string from,string to,double x,double y){
  var grad=new LinearGradientBrush(C(from),C(to),0);grad.StartPoint=new Point(0,0);grad.EndPoint=new Point(x,y);return grad;
 }
 static LinearGradientBrush Gradient(bool horizontal,params string[] stops){
  var brush=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(horizontal?1:0,horizontal?0:1)};
  for(int i=0;i<stops.Length;i+=2)brush.GradientStops.Add(new GradientStop(C(stops[i]),double.Parse(stops[i+1],System.Globalization.CultureInfo.InvariantCulture)));
  return brush;
 }
 static System.Windows.Media.Effects.DropShadowEffect Glow(string color,double radius,double opacity,double depth=0){
  return new System.Windows.Media.Effects.DropShadowEffect{Color=C(color),BlurRadius=radius,ShadowDepth=depth,Direction=270,Opacity=opacity,RenderingBias=System.Windows.Media.Effects.RenderingBias.Performance};
 }



 Library lib=new Library();
 Prefs p {get{return lib.P;}}
 bool settingsOpen;
 bool adapting {get{return p.DynamicGameColor&&!settingsOpen&&cur!=null;}}
 string themeAccent {get{return p.Custom??colors[Math.Max(0,Math.Min(5,p.Preset))];}}
 string accent {get{return adapting?cur.accentColor:themeAccent;}}
 string accessory {get{return adapting?cur.accentSecondary:themeAccent;}}
 readonly SolidColorBrush live=new SolidColorBrush();
 readonly SolidColorBrush readable=new SolidColorBrush();
 readonly SolidColorBrush onLive=new SolidColorBrush();
 readonly SolidColorBrush wash1=new SolidColorBrush();
 readonly SolidColorBrush wash2=new SolidColorBrush();
 bool initializedPalette;
 string lastMain,lastSecondary;
 static double Lum(Color c){
  Func<byte,double> linear=ch=>{double s=ch/255d;return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);};
  return .2126*linear(c.R)+.7152*linear(c.G)+.0722*linear(c.B);
 }
 static string VisibleInk(string hex){
  Color c=C(hex);
  for(int n=0;n<12&&Lum(c)<.405;n++){
   c=Color.FromRgb((byte)(c.R+(255-c.R)*.18),(byte)(c.G+(255-c.G)*.18),(byte)(c.B+(255-c.B)*.18));
  }
  return c.ToString();
 }
 void Recolor(SolidColorBrush brush,Color target,int ms){
  Color start=brush.Color;
  brush.BeginAnimation(SolidColorBrush.ColorProperty,null);
  brush.Color=target;
  if(Motion&&initializedPalette&&start!=target)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(start,target,TimeSpan.FromMilliseconds(ms)){
   FillBehavior=FillBehavior.Stop,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
  });
 }
 void ApplyPalette(){
  string main=accent,second=accessory;
  if(main==lastMain&&second==lastSecondary&&Motion)return;
  lastMain=main;lastSecondary=second;
  Recolor(live,C(main),300);Recolor(readable,C(shadeAccent),300);
  Recolor(onLive,C(Contrast),300);Recolor(wash1,C(main),400);Recolor(wash2,C(second),400);
  initializedPalette=true;
 }
 System.Windows.Media.Effects.DropShadowEffect LiveGlow(double radius,double opacity,double depth=0){
  var e=Glow(accent,radius,opacity,depth);
  var bind=new System.Windows.Data.Binding("Color"){Source=live,Mode=System.Windows.Data.BindingMode.OneWay};
  System.Windows.Data.BindingOperations.SetBinding(e,System.Windows.Media.Effects.DropShadowEffect.ColorProperty,bind);
  return e;
 }
 void Atmosphere(){
  Action<SolidColorBrush,double,double,double,double,double> place=(brush,x,y,rx,ry,strength)=>{
   var mask=new RadialGradientBrush{Center=new Point(x,y),GradientOrigin=new Point(x,y),RadiusX=rx,RadiusY=ry};
   mask.GradientStops.Add(new GradientStop(Colors.White,0));
   mask.GradientStops.Add(new GradientStop(Color.FromArgb(110,255,255,255),.52));
   mask.GradientStops.Add(new GradientStop(Colors.Transparent,1));
   Put(root,new Border{IsHitTestVisible=false,Background=brush,OpacityMask=mask,Opacity=strength});
  };
  place(wash1,.10,.34,.64,.59,.19);
  place(wash2,.86,.54,.56,.63,.24);
  place(wash1,.16,.90,.48,.45,.095);
 }
 static TextBlock TitleText(string name,double size,bool large){
  var t=T(name,size,white,large?700:500);t.FontFamily=large?titleFace:heading;
  t.Padding=M(0,0,size*.02);
  return t;
 }
 void FadeElement(UIElement el,double destination,int ms,bool animate){
  double previous=el.Opacity;el.BeginAnimation(OpacityProperty,null);
  el.Opacity=destination;
  if(animate&&Motion&&Math.Abs(previous-destination)>.005)el.BeginAnimation(OpacityProperty,Tween(previous,destination,ms));
 }


 Game cur;
 int page;
 string[] labels={"Все игры","Избранное","Недавние","Программы","Скрытые","Установленные","Не установлены"};
 string[] sorts={"По времени в игре","По названию","По дате запуска","По размеру","По типу игры","Сначала установленные"};
 List<Game> shown=new List<Game>();
 Grid root=new Grid(),sky=new Grid(),top=new Grid(),foot=new Grid(),details=new Grid(),summary=new Grid();
 Canvas ribbon=new Canvas{Background=Brushes.Transparent,ClipToBounds=true};
 StackPanel modalBody;
 TextBox typing;
 string find="";
 int index=-1,slots;
 double width,height,margin,cw,ch,gap,baseY,anchor;
 Point mouseAt=new Point(-1,-1);
 List<int> tabIds=new List<int>();
 bool full;
 WindowState oldWindow;
 bool modal {get{return shade!=null&&shade.Visibility==Visibility.Visible;}}
 Game scene;
 class Tile {
  public Grid Card,Image;public FrameworkElement Badge;
  public Border Edge;
  public ScaleTransform Zoom=new ScaleTransform();
  public TranslateTransform Drift=new TranslateTransform();
  public bool Selected;
  public int Index;
 }
 Dictionary<int,Tile> tiles=new Dictionary<int,Tile>();
 TranslateTransform track=new TranslateTransform();
 Canvas lane=new Canvas();



 Border toast,shade;
 DispatcherTimer timer=new DispatcherTimer();
 Dictionary<string,BitmapSource> images=new Dictionary<string,BitmapSource>();

 bool testing; string source="";
 static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>();
 static Brush B(string hex){
  SolidColorBrush brush;
  if(!brushes.TryGetValue(hex,out brush)){
   brush=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);brush.Freeze();
   if(brushes.Count>=768)brushes.Clear();
   brushes.Add(hex,brush);
  }
  return brush;
 }
 static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
 static T Put<T>(Panel a,T e,double l=0,double t=0,double r=0,double b=0,H h=H.Stretch,V v=V.Stretch) where T:FrameworkElement {
  e.Margin=M(l,t,r,b);e.HorizontalAlignment=h;e.VerticalAlignment=v;a.Children.Add(e);return e;
 }
 static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
 static readonly Uri Package=System.IO.Packaging.PackUriHelper.Create(new Uri("application:///"));
 static FontFamily FontAsset(string file,string family){
  return new FontFamily(Package,"./ui/"+file+".ttf#"+family);
 }
 static readonly FontFamily regular=FontAsset("manrope400","SHIFT Manrope 400");
 static readonly FontFamily medium=FontAsset("manrope500","SHIFT Manrope 500");
 static readonly FontFamily semi=FontAsset("manrope600","SHIFT Manrope 600");
 static readonly FontFamily bold=FontAsset("manrope700","SHIFT Manrope 700");
 static readonly FontFamily heading=FontAsset("unbounded500","SHIFT Unbounded 500");
 static readonly FontFamily titleFace=FontAsset("unbounded700","SHIFT Unbounded 700");
 static readonly FontFamily logoFace=FontAsset("unbounded800","SHIFT Unbounded 800");
 static readonly FontFamily awesome=FontAsset("awesome","FontAwesome");
 static TextBlock T(string s,double n=14,string c=white,int wt=500){
  wt=wt<=449?400:wt<550?500:wt<650?600:700;
  FontFamily face=wt==400?regular:wt==500?medium:wt==600?semi:bold;
  var block=new TextBlock{Text=s,FontFamily=face,FontSize=n,Foreground=B(c),FontWeight=FontWeight.FromOpenTypeWeight(wt),VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  block.SnapsToDevicePixels=true;
  TextOptions.SetTextFormattingMode(block,n<19?TextFormattingMode.Display:TextFormattingMode.Ideal);
  TextOptions.SetTextRenderingMode(block,TextRenderingMode.ClearType);
  TextOptions.SetTextHintingMode(block,TextHintingMode.Fixed);
  return block;
 }
 static readonly Dictionary<string,int> Symbols=new Dictionary<string,int>{
  {"\uE70D",0xf107},{"\uE70F",0xf040},{"\uE710",0xf067},{"\uE711",0xf00d},
  {"\uE712",0xf141},{"\uE713",0xf013},{"\uE71C",0xf1de},{"\uE721",0xf002},
  {"\uE72C",0xf021},{"\uE734",0xf006},{"\uE735",0xf005},{"\uE73E",0xf00c},
  {"\uE740",0xf065},{"\uE74D",0xf1f8},{"\uE768",0xf04b},{"\uE76B",0xf104},
  {"\uE76C",0xf105},{"\uE774",0xf108},{"\uE782",0xf17a},{"\uE896",0xf019},
  {"\uE8B7",0xf07c},{"\uE8BB",0xf00d},{"\uE8CB",0xf160},{"\uE8EC",0xf02c},
  {"\uE921",0xf068},{"\uE922",0xf096},{"\uE946",0xf05a},{"\uEB9F",0xf03e},{"\uED1A",0xf070}
 };
 static GlyphTypeface glyphSet;
 static Dictionary<int,Geometry> shapes=new Dictionary<int,Geometry>();
 static FrameworkElement Glyph(int code,double size,string color){
  if(glyphSet==null)new Typeface(awesome,FontStyles.Normal,W.Normal,FontStretches.Normal).TryGetGlyphTypeface(out glyphSet);
  ushort which;Geometry geo;
  if(glyphSet==null||!glyphSet.CharacterToGlyphMap.TryGetValue(code,out which))return T("•",size,color);
  if(!shapes.TryGetValue(code,out geo)){geo=glyphSet.GetGlyphOutline(which,1000,1000);geo.Freeze();shapes[code]=geo;}
  double ratio=geo.Bounds.Width/geo.Bounds.Height;
  return new Shape{Data=geo,Fill=B(color),Stretch=Stretch.Uniform,Width=size*Math.Min(1,ratio),Height=size*Math.Min(1,1/ratio),VerticalAlignment=V.Center,HorizontalAlignment=H.Center,SnapsToDevicePixels=false};
 }
 static readonly Dictionary<string,BitmapSource> marks=new Dictionary<string,BitmapSource>();
 static readonly string steamBase=(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string)??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
 static BitmapSource ClientAsset(string path){
  BitmapSource output;
  if(marks.TryGetValue(path,out output))return output;
  try{
   if(path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
    using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(path))output=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
   }else{
    var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.UriSource=new Uri(Path.GetFullPath(path));b.EndInit();output=b;
   }
   output.Freeze();marks[path]=output;return output;
  }catch{marks[path]=null;return null;}
 }
 static FrameworkElement I(string code,double size=16,string c=white){
  if(code=="\uE713"||code=="\uE740"){
   var file=code=="\uE713"?"icon_settings.png":"icon_view_fullscreen.png";
   var img=ClientAsset(Path.Combine(steamBase,"steamui","images",file));
   if(img!=null)return new Border{Width=size+1,Height=size+1,OpacityMask=new ImageBrush(img){Stretch=Stretch.Uniform},Background=B(c),VerticalAlignment=V.Center};
  }
  int id;Symbols.TryGetValue(code,out id);
  return Glyph(id,(code=="\uE76C"||code=="\uE76B"||code=="\uE70D")?size+1:size,c);
 }
 static FrameworkElement Brand(string name,string c,double n=17){
  if(name=="Xbox")return Vector("M2 5 Q6 0 12 0 Q18 0 22 5 Q20 3 12 8 Q4 3 2 5 Z M1 6 Q-2 12 3 19 Q1 15 9 9 Q4 5 1 6 Z M23 6 Q26 12 21 19 Q23 15 15 9 Q20 5 23 6 Z M4 21 Q12 27 20 21 Q20 17 12 12 Q4 17 4 21 Z",n,n,c);
  if(name=="Windows")return Glyph(0xf17a,n,c);
  bool steam=name=="Steam";
  var path=steam?Path.Combine(steamBase,"Steam.exe"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Epic Games\Launcher\EpicGamesLauncher.exe");
  var icon=ClientAsset(path);
  if(icon==null)return Glyph(steam?0xf1b6:0xf11b,n,c);
  return new Image{Source=icon,Width=n+3,Height=n+3,Stretch=Stretch.Uniform};
 }
 void Notices(){
  var st=Sheet("Шрифты и лицензии");
  using(var r=new StreamReader(typeof(Shift).Assembly.GetManifestResourceStream("notices.txt"))){
   var text=Put(st,T(r.ReadToEnd(),14,muted,400),2,0,9);
   text.TextWrapping=TextWrapping.Wrap;text.LineHeight=21;
  }
 }



 static Border Box(string bg,double r,UIElement child=null,string stroke=null){
  return new Border{Child=child,CornerRadius=new CornerRadius(r),Background=B(bg),BorderBrush=B(stroke??clear),BorderThickness=new Thickness(stroke==null?0:1)};
 }
 static ControlTemplate template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Grid><Border Background='{TemplateBinding Background}' CornerRadius='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'><ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 <Border x:Name='hover' CornerRadius='{Binding Tag,RelativeSource={RelativeSource TemplatedParent}}' IsHitTestVisible='False'/></Grid>
 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Background' Value='#15FFFFFF'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='hover' Property='BorderBrush' Value='#99FFFFFF'/><Setter TargetName='hover' Property='BorderThickness' Value='1'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='hover' Property='Background' Value='#25000000'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
 static Button Btn(UIElement e,Action fn,double width=double.NaN,double height=40,string bg=clear,double radius=10,string tip=null){
  var b=new Button{Content=e,Template=template,Background=B(bg),BorderThickness=new Thickness(0),Tag=new CornerRadius(radius),Cursor=Cursors.Hand,Width=width,Height=height,HorizontalContentAlignment=H.Center,ToolTip=tip,FocusVisualStyle=null};
  b.Click+=delegate{fn();};return b;
 }
 static new Button Icon(string code,string tip,Action fn,double n=36,double sz=16,string color=muted,string bg=clear){
  return Btn(I(code,sz,color),fn,n,n,bg,10,tip);
 }
 static StackPanel Pair(FrameworkElement a,string s,double n=14,string c=white,int wt=600,double gap=9){
  var r=Row();Put(r,a,0,0,gap,0,H.Center,V.Center);Put(r,T(s,n,c,wt),0,0,0,0,H.Center,V.Center);return r;
 }
 static void Stroke(Border b,string c,double thick=1){b.BorderBrush=B(c);b.BorderThickness=new Thickness(thick);}
 static void ClipTo(Grid e,double r){
  e.SizeChanged+=delegate{e.Clip=new RectangleGeometry(new Rect(0,0,e.ActualWidth,e.ActualHeight),r,r);};
 }
 void Save(){if(!testing&&!lib.Save())Note("Не удалось сохранить настройки");}
 void Note(string s){
  toast.Child=T(s,14,white,600);toast.Visibility=Visibility.Visible;timer.Stop();timer.Start();
 }
 void CloseSheet(){
  bool backToUpdates=notesOpen&&returnToUpdates;
  notesOpen=returnToUpdates=false;notesView=null;
  ClearControllerView();DismissPicker();settingsOpen=false;ApplyPalette();
  pending=null;launchTimer.Stop();shade.Visibility=Visibility.Collapsed;
  shade.Child=null;modalBody=null;typing=null;Keyboard.ClearFocus();Focus();Footer();
  if(backToUpdates){settingsTab=3;Preferences();FocusControl("notes-show");}
  else if(notesPending)ShowNotes(false);
 }
 static Shape Vector(string path,double w,double h,string c){
  return new Shape{Width=w,Height=h,Fill=B(c),Stretch=Stretch.Fill,Data=Geometry.Parse(path)};
 }
 static TextBlock Display(string text,double size,string c=white,int weight=600){
  return T(text,size,c,weight);
 }
 static DoubleAnimation Tween(double from,double to,int milliseconds,int delay=0){
  return new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(milliseconds)){BeginTime=TimeSpan.FromMilliseconds(delay),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
 }
 bool Motion{get{return p.Motion&&!testing&&SystemParameters.ClientAreaAnimation;}}
 void Enter(FrameworkElement item,double distance=12,int delay=0){
  if(!Motion)return;
  var move=new TranslateTransform();item.RenderTransform=move;
  item.Opacity=0;
  var appear=Tween(0,1,230,delay);appear.FillBehavior=FillBehavior.HoldEnd;
  item.BeginAnimation(OpacityProperty,appear);move.BeginAnimation(TranslateTransform.YProperty,Tween(distance,0,260,delay));
 }
 void Frame(){
  Title="SHIFT "+VersionLabel(ReleaseInfo.RunningVersion)+"  •  Библиотека игр";WindowStyle=WindowStyle.None;
  WindowChrome.SetWindowChrome(this,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(5),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
  Background=B(ink);Foreground=B(white);FontFamily=medium;UseLayoutRounding=true;
  SnapsToDevicePixels=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
  RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
  WindowStartupLocation=WindowStartupLocation.CenterScreen;MinWidth=874;MinHeight=558;
  var wa=SystemParameters.WorkArea;Width=Math.Min(1440,wa.Width-28);Height=Math.Min(844,wa.Height-24);
  Content=root;root.Background=B(ink);root.ClipToBounds=true;
  Put(root,sky);sky.ClipToBounds=true;sky.IsHitTestVisible=false;
  Put(root,new Border{Background=Gradient(false,"#EF07080A","0","#620D0F14",".28","#B90D0F14",".52","#F30D0F14",".88",back,"1"),IsHitTestVisible=false});
  Atmosphere();
  Put(root,feature);feature.IsHitTestVisible=false;feature.ClipToBounds=true;
  Put(root,summary);
  Put(root,ribbon,0,0,0,0,H.Stretch,V.Top);ribbon.Children.Add(lane);lane.RenderTransform=track;
  Put(root,category,0,0,0,0,H.Stretch,V.Top);category.Height=42;
  Put(root,top,0,0,0,0,H.Stretch,V.Top);top.Height=72;top.Background=B("#3507080A");
  Put(root,foot,0,0,0,0,H.Stretch,V.Bottom);foot.Height=44;foot.Background=B("#C407080A");
  top.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed&&!full){if(e.ClickCount==2)Maximize();else DragMove();}};
  search=new TextBox{FontSize=16,Foreground=B(white),Background=B(clear),BorderThickness=new Thickness(0),CaretBrush=B(white),VerticalContentAlignment=V.Center};
  search.TextChanged+=delegate{if(!searching||find==search.Text)return;find=search.Text;cur=null;UpdateLibrary();};
  shade=Put(root,Box("#AA06070A",0));shade.Visibility=Visibility.Collapsed;
  shade.MouseDown+=(s,e)=>{if(e.OriginalSource==shade)CloseSheet();e.Handled=true;};
  toast=Put(root,Box("#FA292D38",14),0,0,0,56,H.Center,V.Bottom);toast.Padding=M(24,13,24,13);toast.Visibility=Visibility.Collapsed;
  timer.Interval=TimeSpan.FromSeconds(2.6);timer.Tick+=delegate{timer.Stop();toast.Visibility=Visibility.Collapsed;};
  minute.Interval=TimeSpan.FromSeconds(1);minute.Tick+=delegate{if(clock!=null){string now=DateTime.Now.ToString("HH:mm");if(clock.Text!=now)clock.Text=now;}};minute.Start();
  root.SizeChanged+=delegate{if(root.ActualWidth>300&&root.ActualHeight>200)QueueLayout();};
  StateChanged+=delegate{root.Margin=new Thickness(!full&&WindowState==WindowState.Maximized?7:0);};
  PreviewMouseWheel+=(s,e)=>{if(!modal&&e.Delta!=0){Move((e.Delta>0?-1:1)*(GridView?slots:1));e.Handled=true;}};
  MouseDown+=(s,e)=>{if(e.ChangedButton==MouseButton.XButton1)Cancel();};
  PreviewKeyDown+=Keys;
  AllowDrop=true;
  Drop+=(s,e)=>{if(!modal&&e.Data.GetDataPresent(DataFormats.FileDrop))Import((string[])e.Data.GetData(DataFormats.FileDrop));};
  Closing+=delegate{pad.Stop();launchTimer.Stop();Save();};
  Loaded+=delegate{if(!testing){pad.Tick+=Poll;pad.Interval=TimeSpan.FromMilliseconds(20);pad.Start();}};
  page=0;
 }
 void Maximize(){if(full){Fullscreen();return;}WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 void LayoutAll(){
  if(sleeping)return;
  width=root.ActualWidth>300?root.ActualWidth:Width;height=root.ActualHeight>200?root.ActualHeight:Height;
  margin=Math.Round(Math.Max(39,width*.047));
  gap=Math.Round(Math.Min(31,Math.Max(21,width*.0175)));
  headY=Math.Round(Math.Max(76,Math.Min(156,72+(height-500)*.15)));
  category.Margin=M(margin-8,headY,margin,0);
  baseY=headY+(height<670?62:78);
  cw=Math.Round(Math.Max(280,Math.Min(340,width*.219))*(CardSize==0?.84:CardSize==2?1.18:1));
  cw=Math.Min(cw,Math.Floor((height-baseY-249)*1.76));
  cw=Math.Max(230,cw);ch=Math.Round(cw*9/16);
  slots=Math.Max(1,(int)Math.Floor((width-2*margin+gap)/(cw+gap)));
  if(GridView){
   slots=Math.Max(2,(int)Math.Round((width-2*margin+gap)/((CardSize==0?225:CardSize==2?335:280)+gap)));
   cw=Math.Floor((width-2*margin+gap)/slots-gap);
   ch=Math.Round(cw*9/16);
   baseY=height<665?135:164;headY=baseY-64;category.Margin=M(margin-8,headY,margin,0);
  }
  lowerCount=GridView?Math.Max(1,(int)Math.Floor((height-44-baseY-12+gap)/(ch+gap))):1;
  double pad=GridView?24:42;
  ribbon.Margin=M(0,baseY-pad);ribbon.Height=GridView?height-baseY-44+pad:ch+pad*2+10;
  heroTop=Math.Round(baseY+ch);
  summary.Margin=M(margin,heroTop+9,margin,44);
  feature.Margin=M(0,heroTop-16,0,44);
  Nav();Footer();ShowScene(true);Catalog(true);ResizePicker();ResizeNotes();ResizeSheet();
 }
 void Nav(){
  if(search.Parent!=null)((Panel)search.Parent).Children.Remove(search);
  top.Children.Clear();bool narrow=width<1170;
  var logo=Put(top,Row(),margin,0,0,0,H.Left,V.Center);
  var dash=Put(logo,Box(accent,2),0,1,11,0,H.Center,V.Center);dash.Width=4;dash.Height=22;dash.Background=live;dash.Effect=LiveGlow(10,.65);
  var mark=Put(logo,T("SHIFT",narrow?18:22,white,700),0,0,0,1,H.Left,V.Center);mark.FontFamily=logoFace;mark.FontWeight=W.ExtraBold;
  double left=margin+(narrow?(width<965?100:121):165);
  if(cinema&&!narrow)Put(logo,Btn(Glyph(0xf11b,24,shadeAccent),MainMenu,43,40,clear,10,"Игровой режим"),5);
  if(!searching){
   var nav=Put(top,Row(),left,0,0,0,H.Left,V.Center);
   foreach(int x in selectionTabs){
    bool selected=x==page||x==0&&(page==6||page==3||page==4);
    var inside=new Grid{Height=72};
    var txt=Put(inside,T(tabs[x],narrow?14:16,selected?white:"#C6C8CE",selected?600:500),narrow?(width<965?5:9):16,0,narrow?(width<965?5:9):16,0,H.Center,V.Center);
    if(selected){
     var indicator=Put(inside,Box(accent,2),narrow?(width<965?5:9):16,0,narrow?(width<965?5:9):16,0,H.Stretch,V.Bottom);indicator.Height=3;
     indicator.Background=live;indicator.Effect=LiveGlow(10,.48);
    }
    Put(nav,Btn(inside,()=>Go(x),double.NaN,72,clear,10));
   }
  }else{
   var box=new Grid();var holder=Put(top,Box("#25FFFFFF",12,box),left,0,0,0,H.Left,V.Center);
   holder.Width=Math.Min(610,width-left-308);holder.Height=45;
   Put(box,I("\uE721",18,white),15,0,0,0,H.Left,V.Center);
   var prompt=Put(box,T("Название игры, жанр или платформа",16,dim),47,0,44,0,H.Stretch,V.Center);
   prompt.Visibility=search.Text==""?Visibility.Visible:Visibility.Collapsed;
   Put(box,search,44,0,46,0);
   Put(box,Icon("\uE711","Выйти из поиска",()=>Search(false),34,13),0,0,6,0,H.Right,V.Center);
   searchBox=box;
  }
  var sys=Put(top,Row(),0,0,full?margin:12,0,H.Right,V.Center);
  string outline=full?"M0,4 H4 V0 H6 V6 H0Z M12,0 H14 V4 H18 V6 H12Z M0,12 H6 V18 H4 V14 H0Z M12,12 H18 V14 H14 V18 H12Z":
      "M0,0 H6 V2 H2 V6 H0Z M12,0 H18 V6 H16 V2 H12Z M0,12 H2 V16 H6 V18 H0Z M16,12 H18 V18 H12 V16 H16Z";
  Put(sys,Keyed(Btn(Vector(outline,17,17,white),Fullscreen,narrow?32:40,40,clear,10,
      full?"Выйти из полноэкранного режима   F11":"На весь экран   F11"),"fullscreen"),0,0,narrow?0:4,0,H.Center,V.Center);
  if(cinema&&!narrow)Put(sys,Icon("\uE712","Меню   F1",MainMenu,42,19,white));
  if(!searching)Put(sys,Icon("\uE721","Поиск   /",()=>Search(true),narrow?34:42,19,white),0,0,narrow?0:8,0,H.Center,V.Center);
  clock=Put(sys,T(DateTime.Now.ToString("HH:mm"),16,white,550),narrow?3:12,0,narrow?5:12,0,H.Center,V.Center);
  Put(sys,Icon("\uE713","Настройки",Settings,42,20,white),0,0,full?0:(narrow?5:22),0,H.Center,V.Center);
  if(!full){
   double d=narrow?30:35;
   Put(sys,Icon("\uE921","Свернуть",()=>WindowState=WindowState.Minimized,d,12,dim));
   Put(sys,Icon("\uE922","Развернуть",Maximize,d,12,dim));
   Put(sys,Icon("\uE8BB","Закрыть",Close,d,13,dim));
  }
 }
 void PaintScene(BitmapSource img,bool force){
  var layer=new Grid{Background=B(ink)};
  var right=new Grid();
  if(img!=null){
   var b=new ImageBrush(img){Stretch=Stretch.UniformToFill,AlignmentX=cur.Id=="steam:730"?AlignmentX.Right:AlignmentX.Center,AlignmentY=AlignmentY.Center};
   var bg=Put(layer,new Border{Background=b},-60,-60,-60,-60);
   bgBlur=new System.Windows.Media.Effects.BlurEffect{Radius=p.Blur,RenderingBias=System.Windows.Media.Effects.RenderingBias.Performance};
   bg.Effect=bgBlur;
   bg.CacheMode=new BitmapCache{RenderAtScale=p.Blur>10?.36:p.Blur>0?.6:1};
   Put(layer,Box("#94000000",0));
   if(!GridView){
    right.OpacityMask=Gradient(true,"#00FFFFFF","0","#00FFFFFF",".32","#44FFFFFF",".49","#DEFFFFFF",".7","#FFFFFFFF","1");
    var stage=Put(right,new Grid());
    stage.OpacityMask=Gradient(false,"#00FFFFFF","0","#95FFFFFF",".16","#FFFFFFFF",".37","#E2FFFFFF",".78","#40FFFFFF","1");
    bool cs=cur.Id=="steam:730";
    double w=cs?width*.87:width*.62;
    var art=Put(stage,new Border{Width=w,Background=new ImageBrush(img){Stretch=Stretch.UniformToFill,AlignmentX=cs?AlignmentX.Right:AlignmentX.Center,AlignmentY=cur.Platform=="Epic Games"?AlignmentY.Center:AlignmentY.Top}},0,0,0,0,H.Right,V.Stretch);
    art.OpacityMask=Gradient(true,"#00FFFFFF","0","#FFFFFFFF",cs?".6":".36","#FFFFFFFF",".98");
    art.Opacity=cs?.91:.78;
   }
  }else{
   bgBlur=null;
   layer.Background=Fade(Tint,back,.65,.85);
  }
  Cross(sky,layer,force);Cross(feature,right,force);
 }
 static string Total(int n){return n+" "+(n%100>=11&&n%100<=14?"игр":n%10==1?"игра":n%10>=2&&n%10<=4?"игры":"игр");}
 TextBlock actionHint;
 string LaunchHint(){return cur==null?"Выбор":usingPad||cur.State==PlayState.Check?ActionName(cur):cur.Installed?"Запуск":"Установка";}
 TextBlock Hint(StackPanel a,string key,string text,Action act){
  var group=Row();var txt=T(key,13,white,600);txt.HorizontalAlignment=H.Center;
  var cap=Put(group,Box("#1CFFFFFF",6,txt),0,0,8,0,H.Left,V.Center);cap.Padding=M(6,2,6,3);cap.MinWidth=25;
  var caption=Put(group,T(text,width<1050?13:14,muted,450));
  Put(a,Btn(group,act,double.NaN,35),0,0,width<1050?14:26,0,H.Left,V.Center);
  return caption;
 }
 void Footer(){
  actionHint=null;
  foot.Children.Clear();var left=Put(foot,Row(),margin,0,0,0,H.Left,V.Center);
  if(usingPad){
   actionHint=Hint(left,ConfirmKey,LaunchHint(),Confirm);Hint(left,SearchKey,"Поиск",()=>Search(true));Hint(left,"LB  RB","Вкладки",()=>SwitchTab(1));Hint(left,FilterKey,"Фильтры",FilterPanel);Hint(left,"Start","Меню",MainMenu);
  }else{
   Hint(left,"←  →","Выбор игры",()=>Move(1));
   if(cur!=null)actionHint=Hint(left,"Enter",LaunchHint(),Confirm);
   Hint(left,"/","Поиск",()=>Search(true));Hint(left,"Esc","Назад",Cancel);
   if(width>=970)Hint(left,"F11",full?"В окно":"На весь экран",Fullscreen);
  }
  Put(foot,T(page==3?shown.Count+" прилож.":Total(shown.Count),14,muted,600),0,0,margin,0,H.Right,V.Center);
 }


 string filter="";
 string[] basic={"Соревновательные","Сюжетные","Кооперативные","Казуальные","Шутеры","Хорроры","Экшен","Платформеры","Королевская битва","RPG","Гонки","Стратегии","Симуляторы","Выживание","Песочницы","Спорт"};
 string[] Types(Game g){return PlayFilter.GameTags(g);}
 string Primary(Game g){return Types(g).FirstOrDefault()??"Без типа";}
 bool Match(Game g,int n){
  if(n==4)return g.E.Hidden;
  if(g.E.Hidden)return false;
  switch(n){case 5:return g.Installed&&!g.Tool;case 6:return !g.Installed&&!g.Tool;case 0:return !g.Tool;case 1:return g.E.Star;case 2:return g.Recent>0&&!g.Tool;case 3:return g.Tool;default:return g.Platform==labels[n]&&!g.Tool;}
 }
 void Platforms(){
  var menu=Sheet("Платформа");
  var games=lib.Games.Where(g=>Match(g,page)&&HasName(g)&&MatchesTag(g,filter)).ToList();
  foreach(string x in new[]{""}.Concat(games.Select(g=>g.Platform).Distinct().OrderBy(x=>x))){
   int n=games.Count(g=>x==""||g.Platform==x);
   Option(menu,(x==""?"Все платформы":x)+"   ·   "+n,()=>{source=x;CloseSheet();Render();},source==x);
  }
 }
 bool HasName(Game g){return (g.Name+" "+g.E.Types+" "+g.Platform).IndexOf(find.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;}
 bool MatchesTag(Game game,string tag){
  return tag==""||(tag=="Без типа"?Types(game).Length==0:Types(game).Contains(tag,StringComparer.CurrentCultureIgnoreCase));
 }
 void Requery(){
  if(collection!=null){shown=collection.Results(lib.Games.Where(HasName));return;}
  var q=lib.Games.Where(g=>Match(g,page)&&HasName(g)&&(source==""||g.Platform==source)&&MatchesTag(g,filter));
  int sort=page==2?2:p.Sort;
  var sorted=sort==1?q.OrderBy(g=>g.Name):sort==2?q.OrderByDescending(g=>g.Recent):sort==3?q.OrderByDescending(g=>g.Size):sort==4?q.OrderBy(g=>Primary(g)):sort==5?q.OrderByDescending(g=>g.Installed).ThenByDescending(g=>g.Minutes):q.OrderByDescending(g=>g.Minutes);
  shown=sorted.ThenBy(g=>g.Name).ToList();
 }
 void DispatchGame(Game g){
  if(testing)return;
  try{
   Availability.Check(g);if(g.State==PlayState.Check){Note(g.Status);Properties(g);return;}
   if(!g.Installed&&g.Platform=="Epic Games"&&!Availability.HasHandler("com.epicgames.launcher")){
    EpicClientHelp();return;
   }
   var process=Process.Start(Library.Start(g));
   if(!g.Installed){if(process!=null)process.Dispose();Note("Запрос на установку отправлен в "+g.Platform);return;}
   WatchGame(g,process);g.E.Last=Library.Now;p.Selection=g.Id;Save();AfterLaunch();if(!sleeping){Render();Note("Запуск  •  "+g.Name);}
  }catch{Note("Ошибка запуска. Проверьте путь или игровой клиент.");}
 }



 string ActionName(Game g){return g.State==PlayState.Check?(g.Platform=="Windows"?"Указать файл":"Проверить"):!g.Installed?"Установить":g.Tool?"Открыть":"Играть";}
 void Go(int n){collection=null;page=n;source=find=filter="";searching=false;search.Clear();cur=null;p.Selection=null;actionFocus=-1;Render();}
 void Rebuild(){
  Requery();if(!shown.Contains(cur))cur=null;
  if(cur==null)cur=shown.Find(g=>g.Id==p.Selection)??shown.FirstOrDefault();
  index=shown.IndexOf(cur);actionFocus=-1;
 }
 void Render(){Rebuild();LayoutAll();}
 void UpdateLibrary(){
  if(searchBox.Children.Count>1)searchBox.Children[1].Visibility=find.Length>0?Visibility.Collapsed:Visibility.Visible;
  Rebuild();ShowScene();Footer();Catalog(true);
 }
 void Search(bool on){
  searching=on;actionFocus=-1;
  if(!on){find="";search.Clear();Keyboard.ClearFocus();Focus();}
  Nav();UpdateLibrary();if(on){search.Focus();search.SelectAll();if(usingPad)PadKeyboard();}
 }
 void Star(Game g){
  if(g==null)return;
  g.E.Star=!g.E.Star;Save();
  if(page==1||collection!=null&&collection.Favorites){Render();return;}
  Info();if(tiles.ContainsKey(index))UpdateCard(tiles[index],true,true);
 }
 void Confirm(){
  if(notesOpen){CloseSheet();return;}
  if(modal){DialogSelect();return;}
  if(cur==null){if(!lib.Games.Any(x=>Match(x,0)))AddGames();else FilterPanel();return;}
  if(actionFocus==1)Star(cur);else if(actionFocus==2)Details(cur);else Launch(cur);
 }
 void Cancel(){
  if(padTest){settingsTab=2;Preferences();return;}
  if(modal){CloseSheet();return;}
  if(searching){Search(false);return;}
  if(actionFocus>=0){actionFocus=-1;Info();return;}
  if(find!=""||filter!=""||source!=""||page!=0||collection!=null)Go(0);else if(full)Fullscreen();
 }
 void Move(int dir){
  if(modal||index<0)return;
  actionFocus=-1;PickIndex(Math.Max(0,Math.Min(shown.Count-1,index+dir)),true);
 }
 void PickIndex(int k,bool center){
  if(k<0||k>=shown.Count||modal)return;
  if(k==index)return;
  long now=Stopwatch.GetTimestamp();
  rapid=lastMove!=0&&(now-lastMove)<Stopwatch.Frequency*(usingPad?Math.Max(170,options.Repeat+50):150)/1000d;
  lastMove=now;
  index=k;cur=shown[k];p.Selection=cur.Id;actionFocus=-1;
  ShowScene();Catalog(false,center);if(actionHint!=null)actionHint.Text=LaunchHint();
 }
 TextBlock pageCounter;
 Button previousCard,nextCard;
 void UpdateHeading(){
  pageCounter.Text=(index+1).ToString("00");
  previousCard.IsEnabled=index>0;nextCard.IsEnabled=index+1<shown.Count;
  previousCard.Opacity=previousCard.IsEnabled?1:.45;nextCard.Opacity=nextCard.IsEnabled?1:.45;
 }
 void Heading(){
  category.Children.Clear();pageCounter=null;
  var title=Pair(T(tabTitle,width<1100?20:24,white,650),"",1);
  bool compact=width<1150;
  ((TextBlock)title.Children[0]).MaxWidth=Math.Max(146,width-2*margin-(compact?615:730));
  Put(title,I("\uE70D",13,muted),5,4,0,0,H.Left,V.Center);title.Margin=M(8,0,10,0);
  Put(category,Btn(title,FilterPanel,double.NaN,42,clear,10,"Разделы, тип игры и сортировка"),0,0,0,0,H.Left,V.Center);
  var right=Put(category,Row(),0,0,0,0,H.Right,V.Center);
  if(collection!=null||filter!=""||source!=""||searching)Put(right,Btn(Pair(I("\uE711",12,muted),"Сбросить",14,muted),()=>Go(page),117,36),0,0,13,0,H.Left,V.Center);
  if(!cinema&&page!=3&&page!=4){
   if(compact)Put(right,Keyed(Icon("\uE710","Добавить игру   Insert",AddGames,38,16,white,"#1CFFFFFF"),"add-game"),0,0,9);
   else Put(right,Keyed(Btn(Pair(I("\uE710",14,muted),"Добавить игру",14,white,600),AddGames,156,38,"#1CFFFFFF",11,"Добавить EXE или ярлык   Insert"),"add-game"),0,0,10);
   PickerButton(right);
  }
  if(shown.Count>1){
   var num=Put(right,Row(),0,0,17,0,H.Left,V.Center);
   pageCounter=Put(num,Display((index+1).ToString("00"),16,white,600));Put(num,Display("  /  "+shown.Count.ToString("00"),15,dim,500));
   var prev=Put(right,Icon("\uE76B","Предыдущая игра",()=>Move(-1),38,15,white,"#20FFFFFF"),0,0,9);
   var next=Put(right,Icon("\uE76C","Следующая игра",()=>Move(1),38,15,white,"#20FFFFFF"));
   previousCard=prev;nextCard=next;UpdateHeading();
  }
 }
 // Keep the text, buttons and effects in the visual tree while the carousel moves.
 sealed class SelectionInfo {
  internal StackPanel Platform,Actions;
  internal TextBlock Name,History;
  internal StackPanel[] Fields=new StackPanel[4];
  internal Button Play,Star;
  internal bool Small,Narrow;
  internal double Width;
  internal string Client,Action,Availability;
  internal bool? Favorite,Installed;
 }
 SelectionInfo infoView;
 SelectionInfo CreateSelectionInfo(){
  var ui=new SelectionInfo{Small=height<675,Narrow=width<1150,Width=width};
  summary.Children.Clear();
  var wrap=Put(summary,new StackPanel(),0,0,0,0,H.Left,V.Center);
  ui.Platform=Put(wrap,Row(),1,0,0,ui.Small?5:11);
  ui.Name=Put(wrap,TitleText("",28,true),-2,0,0,ui.Small?8:15,H.Left);
  var meta=Put(wrap,Row(),1,0,0,ui.Small?17:28);
  int[] glyphs={0xf02b,0xf017,0xf1da,0xf058};
  for(int n=0;n<glyphs.Length;n++){
   var field=Put(meta,Pair(Glyph(glyphs[n],16,dim),"",ui.Narrow?13:15,muted,500,9),0,0,ui.Narrow?18:26,0,H.Left,V.Center);
   ((TextBlock)field.Children[1]).MaxWidth=width*.205;
   ui.Fields[n]=field;
  }
  ui.Actions=Put(wrap,Row());
  ui.Play=Put(ui.Actions,Btn(null,()=>Launch(cur),156,48,accent,10),0,0,13);
  ui.Play.Background=live;ui.Play.Effect=LiveGlow(26,.33,7);
  ui.Star=Put(ui.Actions,Btn(null,()=>Star(cur),184,48,"#26FFFFFF",10),0,0,13);
  Put(ui.Actions,Btn(Pair(I("\uE712",18,white),"Действия",15,white,550,10),()=>{if(cur!=null)Details(cur);},151,48,"#26FFFFFF",10),0,0,13);
  foreach(Button b in ui.Actions.Children)b.BorderBrush=B(white);
  return ui;
 }
 static void SetInfoField(StackPanel field,string value){
  field.Visibility=string.IsNullOrEmpty(value)?Visibility.Collapsed:Visibility.Visible;
  ((TextBlock)field.Children[1]).Text=value??"";
 }
 void Info(){
  summary.Visibility=GridView||cur==null?Visibility.Hidden:Visibility.Visible;
  if(cur==null||GridView){summary.Children.Clear();infoView=null;return;}
  if(infoView==null||infoView.Width!=width||infoView.Small!=(height<675))infoView=CreateSelectionInfo();
  var ui=infoView;
  var g=cur;
  if(ui.Client!=g.Platform){
   ui.Platform.Children.Clear();ui.Client=g.Platform;
   Put(ui.Platform,Brand(g.Platform,white,20),0,0,9,0,H.Left,V.Center);
   Put(ui.Platform,T(g.Platform,15,white,550));
   ui.History=Put(ui.Platform,T("Из истории запусков",14,dim),16,0,0,0,H.Left,V.Center);
  }
  ui.History.Visibility=!g.Installed&&g.Platform=="Steam"&&width>1100?Visibility.Visible:Visibility.Collapsed;
  var title=ui.Name;
  if(title.Text!=g.Name){
   title.BeginAnimation(OpacityProperty,null);title.Opacity=1;title.RenderTransform=Transform.Identity;
   title.Text=g.Name;title.ToolTip=g.Name;
   double sz=Math.Min(48,Math.Max(28,width*.035)),limit=width*.65;
   title.FontSize=sz;title.MaxWidth=double.PositiveInfinity;title.Height=Math.Ceiling(sz*1.34);
   title.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   if(title.DesiredSize.Width>limit)title.FontSize=Math.Max(22,Math.Floor(sz*limit/title.DesiredSize.Width));
   title.MaxWidth=limit;
   if(actionFocus<0&&!searching&&!settingsOpen&&!sizing&&!rapid)Enter(title,4);
  }
  SetInfoField(ui.Fields[0],g.Tool?null:Primary(g));
  SetInfoField(ui.Fields[1],g.Minutes>0?g.Time.Trim():null);
  SetInfoField(ui.Fields[2],g.Recent>0?Library.Since(g.Recent):null);
  string status=g.State==PlayState.Check?g.Status:g.Installed?"Установлено":"Не установлено";
  if(ui.Availability!=status){
   ui.Availability=status;
   var field=ui.Fields[3];field.Children.RemoveAt(0);
   var symbol=Glyph(g.State==PlayState.Check?0xf06a:g.Installed?0xf058:0xf019,16,dim);
   symbol.Margin=M(0,0,9,0);field.Children.Insert(0,symbol);
   SetInfoField(field,status);
  }
  string action=ActionName(g);
  if(ui.Action!=action||ui.Installed!=g.Installed){
   ui.Action=action;ui.Installed=g.Installed;
   ui.Play.Width=g.Installed?156:200;
   var label=Pair(Glyph(g.Installed?0xf04b:0xf019,16,Contrast),action.ToUpperInvariant(),15,Contrast,700,12);
   ((Shape)label.Children[0]).Fill=onLive;
   ((TextBlock)label.Children[1]).Foreground=onLive;
   ui.Play.Content=label;
  }
  if(ui.Favorite!=g.E.Star){
   ui.Favorite=g.E.Star;
   var label=Pair(I(g.E.Star?"\uE735":"\uE734",18,g.E.Star?shadeAccent:white),g.E.Star?"В избранном":"В избранное",15,white,550,10);
   if(g.E.Star)((Shape)label.Children[0]).Fill=readable;
   ui.Star.Content=label;
  }
  int k=0;
  foreach(Button b in ui.Actions.Children)b.BorderThickness=new Thickness(actionFocus==k++?2:0);
 }
 void Catalog(bool reset,bool center=true){
  if(reset){lane.Children.Clear();tiles.Clear();anchor=0;track.BeginAnimation(TranslateTransform.XProperty,null);track.BeginAnimation(TranslateTransform.YProperty,null);track.X=track.Y=0;}
  if(reset||pageCounter==null)Heading();else UpdateHeading();
  Info();
  if(cur==null){
   var block=new StackPanel();var msg=T(find!=""||filter!=""||source!=""?"Ничего не найдено":page==1?"Вы ещё не добавили игры в избранное":"В разделе пока пусто",24,white,600);
   bool firstRun=page==0&&collection==null&&find==""&&filter==""&&source=="";
   if(firstRun)msg.Text="Добавьте первую игру";
   Put(block,msg,0,0,0,22,H.Center);Put(block,Btn(T(firstRun?"Добавить игру":"К библиотеке",16,Contrast,700),()=>{if(firstRun)AddGames();else Go(0);},182,46,accent),0,0,0,0,H.Center);
   lane.Children.Add(block);block.Width=width;Canvas.SetTop(block,52);return;
  }
  bool grid=GridView;
  int start=(int)anchor;double stride=cw+gap;
  if(grid){
   int row=index/slots;
   if(row<start)start=row;
   if(row>=start+lowerCount)start=row-lowerCount+1;
  }else if(center){
   start=Math.Max(0,Math.Min(shown.Count-slots,index-(slots-1)/2));
  }else if(index<start)start=index;else if(index>=start+slots)start=index-slots+1;
  anchor=Math.Max(0,start);
  int lo=Math.Max(0,grid?(start-1)*slots:start-2),hi=Math.Min(shown.Count,grid?(start+lowerCount+2)*slots:start+slots+3);
  foreach(var old in tiles.Keys.Where(x=>x<lo||x>=hi).ToList()){lane.Children.Remove(tiles[old].Card);tiles.Remove(old);}
  for(int j=lo;j<hi;j++){
   Tile t;bool created=!tiles.TryGetValue(j,out t);
   if(created){
    t=BuildCard(j);tiles.Add(j,t);lane.Children.Add(t.Card);Canvas.SetLeft(t.Card,margin+(grid?j%slots:j)*stride);
    Canvas.SetTop(t.Card,grid?24+j/slots*(ch+gap):42);
   }
   if(created||t.Selected!=(j==index))UpdateCard(t,j==index,created);
  }
  double dest=grid?-anchor*(ch+gap):-Math.Min(anchor*stride,Math.Max(0,shown.Count*stride-gap-width+2*margin));
  var prop=grid?TranslateTransform.YProperty:TranslateTransform.XProperty;
  double from=grid?track.Y:track.X;
  if(Math.Abs(dest-(double)track.GetAnimationBaseValue(prop))>.01){
   double step=grid?ch+gap:stride;
   double delta=Math.Min(2*step,Math.Abs(from-dest));
   if(Math.Abs(from-dest)>delta)from=dest+Math.Sign(from-dest)*delta;
   if(grid)track.Y=dest;else track.X=dest;
   track.BeginAnimation(prop,Motion&&!reset?Tween(from,dest,rapid?128:235):null);
  }
  if(!reset&&Motion){
   if(!settleCards.IsEnabled)RenderOptions.SetBitmapScalingMode(ribbon,BitmapScalingMode.Linear);
   settleCards.Stop();settleCards.Start();
  }
  if(reset&&Motion&&!searching&&!sizing)Enter(ribbon,10);
 }
 void UpdateCard(Tile t,bool active,bool created){
   t.Selected=active;Panel.SetZIndex(t.Card,active?2:0);
   double z=active?1.05:1,op=active?1:.87;
   double was=t.Zoom.ScaleX,alpha=t.Image.Opacity,oldY=t.Drift.Y,targetY=active?-8:0;
   t.Zoom.ScaleX=t.Zoom.ScaleY=z;t.Image.Opacity=op;t.Drift.Y=targetY;
   if(Motion&&!created){
    int span=rapid?135:210;
    t.Zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Tween(was,z,span));
    t.Zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Tween(was,z,span));
    t.Drift.BeginAnimation(TranslateTransform.YProperty,Tween(oldY,targetY,span));
    t.Image.BeginAnimation(OpacityProperty,Tween(alpha,op,230));
   }
   if(active){
    t.Edge.Background=live;t.Edge.Effect=LiveGlow(40,.38,18);
    ((TextBlock)((Border)t.Badge).Child).Foreground=readable;
   }else if(!created){
    var old=C(p.DynamicGameColor?shown[t.Index].accentColor:themeAccent);
    t.Edge.Background=new SolidColorBrush(old);t.Edge.Effect=Glow(old.ToString(),40,.38,18);
   }
   FadeElement(t.Edge,active?1:0,300,!created);
   FadeElement(t.Badge,active?1:0,210,!created);
   var game=shown[t.Index];
   ((TextBlock)((Border)t.Badge).Child).Text=game.State==PlayState.Check?"НУЖНА ПРОВЕРКА":game.E.Star?"ИЗБРАННОЕ":game.State==PlayState.Ready?"ГОТОВО К ЗАПУСКУ":"ДЛЯ УСТАНОВКИ";
 }
 static string Artwork(Game g){return File.Exists(g.E.Cover)?g.E.Cover:(g.Id=="steam:4233550"?g.Wide:null)??g.Banner??g.Wide??g.Art;}
 static ImageBrush PosterBrush(Game g,BitmapSource img){
   var brush=new ImageBrush(img){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center};
   if(g.Id=="steam:730"||g.Id=="steam:805550"||g.Id=="steam:3241660")brush.AlignmentX=AlignmentX.Right;
   if(g.Id=="steam:805550"&&g.E.Cover==null)brush.Viewbox=new Rect(.554,0,.446,1);if(g.Id=="steam:1030830"&&g.E.Cover==null)brush.Viewbox=new Rect(.16,0,.585,1);
   if(g.Platform=="Epic Games"&&g.E.Cover==null)brush.Viewbox=new Rect(.01,.266,.98,.50);
   return brush;
 }
 Tile BuildCard(int k){
  Game g=shown[k];var tile=new Tile{Index=k};
  var tr=tile.Drift;
  var box=tile.Card=new Grid{Width=cw,Height=ch,Cursor=Cursors.Hand,Background=B(clear),RenderTransformOrigin=new Point(.5,.5),RenderTransform=tr};
  var frame=Put(box,new Grid{RenderTransformOrigin=new Point(.5,.5),RenderTransform=tile.Zoom});
  var edge=tile.Edge=Put(frame,Box(accent,16),-2,-2,-2,-2);
  edge.IsHitTestVisible=false;
  var surface=tile.Image=Put(frame,new Grid{Width=cw,Height=ch,Background=B(card)});ClipTo(surface,14);
  LoadTile(tile,g,k);
  Put(surface,new Border{Background=Gradient(false,"#1007080A","0","#0107080A",".32","#5D07080A",".58","#E407080A",".93","#F307080A","1")});
  var caption=Put(box,new StackPanel(),16,0,15,13,H.Stretch,V.Bottom);
  var captionTitle=TitleText(g.Name,cw<260?15:17,false);
  captionTitle.MaxWidth=cw-32;
  var measured=new FormattedText(g.Name,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(heading,FontStyles.Normal,W.Medium,FontStretches.Normal),captionTitle.FontSize,B(white),VisualTreeHelper.GetDpi(this).PixelsPerDip);
  if(measured.Width>cw-33)captionTitle.FontSize=Math.Max(14,Math.Floor(captionTitle.FontSize*(cw-33)/measured.Width));
  if(measured.Width*captionTitle.FontSize/(cw<260?15:17)>cw-33&&ch>142){captionTitle.TextWrapping=TextWrapping.Wrap;captionTitle.MaxHeight=36;}
  Put(caption,captionTitle).ToolTip=g.Name;
  string status=!g.Installed?"Не установлено":p.ShowTime&&g.Minutes>0?(g.Minutes>=60?g.Minutes/60+" ч":g.Minutes+" мин"):"Установлено";
  Put(caption,T(status,13,"#E1E3E7",500),0,3);
  var badge=Put(box,Box("#DB0D0F14",12,T("",11,shadeAccent,650)),12,12,0,0,H.Left,V.Top);
  badge.Padding=M(10,5,10,5);tile.Badge=badge;
  box.MouseMove+=(s,e)=>{
   if(padCursorHidden)return;
   var loc=e.GetPosition(root);
   if(Math.Abs(loc.X-mouseAt.X)+Math.Abs(loc.Y-mouseAt.Y)<1||modal)return;mouseAt=loc;
   if(usingPad){usingPad=false;Footer();Heading();}
   PickIndex(k,false);
  };
  box.MouseLeftButtonUp+=(s,e)=>{PickIndex(k,false);if(GridView)Properties(g);e.Handled=true;};
  box.MouseRightButtonUp+=(s,e)=>{PickIndex(k,false);Details(g);e.Handled=true;};
  box.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2&&!GridView){PickIndex(k,false);Launch(g);e.Handled=true;}};
  return tile;
 }



 void Launch(Game g){
  if(g==null||pending!=null)return;
  Availability.Check(g);
  if(g.State==PlayState.Check){
   if(g.Platform=="Windows"){LocalEditor(g,null);return;}
   var id=g.Id;Refresh();var fresh=lib.Games.Find(x=>x.Id==id);
   if(fresh!=null){Properties(fresh);Note(fresh.Status);}else Note("Игра не найдена. Проверьте установку в клиенте");
   return;
  }
  var st=Sheet(g.Installed?"Запуск игры":"Установка через "+g.Platform);
  pending=g;
  var title=Put(st,TitleText(g.Name,22,true),1,0,0,14);title.TextWrapping=TextWrapping.Wrap;
  var desc=Put(st,T(g.Installed?"Подготовка к запуску  ·  "+g.Platform:g.Platform+" откроет установку игры. Подтвердите её в клиенте.",15,muted),1,0,0,21);desc.TextWrapping=TextWrapping.Wrap;
  progressBox=new Grid{Height=6};Put(st,Box("#20FFFFFF",4,progressBox),0,0,0,22);progress=Put(progressBox,Box(accent,4),0,0,0,0,H.Left);progress.Width=0;
  Put(st,Btn(T("Отменить",16,white,600),CloseSheet,double.NaN,45,hover,10));
  startAt=DateTime.UtcNow;
  launchTimer.Stop();launchTimer.Interval=TimeSpan.FromMilliseconds(20);launchTimer.Tick-=Advance;launchTimer.Tick+=Advance;launchTimer.Start();
 }
 void Advance(object sender,EventArgs e){
  if(pending==null){launchTimer.Stop();return;}
  double amount=Math.Min(1,Math.Max(0,(DateTime.UtcNow-startAt).TotalSeconds/2.5));
  progress.Width=amount*progressBox.ActualWidth;
  if(amount<1)return;
  var g=pending;CloseSheet();DispatchGame(g);
 }
 void Properties(Game g){
  var st=Sheet(g.Name,true);
  var title=Put(st,T(g.Platform+"   ·   "+(g.Installed?"Установлено":"Не установлено"),16,muted),2,0,0,12);
  if(g.State==PlayState.Check)Put(st,T(g.Status,14,shadeAccent,600),2,0,0,10);
  if(g.Minutes>0)Put(st,T("Время в игре    "+g.Time,16),2,0,0,10);
  Put(st,T("Последний запуск    "+Library.Since(g.Recent),15,muted),2,0,0,10);
  if(g.Size>0)Put(st,T("На диске    "+(g.Size/1073741824d).ToString("0.#")+" ГБ",15,muted),2,0,0,10);
  if(g.Folder!=null)Put(st,T(g.Folder,14,dim),2,0,0,13).TextWrapping=TextWrapping.Wrap;
  var row=Put(st,Row(),0,9,0,14);
  Put(row,Btn(T(ActionName(g).ToUpperInvariant(),15,Contrast,750),()=>{CloseSheet();Launch(g);},177,44,accent),0,0,9);
  Put(row,Btn(T(g.E.Star?"Из избранного":"В избранное",15,white,600),()=>{CloseSheet();Star(g);},196,44,hover));
  if(g.Platform=="Windows")Option(st,"Файл и параметры запуска",()=>LocalEditor(g,null),false,"\uE8B7");
  if(!g.Tool)Option(st,"Теги  ·  "+Primary(g),()=>EditTypes(g),false,"\uE8EC");
  Option(st,"Действия",()=>Details(g),false,"\uE712");
 }
 void MainMenu(){
  var st=Sheet("SHIFT");
  Option(st,"Добавить игру",()=>{CloseSheet();AddGames();},false,"\uE710");
  Keyed(Option(st,cinema?"Выйти из игрового режима":"Игровой режим   F10",ToggleMode,true,"\uE740"),"cinema");
  Keyed(Option(st,"Программы во время игры",SessionSettings,false,"\uE71C"),"session-menu");
  ImportOption(st);
  Option(st,"Обновить библиотеку",()=>{CloseSheet();Refresh();},false,"\uE72C");
  Option(st,"Разделы и фильтры",FilterPanel,false,"\uE71C");
  Option(st,"Настройки",Settings,false,"\uE713");
  Option(st,installedUpdate==null?"Обновления":"Перезапуск для обновления",()=>{settingsTab=3;Preferences();},false,"\uE72C");
  Option(st,full?"Оконный режим":"На весь экран",()=>{CloseSheet();Fullscreen();},false,"\uE740");
  Option(st,"Выйти",Close,false,"\uE8BB");
 }
 void FilterPanel(){
  var st=Sheet("Библиотека");
  Option(st,collection==null?"Во что сыграть?":"Изменить подборку",OpenPicker,collection!=null,"\uE8EC");
  foreach(int i in new[]{0,5,6,1,2,3,4}){
   if(i==4&&!lib.Games.Any(g=>g.E.Hidden))continue;
   Option(st,names[i]+"    "+lib.Games.Count(g=>Match(g,i)),()=>{CloseSheet();Go(i);},i==page&&collection==null);
  }
  if(collection!=null){Option(st,"Сбросить подборку",()=>{CloseSheet();Go(0);});return;}
  Put(st,T("Фильтры и порядок",14,dim,600),12,16,0,7);
  if(page!=3)Option(st,"Тип игры   ·   "+(filter==""?"Все":filter),Filters,filter!="","\uE71C");
  Option(st,"Платформа   ·   "+(source==""?"Все":source),Platforms,source!="","\uE774");
  if(page!=2)Option(st,sorts[p.Sort],SortMenu,false,"\uE8CB");
  if(source!=""||filter!=""||find!="")Option(st,"Сбросить фильтры",()=>{CloseSheet();Go(page);},false,"\uE711");
 }
 void SwitchTab(int delta){
  int i=Array.IndexOf(selectionTabs,page);
  Go(selectionTabs[(Math.Max(0,i)+delta+selectionTabs.Length)%selectionTabs.Length]);
 }
 static IEnumerable<Control> ControlsOf(DependencyObject node){
  if(node==null)yield break;
  int n=VisualTreeHelper.GetChildrenCount(node);
  for(int j=0;j<n;j++){
   var child=VisualTreeHelper.GetChild(node,j);var c=child as Control;
   if(c!=null&&(c is Button||c is Slider||c is TextBox)){if(c.Visibility==Visibility.Visible&&c.IsEnabled)yield return c;}
   else foreach(var sub in ControlsOf(child))yield return sub;
  }
 }
 void DialogStep(int d,bool across=false,bool tabbing=false){
  if(modalBody==null)return;
  var controls=ControlsOf(modalBody).ToList();if(controls.Count==0)return;
  Control focus=Keyboard.FocusedElement as Control;
  if(focus is Slider&&across&&!tabbing){var v=(Slider)focus;v.Value=Math.Min(v.Maximum,Math.Max(v.Minimum,v.Value+d*v.SmallChange));return;}
  int k=controls.IndexOf(focus);
  int j=k<0?(d>0?0:controls.Count-1):(k+d+controls.Count)%controls.Count;
  if(k>=0&&!across){
   Point center=focus.TranslatePoint(new Point(focus.ActualWidth/2,focus.ActualHeight/2),modalBody);
   double best=Double.PositiveInfinity;
   foreach(var target in controls){
    Point other=target.TranslatePoint(new Point(target.ActualWidth/2,target.ActualHeight/2),modalBody);
    double dy=(other.Y-center.Y)*d,dx=Math.Abs(other.X-center.X);
    if(dy<12)continue;double score=dy+dx*.17;
    if(score<best){j=controls.IndexOf(target);best=score;}
   }
  }
  controls[j].Focus();controls[j].BringIntoView();
 }
 void DialogSelect(){
  var b=Keyboard.FocusedElement as Button;
  if(b!=null&&b.IsDescendantOf(shade)){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;}
  DialogStep(1);
 }
 void Direction(int d,bool vertical){
  if(notesOpen){if(vertical)ScrollNotes(d,false);return;}
  if(modal){DialogStep(d,!vertical);return;}
  if(GridView){
   if(vertical&&(index<0||index/slots+d<0||(index/slots+d)*slots>=shown.Count))return;
   Move(d*(vertical?slots:1));return;
  }
  if(vertical){actionFocus=d>0?Math.Max(0,actionFocus):-1;Info();return;}
  if(actionFocus>=0){actionFocus=(actionFocus+d+3)%3;Info();}else Move(d);
 }
 void Keys(object sender,KeyEventArgs e){
  RestorePointer();
  if(usingPad){usingPad=false;Footer();Heading();}
  Key key=e.Key;
  if((key==Key.F10||key==Key.System&&e.SystemKey==Key.F10)&&Keyboard.Modifiers==ModifierKeys.None){if(!e.IsRepeat)ScreenShortcut();e.Handled=true;return;}
  if(key==Key.F11||key==Key.System&&e.SystemKey==Key.Enter){if(!e.IsRepeat)Fullscreen();e.Handled=true;return;}
  if(key==Key.Escape){Cancel();e.Handled=true;return;}
  if(notesOpen){
   if(key==Key.Enter||key==Key.Space){if(!e.IsRepeat)CloseSheet();}
   else if(key==Key.Up||key==Key.Down||key==Key.PageUp||key==Key.PageDown)
    ScrollNotes(key==Key.Up||key==Key.PageUp?-1:1,key==Key.PageUp||key==Key.PageDown);
   else if(key==Key.Home)notesView.ScrollToTop();
   else if(key==Key.End)notesView.ScrollToEnd();
   else if(key==Key.System)return;
   e.Handled=true;return;
  }
  if(modal){
   if(pickerOpen&&key==Key.R){if(!e.IsRepeat)NextPick();e.Handled=true;return;}
   if(Keyboard.FocusedElement is TextBox&&(key==Key.Left||key==Key.Right||key==Key.Enter))return;
   if(key==Key.Down||key==Key.Up||key==Key.Left||key==Key.Right){Direction(key==Key.Left||key==Key.Up?-1:1,key==Key.Up||key==Key.Down);e.Handled=true;}
   if(key==Key.Enter){if(!e.IsRepeat)DialogSelect();e.Handled=true;}
   if(key==Key.Tab){DialogStep(Keyboard.Modifiers==ModifierKeys.Shift?-1:1,true,true);e.Handled=true;}
   return;
  }
  if(search.IsKeyboardFocused){
   if(key==Key.Enter||key==Key.Down){Focus();Keyboard.ClearFocus();e.Handled=true;}
   return;
  }
  if(key==Key.Left||key==Key.Right||key==Key.Up||key==Key.Down)Direction(key==Key.Left||key==Key.Up?-1:1,key==Key.Up||key==Key.Down);
  else if(key==Key.Enter){if(!e.IsRepeat)Confirm();}
  else if(key==Key.OemQuestion||key==Key.Divide||key==Key.OemPeriod&&Keyboard.Modifiers==ModifierKeys.Shift||key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control)Search(true);
  else if(key==Key.Tab)SwitchTab(Keyboard.Modifiers==ModifierKeys.Shift?-1:1);
  else if(key==Key.F5)Refresh();
  else if(key==Key.Insert)AddGames();
  else if(key==Key.F1||key==Key.Apps)MainMenu();
  else if(key==Key.Home)PickIndex(0,true);
  else if(key==Key.End)PickIndex(shown.Count-1,true);
  else if(key==Key.PageDown||key==Key.PageUp)Move((key==Key.PageDown?1:-1)*slots*lowerCount);
  else if(key==Key.R){if(!e.IsRepeat)OpenPicker();}
  else if(key==Key.F&&Keyboard.Modifiers==ModifierKeys.None){if(!e.IsRepeat)Star(cur);}
  else if(key==Key.X)FilterPanel();
  else return;
  e.Handled=true;
 }
 void PadKeyboard(){
  var st=Sheet("Найти игру");typing=Input(st,find);
  var keys=Put(st,new WrapPanel(),0,4,0,10);bool ru=false;
  Action redraw=null;
  redraw=()=>{
   keys.Children.Clear();
   foreach(char letter in (ru?"АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ":"ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")){
    char x=letter;
    Put(keys,Btn(T(x.ToString(),16),()=>{typing.Text+=x;},39,35,hover),0,0,4,4);
   }
  };redraw();
  var row=Put(st,Row(),0,0,0,12);
  Put(row,Btn(T("EN / RU"),()=>{ru=!ru;redraw();},110,38,hover),0,0,8);
  Put(row,Btn(T("Пробел"),()=>{typing.Text+=" ";},125,38,hover),0,0,8);
  Put(row,Btn(T("Стереть"),()=>{if(typing.Text.Length>0)typing.Text=typing.Text.Substring(0,typing.Text.Length-1);},130,38,hover));
  Option(st,"Показать игры",()=>{string text=typing.Text;CloseSheet();search.Text=text;Keyboard.ClearFocus();},true);
 }
 void Command(int key){
  switch(key){
   case 1:case 2:case 4:case 8:Direction(key==1||key==4?-1:1,key==1||key==2);return;
   case 8192:case 32:Cancel();return;
   case 4096:Confirm();return;
  }
  if(pickerOpen&&(key==16384||key==64)){NextPick();return;}
  if(modal)return;
  if(key==64)OpenPicker();
  if(key==128&&cur!=null)Details(cur);
  if(key==16)MainMenu();if(key==256||key==512)SwitchTab(key==256?-1:1);
  if(key==32768)Search(true);if(key==16384)FilterPanel();
 }


 StackPanel Sheet(string title,bool gameTitle=false){
  ClearControllerView();DismissPicker();toast.Visibility=Visibility.Collapsed;
  shade.Visibility=Visibility.Visible;
  var wrap=new StackPanel();var box=Box(panel,18,wrap);
  box.HorizontalAlignment=H.Center;box.VerticalAlignment=V.Center;box.Width=454;box.Padding=new Thickness(23);
  var titlebar=Put(wrap,new Grid(),0,0,0,17);
  Put(titlebar,gameTitle?TitleText(title,18,true):T(title,21,white,700),3,0,46,0,H.Stretch,V.Center);
  Put(titlebar,Icon("\uE711","Закрыть",CloseSheet,32,12),0,0,0,0,H.Right,V.Center);
  var st=new StackPanel();modalBody=st;typing=null;var sc=Put(wrap,new ScrollViewer{Content=st,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=Math.Max(250,Math.Min(490,ActualHeight-220))});
  DarkScrollbar(sc);shade.Child=box;Enter(box,9);Keyboard.ClearFocus();box.Focusable=true;box.Focus();Footer();return st;
 }
 Button Option(StackPanel st,string label,Action fn,bool active=false,string symbol=null){
  var line=Pair(I(symbol??(active?"\uE73E":"\uE76C"),14,active?accent:dim),label,14,active?accent:white,550,13);line.Margin=M(13);
  var btn=Put(st,Btn(line,fn,double.NaN,41,active?Tint:clear),0,0,0,2);btn.HorizontalContentAlignment=H.Left;return btn;
 }
 void SortMenu(){
  var st=Sheet("Сортировка");
  for(int j=0;j<sorts.Length;j++){int i=j;Option(st,sorts[i],()=>{p.Sort=i;CloseSheet();Save();Render();},p.Sort==i);}
 }
 void Filters(){
  var st=Sheet("Тип игры");
  var games=lib.Games.Where(g=>Match(g,page)&&(source==""||g.Platform==source)&&HasName(g)).ToArray();
  var values=HighlightTags.Concat(games.SelectMany(Types).OrderBy(x=>x)).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
  if(games.Any(g=>Types(g).Length==0))values.Add("Без типа");
  values.Insert(0,"");
  foreach(string type in values){
   string x=type;int n=games.Count(g=>MatchesTag(g,x));
   Option(st,(x==""?"Все типы":x)+"   ·   "+n,()=>{filter=x;CloseSheet();Render();},string.Equals(filter,x,StringComparison.CurrentCultureIgnoreCase));
  }
 }
 TextBox Input(StackPanel panel,string s){
  var tb=new TextBox{Text=s,FontSize=15,FontFamily=medium,Background=Brushes.Transparent,VerticalContentAlignment=V.Center,Foreground=B(white),CaretBrush=B(white),BorderThickness=new Thickness(0),Padding=M(10,9,10,9),MaxLength=80};
  var box=Put(panel,Box("#FF0B0D12",10,tb),0,0,0,10);
  box.BorderThickness=new Thickness(1.25);
  tb.GotKeyboardFocus+=delegate{box.BorderBrush=readable;};
  tb.LostKeyboardFocus+=delegate{box.BorderBrush=Brushes.Transparent;};
  return tb;
 }
 void Details(Game g){
  var st=Sheet(g.Name,true);Option(st,ActionName(g),()=>{CloseSheet();Launch(g);},false,g.Installed?"\uE768":"\uE896");Option(st,"Свойства",()=>Properties(g),false,"\uE946");
  Option(st,g.E.Star?"Убрать из избранного":"В избранное",()=>{CloseSheet();Star(g);},g.E.Star,"\uE735");
  Put(st,T(g.Platform+"   ·   "+Library.Since(g.Recent),14,muted),5,0,0,12);
  if(g.Platform=="Windows")Option(st,"Файл и параметры запуска",()=>LocalEditor(g,null),false,"\uE8B7");
  if(!g.Tool&&Types(g).Length>0)Option(st,"Похожие игры",()=>Similar(g),false,"\uE71C");
  if(!g.Tool)Option(st,"Изменить теги",()=>EditTypes(g),false,"\uE8EC");
  Option(st,"Переименовать",()=>{
   var sheet=Sheet("Название");var tb=Input(sheet,g.Name);tb.Focus();tb.SelectAll();
   Action apply=()=>{if(tb.Text.Trim()==""){Note("Введите название");return;}g.Name=g.E.Name=tb.Text.Trim();CloseSheet();Save();Render();};
   tb.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)apply();};Option(sheet,"Сохранить",apply,true);
  },false,"\uE70F");
  Option(st,"Выбрать обложку",()=>{
   var d=new OpenFileDialog{Filter="Изображения|*.jpg;*.jpeg;*.png;*.bmp"};
   if(d.ShowDialog(this)!=true)return;
   ClearImages();if(Img(d.FileName,420)==null){Note("Не удалось прочитать изображение");return;}
   g.E.Cover=d.FileName;GamePalette.Set(g);CloseSheet();Save();Render();
  },false,"\uEB9F");
  if(g.E.Cover!=null)Option(st,"Сбросить обложку",()=>{g.E.Cover=null;GamePalette.Set(g);CloseSheet();Save();Render();});
  if(Directory.Exists(g.Folder))Option(st,"Открыть папку",()=>{CloseSheet();try{Process.Start(new ProcessStartInfo(g.Folder){UseShellExecute=true});}catch{Note("Папка недоступна");}},false,"\uE8B7");
  Option(st,g.E.Hidden?"Вернуть в библиотеку":"Скрыть из библиотеки",()=>{g.E.Hidden=!g.E.Hidden;CloseSheet();Save();if(page==4&&!lib.Games.Any(a=>a.E.Hidden))Go(0);else Render();},false,"\uED1A");
  if(g.Platform=="Windows")Option(st,"Убрать из списка",()=>{
   var confirm=Sheet("Убрать игру из SHIFT?");
   Put(confirm,T(g.Name,16,white,650),1,0,0,10);
   Put(confirm,T("Файлы на диске останутся на месте.",14,muted),1,0,0,20);
   EditorButtons(confirm,"Убрать из библиотеки",()=>{lib.Games.Remove(g);p.Items.Remove(g.E);CloseSheet();Go(0);Save();});
  },false,"\uE74D");
 }
 static void StyleSlider(Slider slider){
   slider.Template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'><Grid Background='Transparent'><Border CornerRadius='3' Height='5' Background='#39404B'/><Track x:Name='PART_Track' Height='22' IsDirectionReversed='False'>
   <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='5' CornerRadius='3' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
   <Track.Thumb><Thumb Width='19'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='#F5F7FA' Width='18' Height='18'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate>");
 }
 void Settings(){settingsTab=0;Preferences();}
 void ResizeSheet(){
  var view=modalBody==null?null:modalBody.Parent as ScrollViewer;
  if(view==null||!modal)return;
  var box=shade.Child as Border;
  view.MaxHeight=box!=null&&box.Width>=590?Math.Max(160,Math.Min(604,height-175)):Math.Max(160,Math.Min(490,height-180));
 }
 void FocusControl(string id){
  if(modalBody==null)return;
  modalBody.UpdateLayout();
  var target=ControlsOf(modalBody).FirstOrDefault(c=>c.Uid==id);
  if(target!=null){target.Focus();target.BringIntoView();}
 }
 void ApplyPrefs(bool reopen=true){
  var view=modalBody==null?null:modalBody.Parent as ScrollViewer;
  var offset=view==null?0:view.VerticalOffset;
  int focused=modalBody==null?-1:ControlsOf(modalBody).ToList().IndexOf(Keyboard.FocusedElement as Control);
  Save();LayoutAll();
  if(!reopen)return;
  Preferences();modalBody.UpdateLayout();
  var items=ControlsOf(modalBody).ToList();
  if(focused>=0&&focused<items.Count)items[focused].Focus();
  ((ScrollViewer)modalBody.Parent).ScrollToVerticalOffset(offset);
 }
 void PickColor(){
  using(var dlg=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.ColorTranslator.FromHtml(accent)}){
   if(dlg.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
   p.Custom=String.Format("#{0:X2}{1:X2}{2:X2}",dlg.Color.R,dlg.Color.G,dlg.Color.B);
   ApplyPrefs();
  }
 }
 void Preferences(){
  settingsOpen=true;ApplyPalette();
  var st=Sheet("Настройки");
  var window=(Border)shade.Child;window.Width=620;window.Padding=new Thickness(25);
  var viewer=(ScrollViewer)st.Parent;
  viewer.MaxHeight=Math.Max(290,Math.Min(604,ActualHeight-175));
  var tabsLine=Put(st,Row(),0,0,0,19);
  for(int n=0;n<4;n++){
   int i=n;bool on=i==settingsTab;
   Put(tabsLine,Keyed(Btn(T(i==0?"Внешний вид":i==1?"Библиотека":i==2?"Геймпад":"Обновления",15,on?white:dim,on?650:500),()=>{
    settingsTab=i;Preferences();modalBody.UpdateLayout();
    if(usingPad||InputManager.Current.MostRecentInputDevice is KeyboardDevice)
     ControlsOf(modalBody).First(c=>c.Uid=="settings"+i).Focus();
   },132,42,on?Tint:clear),"settings"+i),0,0,6);
  }
  if(settingsTab==3){UpdateSettings(st);return;}
  if(settingsTab==2){ControllerSettings(st);return;}
  if(settingsTab==0){
   Put(st,T("Тема",16,white,600),1,0,0,9);
   var themeGrid=new UniformGrid{Columns=3};
   Put(st,themeGrid,0,0,0,6);
   for(int n=0;n<themes.Length;n++){
    int i=n;bool on=p.Custom==null&&i==p.Preset;
    var chip=Box(colors[i],9);chip.Width=chip.Height=16;
    var button=Btn(Pair(chip,themes[i],14,on?white:muted,on?650:500,8),()=>{p.Preset=i;p.Custom=null;ApplyPrefs();},double.NaN,42,on?Tint:hover);
    Put(themeGrid,button,0,0,7,7);
    if(on){button.BorderThickness=new Thickness(1.5);button.BorderBrush=B(accent);}
   }
   var custom=Put(st,new Grid(),1,0,6,15);
   Put(custom,T("Свой цвет",15,muted,500),0,0,0,0,H.Left,V.Center);
   var swatch=Box(accent,6);swatch.Width=26;swatch.Height=19;
   Put(custom,Btn(Pair(swatch,accent,15,white,600,10),PickColor,165,38,hover),0,0,0,0,H.Right,V.Center);
   var blur=Put(st,new Grid(),1,0,8,2);
   Put(blur,T("Размытие фона",15,muted),0,0,0,0,H.Left,V.Center);
   var value=Put(blur,T(p.Blur+" px",15,white,600),0,0,0,0,H.Right,V.Center);
   var slider=Put(st,new Slider{SmallChange=1,Minimum=0,Maximum=40,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=p.Blur,Foreground=B(accent),Height=32,Cursor=Cursors.Hand},0,4,8,6);
   StyleSlider(slider);
   slider.ValueChanged+=delegate{p.Blur=(int)slider.Value;value.Text=p.Blur+" px";if(bgBlur!=null)bgBlur.Radius=p.Blur;};
   slider.LostMouseCapture+=delegate{Save();};
   Put(st,T("Размер карточек",15,muted),1,2,0,9);
   var sizes=Put(st,Row(),0,0,0,11);
   for(int n=0;n<3;n++){int i=n;Put(sizes,Btn(T(new[]{"Компактный","Стандарт","Крупный"}[i],15,p.Scale==i?shadeAccent:muted,600),()=>{p.Scale=i;ApplyPrefs();},174,38,p.Scale==i?Tint:hover),0,0,8);}
   Toggle(st,"Цвет акцента под выбранную игру",p.DynamicGameColor,()=>p.DynamicGameColor=!p.DynamicGameColor);
   Toggle(st,"Плавные анимации",p.Motion,()=>p.Motion=!p.Motion);
   Put(st,Btn(T("Сбросить настройки по умолчанию",15,white,600),()=>{
    p.Preset=0;p.Custom=null;p.DynamicGameColor=true;p.Motion=true;p.Scale=1;p.Blur=28;p.ShowTime=true;p.GridMode=false;p.Minimize=true;p.Economy=true;p.Sort=5;Rebuild();ApplyPrefs();
   },double.NaN,43,hover),0,15,7);
  }else{
   var views=Put(st,Row(),0,0,0,10);
   for(int n=0;n<2;n++){bool grid=n==1;Put(views,Btn(T(grid?"Сетка":"Карусель",16,p.GridMode==grid?shadeAccent:white,650),()=>{p.GridMode=grid;ApplyPrefs();},265,40,p.GridMode==grid?Tint:hover),0,0,8);}
   Toggle(st,"Показывать время на обложках",p.ShowTime,()=>p.ShowTime=!p.ShowTime);
   Toggle(st,"Сворачивать после запуска",p.Minimize,()=>{p.Minimize=!p.Minimize;if(!p.Minimize)p.Economy=false;});
   Toggle(st,"Экономить ресурсы во время игры",p.Economy,()=>{p.Economy=!p.Economy;if(p.Economy)p.Minimize=true;});
   Option(st,"Сортировка   ·   "+sorts[p.Sort],SortMenu,false,"\uE8CB");
   Option(st,cinema?"Выйти из игрового режима":"Игровой режим   F10",ToggleMode,false,"\uE740");
   Keyed(Option(st,"Программы во время игры",SessionSettings,false,"\uE71C"),"session");
   ImportOption(st);
   Option(st,"Добавить игру с компьютера",()=>{CloseSheet();AddGames();},false,"\uE710");
   Option(st,"Обновить библиотеку",()=>{CloseSheet();Refresh();},false,"\uE72C");
   Option(st,"Управление разделами и фильтрами",FilterPanel,false,"\uE71C");
   Option(st,full?"Оконный режим":"На весь экран",()=>{CloseSheet();Fullscreen();},false,"\uE740");
   var info=Put(st,T("SHIFT "+VersionLabel(ReleaseInfo.RunningVersion)+"     •     Управление",16,white,650),9,15,0,7);
   var help=Put(st,T("Стрелки выбирают игру. Enter запускает её. F добавляет в избранное. R открывает подбор и меняет рекомендацию. Insert добавляет игру. X открывает фильтры, / — поиск. F1 или Start открывает меню. EXE и ярлыки можно перетаскивать в окно. Для запуска игр Steam и Epic Games нужны соответствующие клиенты.",14,dim),9,0,12);
   help.TextWrapping=TextWrapping.Wrap;help.LineHeight=21;
   Option(st,"Шрифты и лицензии",Notices,false,"\uE946");
   Option(st,"Выйти из SHIFT",Close,false,"\uE8BB");
  }
 }
 void Toggle(StackPanel st,string label,bool state,Action flip){
  var line=new Grid();
  Put(line,T(label,15,muted,500),2,0,56,0,H.Left,V.Center);
  var knob=Box(state?Contrast:white,9);knob.Width=knob.Height=16;knob.HorizontalAlignment=state?H.Right:H.Left;knob.Margin=new Thickness(4);
  var trackbar=Put(line,Box(state?accent:"#444959",14,knob),0,0,5,0,H.Right,V.Center);trackbar.Width=45;trackbar.Height=24;
  var b=Put(st,Btn(line,()=>{flip();ApplyPrefs();},double.NaN,39),0,0,6);b.HorizontalContentAlignment=H.Stretch;
 }

 static ControlTemplate slimBar=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'><Grid Background='Transparent' Width='12'><Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'><Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Background='#70ABB6C7' CornerRadius='3' Width='5' MinHeight='18'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb><Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate>");
 void DarkScrollbar(ScrollViewer view){
  var style=new Style(typeof(ScrollBar));
  style.Setters.Add(new Setter(Control.TemplateProperty,slimBar));
  style.Setters.Add(new Setter(FrameworkElement.WidthProperty,12d));
  view.Resources.Add(typeof(ScrollBar),style);
 }


 void Refresh(){
  var selected=cur==null?p.Selection:cur.Id;
  ClearImages();lib.Scan();cur=null;p.Selection=selected;
  Render();Note(lib.Issue??"Библиотека обновлена");
  if(!testing&&p.XboxSync)SyncXbox(false);
 }
 public Shift(bool preview=false){
  testing=preview;InitArtwork();InitUpdates();InitStores();InitSessions();InitBigScreenInput();
  if(p.Controller==null)p.Controller=new ControllerOptions();
  p.Controller.Normalize();
  if(!p.Minimize)p.Economy=false;
  if(!testing){lib.Scan();ContentRendered+=delegate{FirstRunNotes();};}
  if(!p.Updated){p.Updated=true;if(p.Sort==0)p.Sort=5;p.Selection=null;}Frame();Render();if(lib.Issue!=null)Note(lib.Issue);
 }

 [STAThread] static void Main(){
  try{var app=new Application();app.Run(new Shift());}
  catch(Exception e){MessageBox.Show(e.Message,"Shift");}
 }
}
