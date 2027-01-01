using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using Microsoft.Win32;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Shift {
    static readonly string[] HighlightTags={"Сюжетные","Соревновательные"};

    void AddGames(){LocalEditor(null,null);}
    void Import(string[] files){
        var input=files.Where(f=>File.Exists(f)&&Library.Local(f)).Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(input.Length==0){Note("Выберите игру в формате EXE или ярлык LNK");return;}
        if(input.Length>1){BatchEditor(input);return;}
        var match=lib.Games.Find(g=>g.Platform=="Windows"&&string.Equals(g.Target,input[0],StringComparison.OrdinalIgnoreCase));
        LocalEditor(match,input[0]);
    }

    // Work on a private tag list. Cancel never changes the game or the saved tag catalog.
    Func<bool> TagEditor(StackPanel host,List<string> selected,double maxHeight){
        var all=HighlightTags.Concat(basic).Concat(p.Extra).Concat(selected)
            .Concat(lib.Games.SelectMany(Types)).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
        var chips=new WrapPanel();
        var sc=Put(host,new ScrollViewer{Content=chips,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=maxHeight,Focusable=false},0,0,0,10);
        DarkScrollbar(sc);
        var buttons=new Dictionary<string,Button>(StringComparer.CurrentCultureIgnoreCase);
        Action recolor=()=>{
            foreach(var pair in buttons){
                int pos=selected.FindIndex(t=>t.Equals(pair.Key,StringComparison.CurrentCultureIgnoreCase));
                var label=(TextBlock)pair.Value.Content;
                label.Text=(pos<0?"":(pos+1)+"  ")+pair.Key;
                label.Foreground=B(pos<0?white:Contrast);
                pair.Value.Background=B(pos<0?"#16FFFFFF":accent);
            }
        };
        Action<string> addChip=tag=>{
            var label=T(tag,13.5,white,600);
            label.Margin=M(11,0,11,0);
            label.MaxWidth=280;
            var button=Btn(label,()=>{
                if(selected.RemoveAll(t=>t.Equals(tag,StringComparison.CurrentCultureIgnoreCase))==0)selected.Add(tag);
                recolor();
            },double.NaN,34,"#16FFFFFF",10,tag);
            buttons[tag]=Put(chips,Keyed(button,"edit:"+tag),0,0,7,7);
        };
        foreach(string t in all)addChip(t);
        recolor();
        var row=Put(host,new Grid(),0,0,0,14);
        var field=Put(row,new StackPanel(),0,0,136,0);
        var input=Input(field,"");
        input.Uid="tag-input";input.MaxLength=24;
        var hint=Put(row,T("Свой тег",14,dim),12,0,140,10,H.Stretch,V.Center);
        hint.IsHitTestVisible=false;
        Func<bool> commit=()=>{
            var value=input.Text.Replace("|","").Trim();
            if(value.Length==0)return true;
            if(new[]{"Без типа","Все типы",PlayFilter.Untagged}.Contains(value,StringComparer.CurrentCultureIgnoreCase)){
                Note("Выберите другое название тега");return false;
            }
            var tag=buttons.Keys.FirstOrDefault(t=>t.Equals(value,StringComparison.CurrentCultureIgnoreCase))??value;
            if(!buttons.ContainsKey(tag))addChip(tag);
            if(!selected.Contains(tag,StringComparer.CurrentCultureIgnoreCase))selected.Add(tag);
            recolor();input.Clear();
            sc.UpdateLayout();buttons[tag].BringIntoView();
            return true;
        };
        var plus=Put(row,Keyed(Btn(Pair(I("\uE710",12,white),"Добавить",14),()=>commit(),126,39,"#19FFFFFF"),"tag-add"),0,0,0,10,H.Right,V.Top);
        Action enable=()=>{
            plus.IsEnabled=input.Text.Replace("|","").Trim().Length>0;
            plus.Opacity=plus.IsEnabled?1:.45;
            hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        };
        input.TextChanged+=delegate{enable();};enable();
        input.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){commit();e.Handled=true;}};
        return commit;
    }
    void RememberTags(IEnumerable<string> tags){
        p.Extra=p.Extra.Concat(tags.Except(basic,StringComparer.CurrentCultureIgnoreCase))
            .Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    void EditTypes(Game g){
        var st=EditorSheet("Теги игры");
        var selected=Types(g).ToList();
        Put(st,T(g.Name,17,white,700),1,0,0,5);
        Put(st,T("Первый выбранный тег будет основным",14,muted),1,0,0,16);
        var commit=TagEditor(st,selected,230);
        EditorButtons(st,"Сохранить",()=>{
            if(!commit())return;
            g.E.Types=string.Join("|",selected);RememberTags(selected);
            CloseSheet();Save();Render();
        });
    }
    StackPanel EditorSheet(string title){
        var st=Sheet(title);
        var sheet=(Border)shade.Child;sheet.Width=592;sheet.Padding=new Thickness(25);
        var view=(ScrollViewer)st.Parent;
        view.MaxHeight=Math.Max(290,Math.Min(620,height-170));
        return st;
    }
    Button EditorButtons(StackPanel host,string label,Action save){
        var row=Put(host,new Grid());
        Put(row,Btn(T("Отмена",15,white,600),CloseSheet,130,44,"#17FFFFFF"),0,0,0,0,H.Left);
        return Put(row,Keyed(Btn(T(label,15,Contrast,700),save,222,44,accent),"commit"),0,0,0,0,H.Right);
    }
    void LocalEditor(Game editing,string path){
        var st=EditorSheet(editing==null?"Добавить игру":"Локальная игра");
        if(editing==null&&path==null)ImportOption(st);
        var selected=editing==null?new List<string>():Types(editing).ToList();
        string file=path??(editing==null?null:editing.Target);
        string cover=editing==null?null:editing.E.Cover;
        var fileLine=Put(st,new Grid(),0,0,0,15);
        var label=Put(fileLine,T("",14,muted),0,0,147,0,H.Stretch,V.Center);
        var artRow=Put(st,new Grid{Height=91},0,0,0,18);
        var preview=new Grid{Width=158,Height=91,Background=B(back)};
        ClipTo(preview,11);
        var inputs=Put(artRow,new StackPanel(),175,0,0,0);
        Put(inputs,T("Название игры",14,muted,600),0,1,0,6);
        var name=Input(inputs,editing==null?(file==null?"":Path.GetFileNameWithoutExtension(file)):editing.Name);
        name.Uid="game-name";name.MaxLength=128;
        Action redraw=null;
        var clearCover=Put(artRow,Icon("\uE711","Убрать обложку",()=>{cover=null;redraw();},24,11,white,"#C20B0D11"),128,6,0,0,H.Left,V.Top);
        redraw=()=>{
            label.Text=file??"Исполняемый файл (.exe) или ярлык (.lnk)";
            label.ToolTip=file;
            preview.Children.Clear();
            clearCover.Visibility=cover==null?Visibility.Collapsed:Visibility.Visible;
            var img=Img(cover,480);
            if(img!=null)preview.Background=new ImageBrush(img){Stretch=Stretch.UniformToFill};
            else {
                preview.Background=Fade(Tint,"#FF0B0D12",.75,1);
                var icon=Img(file,48,true);
                if(icon!=null)Put(preview,new Image{Source=icon,Width=34,Height=34},0,0,0,24,H.Center,V.Center);
                else Put(preview,Glyph(0xf11b,35,shadeAccent),0,0,0,23,H.Center,V.Center);
            }
            var text=T(cover==null?"Выбрать обложку":"Сменить обложку",12,white,600);
            text.HorizontalAlignment=H.Center;
            Put(preview,Box("#AA090A0E",0,text),0,0,0,0,H.Stretch,V.Bottom).Height=27;
        };
        var chooseArt=Keyed(Btn(preview,()=>{
            var pick=new OpenFileDialog{Title="Обложка игры",Filter="Изображения|*.jpg;*.jpeg;*.png;*.bmp"};
            if(pick.ShowDialog(this)!=true)return;
            ClearImages();
            if(Img(pick.FileName,480)==null){Note("Не удалось открыть изображение");return;}
            cover=pick.FileName;redraw();
        },158,91),"cover");
        Put(artRow,chooseArt,0,0,0,0,H.Left,V.Top);
        Panel.SetZIndex(clearCover,1);

        var args=Put(st,new Grid(),0,0,0,9);
        Put(args,T("Параметры запуска",14,muted,600),0,0,0,10,H.Left,V.Center);
        var argBox=Put(args,new StackPanel(),165);
        var arguments=Input(argBox,editing==null?"":editing.E.Arguments??"");
        arguments.Uid="arguments";arguments.MaxLength=1024;
        var optional=Put(args,T("Необязательно",14,dim),177,0,12,10,H.Stretch,V.Center);
        optional.IsHitTestVisible=false;
        arguments.TextChanged+=delegate{optional.Visibility=arguments.Text==""?Visibility.Visible:Visibility.Hidden;};
        Put(st,T("Теги",15,white,700),0,0,0,10);
        var commitTag=TagEditor(st,selected,123);
        var save=EditorButtons(st,editing==null?"Добавить в библиотеку":"Сохранить",()=>{
            if(string.IsNullOrWhiteSpace(name.Text)){Note("Укажите название игры");name.Focus();return;}
            if(!Library.Local(file)||!File.Exists(file)){Note("Выберите доступный EXE или LNK");return;}
            var duplicate=lib.Games.Find(g=>g!=editing&&g.Platform=="Windows"&&string.Equals(g.Target,file,StringComparison.OrdinalIgnoreCase));
            if(duplicate!=null){Note("Эта игра уже есть в библиотеке");return;}
            if(!commitTag())return;
            var game=lib.StoreLocal(editing,file,name.Text.Trim(),cover,arguments.Text.Trim(),selected);
            RememberTags(selected);ShowLocal(game,editing==null?"Игра добавлена":"Изменения сохранены");
        });
        Action refresh=()=>{
            bool shortcut=file!=null&&file.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase);
            args.Visibility=shortcut?Visibility.Collapsed:Visibility.Visible;
            optional.Visibility=arguments.Text==""?Visibility.Visible:Visibility.Hidden;
            save.IsEnabled=File.Exists(file)&&!string.IsNullOrWhiteSpace(name.Text);
            save.Opacity=save.IsEnabled?1:.48;
            redraw();
        };
        Put(fileLine,Keyed(Btn(Pair(I("\uE8B7",16),"Выбрать",14),()=>{
            var d=new OpenFileDialog{Filter="Игры и ярлыки|*.exe;*.lnk",Multiselect=editing==null,DereferenceLinks=false,
                Title=editing==null?"Выберите одну или несколько игр":"Файл запуска игры"};
            if(d.ShowDialog(this)!=true)return;
            if(d.FileNames.Length>1){BatchEditor(d.FileNames);return;}
            var old=file;file=d.FileName;
            if(editing==null){
                var known=lib.Games.Find(g=>g.Platform=="Windows"&&string.Equals(g.Target,file,StringComparison.OrdinalIgnoreCase));
                if(known!=null){LocalEditor(known,file);Note("Игра уже добавлена. Можно изменить её настройки");return;}
            }
            if(string.IsNullOrWhiteSpace(name.Text)||name.Text==Path.GetFileNameWithoutExtension(old))name.Text=Path.GetFileNameWithoutExtension(file);
            refresh();
        },133,39,"#20FFFFFF"),"browse"),0,0,0,0,H.Right);
        name.TextChanged+=delegate{save.IsEnabled=File.Exists(file)&&!string.IsNullOrWhiteSpace(name.Text);save.Opacity=save.IsEnabled?1:.48;};
        refresh();
    }
    void BatchEditor(string[] files){
        var paths=files.Where(f=>File.Exists(f)&&Library.Local(f)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if(paths.Count==0){Note("Файлы недоступны");return;}
        var st=EditorSheet("Добавить игры");
        Put(st,T("Выбрано файлов  ·  "+paths.Count,15,muted,600),1,0,0,10);
        var list=new StackPanel();
        var scroll=Put(st,new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxHeight=128},0,0,0,17);
        DarkScrollbar(scroll);
        foreach(var file in paths)Put(list,T(Path.GetFileName(file),14,white),4,3,4,4).ToolTip=file;
        Put(st,T("Общие теги",15,white,700),0,0,0,6);
        Put(st,T("Существующие теги и обложки сохранятся",14,muted),0,0,0,13);
        var tags=new List<string>();
        var accept=TagEditor(st,tags,124);
        EditorButtons(st,"Добавить в библиотеку",()=>{
            if(!accept())return;
            var items=lib.AddMany(paths,tags);
            if(items.Count==0){Note("Файлы больше не доступны");return;}
            RememberTags(tags);ShowLocal(items[0],"В библиотеке  ·  "+Total(items.Count));
        });
    }
    void ShowLocal(Game g,string message){
        ClearImages();CloseSheet();
        collection=null;source=find=filter="";searching=false;search.Clear();
        page=0;cur=g;p.Selection=g.Id;
        Render();Note(g.State==PlayState.Ready?message:g.Status);Save();
    }
}

public partial class Library {
    public Game StoreLocal(Game editing,string path,string name,string cover,string args,IEnumerable<string> tags){
        if(!Local(path)||!File.Exists(path))throw new FileNotFoundException();
        path=Path.GetFullPath(path);
        string key="local:"+path.ToLowerInvariant();
        if(Games.Any(g=>g.Id==key&&g!=editing))throw new InvalidOperationException("Игра уже добавлена");
        var game=editing??Add(path);
        if(game.Platform!="Windows")throw new InvalidOperationException("Выберите локальную игру");
        game.Id=game.E.Id=key;
        game.Target=game.E.File=game.Icon=path;
        game.Folder=Path.GetDirectoryName(path);
        game.Name=game.E.Name=string.IsNullOrWhiteSpace(name)?Path.GetFileNameWithoutExtension(path):name.Trim();
        game.E.Cover=cover;
        game.E.Types=string.Join("|",tags.Distinct(StringComparer.CurrentCultureIgnoreCase));
        game.E.Arguments=path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?args:null;
        game.E.Hidden=false;
        game.Installed=true;
        Availability.Check(game);GamePalette.Set(game);
        return game;
    }
    public List<Game> AddMany(IEnumerable<string> paths,IEnumerable<string> tags){
        var items=new List<Game>();
        foreach(var file in paths.Where(f=>File.Exists(f)&&Local(f)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)){
            var g=Add(file);
            g.Installed=true;Availability.Check(g);
            g.E.Types=string.Join("|",PlayFilter.GameTags(g).Concat(tags).Distinct(StringComparer.CurrentCultureIgnoreCase));
            items.Add(g);
        }
        return items;
    }
}
