using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Shift {
    // All queue and cache changes happen on the window dispatcher. Only decoding runs off it.
    sealed class ArtworkRequest {
        public string Key,Path;
        public int Width,Priority,Generation;
        public bool Icon;
        public Func<bool> Wanted;
        public Action<BitmapSource> Paint;
        public Game Palette;
    }
    readonly List<ArtworkRequest> artworkQueue=new List<ArtworkRequest>();
    readonly HashSet<string> loadingImages=new HashSet<string>();
    int decoders,generation;
    bool pumpScheduled,artClosed;
    readonly DispatcherTimer sceneDelay=new DispatcherTimer(DispatcherPriority.Background);
    readonly DispatcherTimer warmDelay=new DispatcherTimer(DispatcherPriority.Background);
    readonly DispatcherTimer settleCards=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(270)};
    void SettleCards(){
        settleCards.Stop();rapid=false;
        ribbon.ClearValue(RenderOptions.BitmapScalingModeProperty);
    }
    long lastMove;
    bool rapid;
    int sceneTicket;
    int HeroPixels(){
        double pixels=width*VisualTreeHelper.GetDpi(this).DpiScaleX;
        return GridView&&p.Blur>10?640:pixels<=1450?1440:pixels<=1920?1920:2160;
    }
    static string ImageKey(string path,int pixels,bool icon){return (icon?"icon:":"art:")+pixels+"|"+path;}
    static string LocalCover(string url,System.Threading.CancellationToken cancel){
        if(!Library.TrustedImage(url))return url;
        string key;
        using(var input=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(url)))key=ReleaseInfo.Hash(input);
        var dir=Path.Combine(Library.Home,"EpicCovers");Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,key+".img");
        if(File.Exists(path))return path;
        string temp=path+"."+Guid.NewGuid().ToString("N");
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                ReleaseInfo.Fetch(url,output,8*1024*1024,cancel,true);
            cancel.ThrowIfCancellationRequested();
            if(!File.Exists(path))try{File.Move(temp,path);}catch(IOException){if(!File.Exists(path))throw;}
            return path;
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    System.Threading.CancellationTokenSource coverCancel=new System.Threading.CancellationTokenSource();
    static BitmapSource Decode(string file,int pixels,bool icon){
        if(string.IsNullOrEmpty(file))return null;
        try{
            BitmapSource img;
            if(icon){
                using(var i=System.Drawing.Icon.ExtractAssociatedIcon(file)){
                    if(i==null)return null;
                    img=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(i.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                }
            }else{
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    var b=new BitmapImage();
                    b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;
                    b.DecodePixelWidth=pixels;b.StreamSource=stream;b.EndInit();
                    img=b;
                }
            }
            img.Freeze();return img;
        }catch(Exception){return null;}
    }
    BitmapSource Img(string file,int w,bool ico=false){
        if(string.IsNullOrEmpty(file))return null;
        var k=ImageKey(file,w,ico);
        BitmapSource img;
        if(images.TryGetValue(k,out img)){Touch(k);return img;}
        img=Decode(file,w,ico);
        if(img!=null)CacheImage(k,img);
        return img;
    }
    void RequestArt(string path,int pixels,int priority,Func<bool> wanted,Action<BitmapSource> paint,
                    bool icon=false,Game palette=null){
        if(artClosed||sleeping)return;
        if(string.IsNullOrEmpty(path)){paint(null);return;}
        string key=ImageKey(path,pixels,icon);
        BitmapSource hit;
        if(images.TryGetValue(key,out hit)){
            Touch(key);paint(hit);return;
        }
        var task=new ArtworkRequest{Key=key,Path=path,Width=pixels,Priority=priority,
            Generation=generation,Wanted=wanted,Paint=paint,Palette=palette,Icon=icon};
        artworkQueue.Add(task);
        if(pumpScheduled)return;
        pumpScheduled=true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(PumpArt));
    }
    void PumpArt(){
        pumpScheduled=false;
        if(artClosed)return;
        artworkQueue.RemoveAll(r=>r.Generation!=generation||!r.Wanted());
        while(decoders<2){
            var request=artworkQueue.Where(r=>!loadingImages.Contains(r.Key)).OrderBy(r=>r.Priority).FirstOrDefault();
            if(request==null)return;
            loadingImages.Add(request.Key);
            decoders++;
            DecodeArt(request);
        }
    }
    async void DecodeArt(ArtworkRequest job){
        var game=job.Palette;
        var copy=game==null||!game.PendingPalette?null:
            new Game{Id=game.Id,Name=game.Name,Wide=game.Wide,Banner=game.Banner,Poster=game.Poster,E=new Entry{Cover=game.E.Cover}};
        BitmapSource result=null;
        try{
            var cancel=coverCancel.Token;
            result=await Task.Run(()=>{
                var path=LocalCover(job.Path,cancel);
                cancel.ThrowIfCancellationRequested();
                if(copy!=null&&copy.Wide==job.Path)copy.Wide=path;
                var decoded=Decode(path,job.Width,job.Icon);
                if(copy!=null)GamePalette.Set(copy);
                return decoded;
            });
        }catch(Exception){copy=null;}
        decoders--;loadingImages.Remove(job.Key);
        if(artClosed)return;
        if(generation==job.Generation){
            var pending=artworkQueue.Where(r=>r.Key==job.Key&&r.Generation==job.Generation).ToArray();
            artworkQueue.RemoveAll(r=>r.Key==job.Key&&r.Generation==job.Generation);
            if(result!=null&&!images.ContainsKey(job.Key))CacheImage(job.Key,result);
            if(copy!=null&&game.PendingPalette&&copy.E.Cover==game.E.Cover){
                game.accentColor=copy.accentColor;
                game.accentSecondary=copy.accentSecondary;
                game.PendingPalette=false;
                if(cur==game)ApplyPalette();
            }
            foreach(var r in pending)if(r.Wanted())r.Paint(result);
        }
        PumpArt();
    }
    void InitArtwork(){
        settleCards.Tick+=delegate{SettleCards();};
        sceneDelay.Tick+=delegate{sceneDelay.Stop();LoadScene(false);};
        warmDelay.Interval=TimeSpan.FromMilliseconds(240);
        warmDelay.Tick+=delegate{
            warmDelay.Stop();
            if(!Motion||modal||GridView)return;
            int ticket=sceneTicket;
            foreach(int i in new[]{index+1,index-1}){
                if(i<0||i>=shown.Count)continue;
                var neighbor=shown[i];
                RequestArt(HeroFile(neighbor),HeroPixels(),4,()=>ticket==sceneTicket,ignore=>{},false,neighbor);
            }
        };
        Closed+=delegate{settleCards.Stop();coverCancel.Cancel();artClosed=true;sceneDelay.Stop();warmDelay.Stop();artworkQueue.Clear();};
    }
    static string HeroFile(Game g){return g==null?null:g.Banner??g.Wide??g.Art;}
    void ShowScene(bool force=false){
        ApplyPalette();
        if(cur==scene&&!force)return;
        scene=cur;sceneTicket++;
        sceneDelay.Stop();warmDelay.Stop();
        if(cur!=null&&!force&&Motion&&rapid&&sky.Children.Count!=0){
            sceneDelay.Interval=TimeSpan.FromMilliseconds(usingPad?Math.Max(165,options.Repeat+45):150);sceneDelay.Start();
        }else LoadScene(force);
    }
    void LoadScene(bool force){
        var selected=cur;
        int ticket=sceneTicket;
        RequestArt(HeroFile(selected),HeroPixels(),0,()=>ticket==sceneTicket,
            img=>{if(ticket==sceneTicket){PaintScene(img,force);warmDelay.Start();}},false,selected);
    }
    void LoadTile(Tile tile,Game game,int position){
        var surface=tile.Image;
        Func<bool> wanted=()=>tile.Card.Parent==lane;
        var path=Artwork(game);
        var tone=Color.FromRgb((byte)(80+game.Name[0]%60),(byte)(47+game.Name.Length*5%60),79);
        surface.Background=Fade(tone.ToString(),back,.8,1);
        RequestArt(path,CardPixels(),position==index?0:Math.Abs(position-index)<=slots?1:2,wanted,img=>{
            if(img!=null){
                surface.Background=PosterBrush(game,img);
                return;
            }
            RequestArt(game.Icon,64,2,wanted,icon=>{
                if(icon!=null)Put(surface,new Image{Source=icon,Width=44},0,0,0,26,H.Center,V.Center);
                else Put(surface,T(game.Name.Substring(0,1).ToUpper(),ch*.45,"#65FFFFFF",900),0,0,0,18,H.Center,V.Center);
            },true);
        },false,game);
    }
    // Preserve the main backdrop when a crossfade gets interrupted mid-frame.
    void Cross(Grid group,Grid layer,bool force){
        if(group.Children.Count==2){
            var newer=group.Children[1];
            group.Children.RemoveAt(newer.Opacity>=.5?0:1);
        }
        if(group.Children.Count!=0)group.Children[0].BeginAnimation(OpacityProperty,null);
        group.Children.Add(layer);
        if(group.Children.Count<2)return;
        if(force||!Motion){group.Children.RemoveAt(0);return;}
        var show=Tween(0,1,rapid?200:315);
        show.Completed+=delegate{if(group.Children.Count==2&&group.Children[1]==layer)group.Children.RemoveAt(0);};
        layer.BeginAnimation(OpacityProperty,show);
        if(group==feature&&!rapid){
            var zoom=new ScaleTransform();
            layer.RenderTransform=zoom;layer.RenderTransformOrigin=new Point(.8,.5);
            zoom.BeginAnimation(ScaleTransform.ScaleXProperty,Tween(1.025,1,460));
            zoom.BeginAnimation(ScaleTransform.ScaleYProperty,Tween(1.025,1,460));
        }
    }
}
