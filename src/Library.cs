using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using System.Diagnostics;
using Microsoft.Win32;

public class Entry {
 public string Id,Name,File,Cover,Types,Arguments;
 public bool Star,Hidden;
 public long Last;
}
public class Prefs {
 public List<Entry> Items=new List<Entry>();
 public bool Minimize=true,List,ShowTools=true;
 public bool DynamicGameColor=true,AutoUpdate=true;
 public ControllerOptions Controller=new ControllerOptions();
 public bool Motion=true,Updated,GridMode; public int Preset,Scale=1,Blur=28; public string Custom; public bool ShowTime=true; public int Sort,Color; public bool Portrait;
 public List<StoreTitle> XboxLibrary=new List<StoreTitle>(),EpicLibrary=new List<StoreTitle>();
 public bool XboxSync,Economy=true;
 public string RemotePlay;
 public int SessionMode;
 public bool AutoApps{get{return SessionMode==0;}}
 public List<string> KeepApps=new List<string>();
 public List<string> CloseApps=new List<string>();
 public string Selection,LastVersion; public List<string> Extra=new List<string>();
}
public class Game {
 public string Id,Name,Platform,Target,Folder,Poster,Wide,Banner,Icon,Logo;
 // Seed the color immediately. Decode local art only when queued by the gallery.
 string primaryColor,secondaryColor;
 public bool PendingPalette;
 public string accentColor{get{if(primaryColor==null)GamePalette.Set(this,false);return primaryColor;}set{primaryColor=value;}}
 public string accentSecondary{get{if(secondaryColor==null)GamePalette.Set(this,false);return secondaryColor;}set{secondaryColor=value;}}
 public PlayState State;
 public string Manifest,Status;
 public bool Tool; public bool Installed=true; public string Genres="";
 public long Last,Size,Minutes;
 public Entry E;
 public long Recent { get {return Math.Max(Last,E.Last);} }
 public string Time { get {
  if(Minutes==0)return "";
  return (Minutes>=60 ? (Minutes/60)+" ч " : "")+(Minutes%60==0 ? "" : Minutes%60+" мин");
 }}
 public string Art {get {return File.Exists(E.Cover)? E.Cover:Poster;}}
}
public partial class Library {
 public Prefs P=new Prefs();
 public List<Game> Games=new List<Game>();
 public static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ShiftLauncher");
 public static string Config=Path.Combine(Home,"library.xml");
 public string Issue;
 public static long Now {get{return (long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;}}
 public static string Since(long n) {
  if(n<=0||n>253402214399L) return "Ещё не запускалась";
  var d=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(n).ToLocalTime();
  return (d.Date==DateTime.Today?"Сегодня":d.Date==DateTime.Today.AddDays(-1)?"Вчера":d.ToString("dd.MM.yyyy"))+" в "+d.ToString("HH:mm");
 }
 public bool HadProfile { get; private set; }
 bool preserveBackup,readOnly;
 string profileIssue;
 static readonly XmlSerializer serializer=new XmlSerializer(typeof(Prefs));
 static Prefs ReadProfile(string path){
  using(var f=File.OpenRead(path)){
   var data=serializer.Deserialize(f) as Prefs;
   if(data==null)throw new InvalidDataException();
   data.KeepApps=(data.KeepApps??new List<string>()).Where(x=>!string.IsNullOrEmpty(x)&&x.IndexOfAny(Path.GetInvalidPathChars())<0).ToList();
   if(data.SessionMode<0||data.SessionMode>2)data.SessionMode=2;
   data.CloseApps=(data.CloseApps??new List<string>()).Where(file=>!string.IsNullOrEmpty(file)&&file.IndexOfAny(Path.GetInvalidPathChars())<0).ToList();
   data.EpicLibrary=data.EpicLibrary??new List<StoreTitle>();
   data.XboxLibrary=data.XboxLibrary??new List<StoreTitle>();
   data.Items=(data.Items??new List<Entry>()).Where(e=>e!=null&&!string.IsNullOrWhiteSpace(e.Id)).ToList();
   data.Extra=(data.Extra??new List<string>()).Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
   if(data.Controller==null)data.Controller=new ControllerOptions();
   data.Controller.Normalize();
   if(data.Sort<0||data.Sort>5)data.Sort=5;
   if(data.Preset<0||data.Preset>5)data.Preset=0;
   if(data.Scale<0||data.Scale>2)data.Scale=1;
   data.Blur=Math.Max(0,Math.Min(40,data.Blur));
   if(!Regex.IsMatch(data.Custom??"",@"\A#[0-9a-fA-F]{6}\z"))data.Custom=null;
   foreach(var item in data.Items)if(item.Last<0||item.Last>253402214399L)item.Last=0;
   return data;
  }
 }
 public Library(){
  string backup=Config+".bak";
  if(!File.Exists(Config)&&!File.Exists(backup))return;
  try{P=ReadProfile(Config);HadProfile=true;return;}
  catch(Exception e){
   // Never replace a locked or inaccessible profile with an empty library.
   if(!(e is InvalidOperationException||e is InvalidDataException||e is FileNotFoundException)){
    readOnly=true;Issue=profileIssue="Профиль недоступен. Изменения не будут сохранены";return;
   }
  }
  preserveBackup=true;
  try{
   P=ReadProfile(backup);HadProfile=true;
   profileIssue="Библиотека восстановлена из резервной копии";
  }catch{
   profileIssue="Не удалось прочитать библиотеку. Исходные файлы сохранены";
   if(File.Exists(backup))readOnly=true;
  }
  if(File.Exists(Config))try{
   File.Copy(Config,Config+"."+Guid.NewGuid().ToString("N")+".damaged");
  }catch{readOnly=true;}
  Issue=profileIssue;
 }
 public bool Save(){
  if(readOnly)return false;
  string temp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   Directory.CreateDirectory(Home);
   using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    serializer.Serialize(f,P);f.Flush(true);
   }
   if(File.Exists(Config))File.Replace(temp,Config,preserveBackup?null:Config+".bak");
   else File.Move(temp,Config);
   preserveBackup=false;
   return true;
  }catch{return false;}
  finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
 }
 static string Val(string s,string k){
  return Regex.Match(s,"\""+k+"\"\\s*\"([^\"]*)\"",RegexOptions.IgnoreCase).Groups[1].Value;
 }
 static long Num(string s,string k){long n;long.TryParse(Val(s,k),out n);return Math.Max(n,0);}
 static string[] Paths(string dir,string pattern, bool recursive=false){
  try{return Directory.GetFiles(dir,pattern,recursive?SearchOption.AllDirectories:SearchOption.TopDirectoryOnly);}catch{return new string[0];}
 }
 static string Pick(string[] paths, params string[] names){
  foreach(var name in names)foreach(var path in paths)if(Path.GetFileName(path).Equals(name,StringComparison.OrdinalIgnoreCase))return path;
  return null;
 }
 void Put(Game g){
  if(Games.Any(a=>a.Id==g.Id))return;
  if(g.Platform=="Epic Games"){
   var app=EpicKey(g.Target);
   if(Games.Any(x=>x.Platform==g.Platform&&string.Equals(EpicKey(x.Target),app,StringComparison.OrdinalIgnoreCase)))return;
   var prior=P.Items.FirstOrDefault(e=>e.Id!=null&&e.Id.StartsWith("epic:",StringComparison.OrdinalIgnoreCase)
      &&string.Equals(EpicKey(e.Id.Substring(5)),app,StringComparison.OrdinalIgnoreCase));
   if(prior!=null)g.Id=prior.Id;
  }
  g.E=P.Items.FirstOrDefault(e=>e.Id==g.Id);
  if(g.E==null){g.E=new Entry{Id=g.Id};P.Items.Add(g.E);}
  if(!String.IsNullOrWhiteSpace(g.E.Name))g.Name=g.E.Name;
  if(g.E.Types==null){
   switch(g.Id){
    case "steam:322170":g.E.Types="Платформеры|Аркады|Ритм-игры";break;
    case "steam:252490":g.E.Types="Выживание|Песочницы|Шутеры";break;
    case "steam:570":g.E.Types="Соревновательные|MOBA";break;
    case "steam:105600":g.E.Types="Песочницы|Выживание|Кооперативные";break;
    case "steam:4000":g.E.Types="Песочницы|Кооперативные";break;
    case "steam:578080":g.E.Types="Соревновательные|Шутеры|Королевская битва";break;
    case "steam:244210":case "steam:805550":g.E.Types="Гонки|Симуляторы|Соревновательные";break;
    case "steam:3241660":g.E.Types="Кооперативные|Хорроры";break;
    case "steam:668580":case "steam:243470":case "steam:731040":case "steam:391540":case "steam:362890":case "steam:1659040":g.E.Types="Сюжетные|Приключения";break;
    case "steam:730":g.E.Types="Соревновательные|Шутеры";break;
    case "steam:1030830":g.E.Types="Сюжетные|Экшен";break;
    case "steam:412220":g.E.Types="Кооперативные|Платформеры";break;
    case "steam:2827200":g.E.Types="Кооперативные|Хорроры";break;
    case "steam:4233550":g.E.Types="Казуальные";break;
    default:g.E.Types=g.Name.ToLowerInvariant()=="fortnite"?"Соревновательные|Шутеры|Королевская битва":g.Genres;break;
   }
  }
  Availability.Check(g);
  GamePalette.Set(g,false);
  Games.Add(g);
 }
 public Game Add(string path,bool restore=true){
  path=Path.GetFullPath(path);
  var key="local:"+path.ToLowerInvariant();
  var g=Games.Find(x=>x.Id==key);
  if(g!=null){if(restore)g.E.Hidden=false;return g;}
  g=new Game{Id=key,Installed=File.Exists(path),Target=path,Name=Path.GetFileNameWithoutExtension(path),Icon=path,Platform="Windows",Folder=Path.GetDirectoryName(path)};
  Put(g);g.E.File=path;if(restore)g.E.Hidden=false;return g;
 }
 void Steam(){
  var root=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
  if(string.IsNullOrEmpty(root))root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
  if(!Directory.Exists(root))return;
  root=Path.GetFullPath(root);
  var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase){root};
  var vdf=Path.Combine(root,"steamapps","libraryfolders.vdf");
  if(File.Exists(vdf))foreach(Match m in Regex.Matches(File.ReadAllText(vdf),@"""path""\s*""([^""]+)""")) dirs.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
  var stats=new Dictionary<string,string>();
  try{
   var cfg=Directory.GetDirectories(Path.Combine(root,"userdata")).Select(d=>Path.Combine(d,"config","localconfig.vdf")).Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
   if(cfg!=null){
    var data=File.ReadAllText(cfg);
    foreach(Match m in Regex.Matches(data,@"""(\d+)""\s*\{([^{}]{0,2500})")){
     var body=m.Groups[2].Value;
     if(body.Contains("\"Playtime\"")||body.Contains("\"LastPlayed\""))stats[m.Groups[1].Value]=body;
    }
   }
  }catch{}
  foreach(var d in dirs)foreach(var f in Paths(Path.Combine(d,"steamapps"),"appmanifest_*.acf"))try{
   var s=File.ReadAllText(f);var id=Val(s,"appid");var name=Val(s,"name");
   if(!Regex.IsMatch(id,@"^\d+$")||id=="228980"||id=="1070560"||name=="")continue;
   if(string.IsNullOrWhiteSpace(name))continue;
   var folder=Path.Combine(d,"steamapps","common",Val(s,"installdir"));
   if(!Directory.Exists(folder)||(Num(s,"StateFlags")&4)==0)continue;
   var pics=Paths(Path.Combine(root,"appcache","librarycache",id),"*.*",true);
   var art=Pick(pics,"library_600x900.jpg","library_capsule.jpg","library_600x900.png","library_capsule.png","library_header.jpg","header.jpg");
   string stat; if(!stats.TryGetValue(id,out stat))stat="";
   Put(new Game{Id="steam:"+id,Name=name,Platform="Steam",Target="steam://rungameid/"+id,Folder=folder,Manifest=f,Size=Num(s,"SizeOnDisk"),Last=Math.Max(Num(s,"LastPlayed"),Num(stat,"LastPlayed")),Minutes=Num(stat,"Playtime"),Poster=art,Wide=Pick(pics,"library_header.jpg","header.jpg","header.png"),Logo=Pick(pics,"logo.png"),Banner=Pick(pics,"library_hero.jpg","library_hero.png","library_header.jpg","header.jpg"),Tool=id=="1905180"||id=="629520"||id=="431960"});
  }catch{}
  History(root,stats);
 }
 static Dictionary<string,string> ReadCommon(byte[] bytes,int offset,int size,string[] keys){
  var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  int end=Math.Min(bytes.Length,offset+size);
  var scopes=new List<string>();
  while(offset<end){
   int type=bytes[offset++];
   if(type==8){if(scopes.Count==0)break;if(scopes.Last()=="common")break;scopes.RemoveAt(scopes.Count-1);continue;}
   int i=BitConverter.ToInt32(bytes,offset);offset+=4;
   if(i<0||i>=keys.Length)break;
   var k=keys[i];
   if(type==0){scopes.Add(k);continue;}
   string val="";
   if(type==1){
    int stop=Array.IndexOf(bytes,(byte)0,offset,end-offset);if(stop<0)break;
    val=System.Text.Encoding.UTF8.GetString(bytes,offset,stop-offset);offset=stop+1;
   }else if(type==2){val=BitConverter.ToUInt32(bytes,offset).ToString();offset+=4;}
   else if(type==7||type==10)offset+=8;
   else if(type==3||type==4||type==6)offset+=4;else break;
   if(scopes.Count==2&&scopes[1]=="common")result[k]=val;
   if(scopes.Count==3&&scopes[2]=="store_tags")result["tag"+k]=val;
  }
  return result;
 }
 static string Genre(Dictionary<string,string> meta){
  var genres=new List<string>();
  var known=new Dictionary<string,string>{{"3878","Соревновательные"},{"1742","Сюжетные"},{"1685","Кооперативные"},{"3843","Кооперативные"},{"21","Приключения"},{"1667","Хорроры"},{"9","Стратегии"},{"1663","Шутеры"},{"19","Экшен"},{"597","Казуальные"},{"122","RPG"},{"599","Симуляторы"},{"1662","Выживание"},{"1625","Платформеры"},{"3810","Песочницы"},{"699","Гонки"},{"701","Спорт"},{"1695","Открытый мир"},{"1100689","Королевская битва"}};  foreach(var pair in meta.Where(k=>k.Key.StartsWith("tag"))){string tag;
   if(known.TryGetValue(pair.Value,out tag)&&!genres.Contains(tag))genres.Add(tag);}
  string[] priority={"Соревновательные","Сюжетные","Кооперативные","Хорроры","Гонки","Шутеры","Выживание","Песочницы","Стратегии","Симуляторы","Платформеры","RPG"};
  return string.Join("|",priority.Intersect(genres).Concat(genres).Distinct().Take(4));
 }
 void History(string root,Dictionary<string,string> stats){
  foreach(string file in Paths(Path.Combine(root,"appcache","appinfo"),"appinfo_*.vdf"))try{
   var raw=File.ReadAllBytes(file);
   if(raw.Length<44||BitConverter.ToInt32(raw,0)!=0x0756442a)continue;
   int count=BitConverter.ToInt32(raw,16),table=BitConverter.ToInt32(raw,20),kl=BitConverter.ToInt32(raw,28);
   if(table!=count*80||table<0||kl<1||44L+table+kl>raw.Length)continue;
   string[] keys=System.Text.Encoding.UTF8.GetString(raw,44+table,kl).Split('\0');
   for(int n=0;n<count;n++)try{
    int pos=44+n*80;string id=BitConverter.ToUInt32(raw,pos).ToString();
    string s;if(!stats.TryGetValue(id,out s)||Games.Any(g=>g.Id=="steam:"+id))continue;
    int offset=64+table+kl+BitConverter.ToInt32(raw,pos+4);
    var meta=ReadCommon(raw,offset,BitConverter.ToInt32(raw,pos+8),keys);
    string name,type;
    if(!meta.TryGetValue("name",out name)||String.IsNullOrWhiteSpace(name)||!meta.TryGetValue("type",out type))continue;
    if(!type.Equals("game",StringComparison.OrdinalIgnoreCase)&&!type.Equals("demo",StringComparison.OrdinalIgnoreCase))continue;
    if(meta.ContainsKey("oslist")&&!meta["oslist"].ToLowerInvariant().Contains("windows"))continue;
    if(Num(s,"LastPlayed")==0&&Num(s,"Playtime")==0)continue;
    var pics=Paths(Path.Combine(root,"appcache","librarycache",id),"*.*",true);
    var x=new Game{Id="steam:"+id,Name=name.Trim(),Platform="Steam",Target="steam://install/"+id,Installed=false,Last=Num(s,"LastPlayed"),Minutes=Num(s,"Playtime"),Genres=Genre(meta),
     Poster=Pick(pics,"library_600x900.jpg","library_capsule.jpg","library_capsule.png","library_600x900.png"),Wide=Pick(pics,"library_header.jpg","header.jpg","header.png"),Banner=Pick(pics,"library_hero.jpg"),Logo=Pick(pics,"logo.png")};
    Put(x);
   }catch{}
  }catch{}
 }

 void Epic(){
  foreach(var dir in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory})
  foreach(var file in Paths(Environment.GetFolderPath(dir),"*.url"))try{
   var lines=File.ReadAllLines(file);
   string url=lines.FirstOrDefault(l=>l.StartsWith("URL=com.epicgames.launcher://apps/",StringComparison.OrdinalIgnoreCase));
   if(url==null)continue;
   url=url.Substring(4).Trim();
   if(!Regex.IsMatch(url,@"^com\.epicgames\.launcher://apps/[a-zA-Z0-9._:%-]+\?action=launch(&silent=true)?$",RegexOptions.IgnoreCase))continue;
   var icon=(lines.FirstOrDefault(l=>l.StartsWith("IconFile=",StringComparison.OrdinalIgnoreCase))??"IconFile=").Substring(9).Trim('"');
   var folder=File.Exists(icon)?Path.GetDirectoryName(icon):null;
   var splash=folder==null?null:Path.GetFullPath(Path.Combine(folder,@"..\..\Content\Splash\Splash.bmp"));
   Put(new Game{Id="epic:"+url,Target=url,Installed=File.Exists(icon),Name=Path.GetFileNameWithoutExtension(file),Platform="Epic Games",Icon=icon,Folder=folder,Poster=File.Exists(splash)?splash:null});
  }catch{}
 }
 static string ReadField(Dictionary<string,object> record,string key){
  object v;return record.TryGetValue(key,out v)?Convert.ToString(v)??"":"";
 }
 void EpicMetadata(){
  var shared=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
  var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  foreach(var dir in new[]{Path.Combine(shared,@"Epic\EpicGamesLauncher\Data\Manifests"),Path.Combine(local,@"Epic Games\Launcher\Data\Manifests"),Path.Combine(local,@"EpicGamesLauncher\Saved\Manifests")})
  foreach(var path in Paths(dir,"*.item"))try{
   var raw=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
   string install=ReadField(raw,"InstallLocation"),name=ReadField(raw,"DisplayName"),app=ReadField(raw,"AppName"),ns=ReadField(raw,"CatalogNamespace"),cid=ReadField(raw,"CatalogItemId"),file=ReadField(raw,"LaunchExecutable");
   if(string.IsNullOrWhiteSpace(name)||app==""||file==""||!Directory.Exists(install)||ReadField(raw,"bIsIncompleteInstall").Equals("True",StringComparison.OrdinalIgnoreCase))continue;
   string exe=Path.Combine(install,file);if(!File.Exists(exe))continue;
   string id=ns!=""&&cid!=""?ns+":"+cid+":"+app:app;
   if(!Regex.IsMatch(id,@"^[A-Za-z0-9._:-]+$"))continue;
   if(Games.Any(g=>g.Platform=="Epic Games"&&(g.Name.Equals(name,StringComparison.OrdinalIgnoreCase)||g.Target.EndsWith(":"+app+"?action=launch",StringComparison.OrdinalIgnoreCase))))continue;
   string url="com.epicgames.launcher://apps/"+id+"?action=launch";
   long size;long.TryParse(ReadField(raw,"InstallSize"),out size);
   var splash=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(exe),@"..\..\Content\Splash\Splash.bmp"));
   Put(new Game{Id="epic:"+url,Target=url,Name=name,Platform="Epic Games",Icon=exe,Folder=install,Poster=File.Exists(splash)?splash:null,Size=size});
  }catch{}
 }


 public void Scan(){
  Issue=profileIssue;profileIssue=null;Games.Clear();try{Steam();}catch{Issue="Не удалось обновить библиотеку Steam";}
  try{EpicMetadata();Epic();}catch{Issue="Не удалось обновить установленные игры Epic Games";}
  MergeStores();
  foreach(var e in P.Items.ToArray())if(!string.IsNullOrEmpty(e.File)&&e.Id=="local:"+e.File.ToLowerInvariant()&&Local(e.File)){
   try{Add(e.File,false);}catch(ArgumentException){Issue="Проверьте путь к локальной игре";}catch(IOException){Issue="Не удалось прочитать путь к игре";}catch(NotSupportedException){Issue="Недопустимый путь к игре";}
  }
 }
 public static bool Local(string f){return !string.IsNullOrWhiteSpace(f)&&(f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase));}
 public static ProcessStartInfo Start(Game g){
  if(g.Platform=="Xbox")return XboxStart(g.Target);
  var info=new ProcessStartInfo(g.Target){UseShellExecute=true};
  if(g.Platform=="Windows"){
   if(!Local(g.Target)||!File.Exists(g.Target))throw new FileNotFoundException();
   if(g.Target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
    info.WorkingDirectory=g.Folder;
    info.Arguments=g.E.Arguments??"";
   }
  }
  return info;
 }
}









// The image sample is discarded after the two accent values have been chosen.
internal static class GamePalette {
 static void Pair(Game game,string first,string second){game.accentColor=first;game.accentSecondary=second;}
 static string Hue(double degrees,double saturation,double value){
  double sector=(degrees+360)%360/60d;
  double chroma=value*saturation;
  double x=chroma*(1-Math.Abs(sector%2-1)),baseValue=value-chroma;
  double r=0,g=0,b=0;
  switch((int)sector){
   case 0:r=chroma;g=x;break;
   case 1:r=x;g=chroma;break;
   case 2:g=chroma;b=x;break;
   case 3:g=x;b=chroma;break;
   case 4:b=chroma;r=x;break;
   default:b=x;r=chroma;break;
  }
  return string.Format("#{0:X2}{1:X2}{2:X2}",(int)Math.Round(255*(r+baseValue)),(int)Math.Round(255*(g+baseValue)),(int)Math.Round(255*(b+baseValue)));
 }
 static void Sample(string path,double[] scores,double[] saturation,double[] brightness,double[] tilt){
  if(!File.Exists(path))return;
  try{
   var img=new System.Windows.Media.Imaging.BitmapImage();
   img.BeginInit();img.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
   img.DecodePixelWidth=40;img.UriSource=new Uri(path,UriKind.Absolute);img.EndInit();
   if(img.PixelHeight>320)return;
   var pixels=new System.Windows.Media.Imaging.FormatConvertedBitmap(img,System.Windows.Media.PixelFormats.Bgra32,null,0);
   int stride=pixels.PixelWidth*4;byte[] data=new byte[stride*pixels.PixelHeight];pixels.CopyPixels(data,stride,0);
   for(int i=0;i<data.Length;i+=4){
    int r=data[i+2],g=data[i+1],b=data[i];
    int max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),range=max-min;
    if(data[i+3]<175||max<52||range<24)continue;
    double h=max==r?(double)(g-b)/range:max==g?2d+(double)(b-r)/range:4d+(double)(r-g)/range;
    int bin=((int)Math.Round(h*6)+36)%36;
    double weight=range*(.3+range/255d);
    for(int n=-1;n<=1;n++){
     int k=(bin+n+36)%36;
     double w=weight*(n==0?1:.35);
     scores[k]+=w;
     saturation[k]+=w*range/max;
     brightness[k]+=w*max/255d;
     // Keep the angular offset continuous around red (360 and 0 degrees).
     double diff=(h*60-k*10+540)%360-180;
     tilt[k]+=diff*w;
    }
   }
  }catch(IOException){}catch(NotSupportedException){}catch(ArgumentException){}catch(Exception){}
 }
 public static void Set(Game game,bool analyze=true){
  game.PendingPalette=false;
  switch(game.Id){
   case "steam:730":Pair(game,"#FF6B00","#FFB142");return;
   case "steam:1030830":Pair(game,"#D92B2B","#E8955E");return;
   case "steam:412220":Pair(game,"#22C55E","#FACC15");return;
   case "steam:4233550":Pair(game,"#F97316","#E94E42");return;
   case "steam:2827200":Pair(game,"#90B6FA","#6069C5");return;
   case "steam:361420":Pair(game,"#4BE3DE","#FF7A68");return;
   case "steam:805550":Pair(game,"#567DFF","#D1ED3D");return;
   case "steam:3241660":Pair(game,"#D3EF57","#FC5F74");return;
  }
  if(game.Id.IndexOf("Fortnite?",StringComparison.OrdinalIgnoreCase)>=0||game.Name.Equals("Fortnite",StringComparison.OrdinalIgnoreCase)){
   Pair(game,"#38BDF8","#A855F7");return;
  }
  double[] scores=new double[36],saturation=new double[36],brightness=new double[36],tilt=new double[36];
  game.PendingPalette=!analyze;
  if(analyze)Sample(File.Exists(game.E.Cover)?game.E.Cover:game.Wide??game.Banner??game.Poster,scores,saturation,brightness,tilt);
  int first=Array.IndexOf(scores,scores.Max());
  if(scores[first]==0){
   int seed=11;foreach(char ch in game.Id)seed=(seed*31+ch)%359;
   Pair(game,Hue(seed,.73,.96),Hue(seed+54,.77,.94));return;
  }
  int other=-1;
  for(int n=0;n<scores.Length;n++){
   int distance=Math.Abs(first-n);distance=Math.Min(distance,36-distance);
   if(distance<5||scores[n]<scores[first]*.075)continue;
   if(other<0||scores[n]>scores[other])other=n;
  }
  int second=other<0?first:other;
  double mainHue=10*first+tilt[first]/scores[first];
  double otherHue=other<0?mainHue+53:10*second+tilt[second]/scores[second];
  Pair(game,Hue(mainHue,.53+.4*saturation[first]/scores[first],.81+.19*brightness[first]/scores[first]),
            Hue(otherHue,.48+.44*saturation[second]/scores[second],.78+.22*brightness[second]/scores[second]));
 }
}
