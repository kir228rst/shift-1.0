using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

partial class Shift {
    readonly PickDeck suggestions = new PickDeck();
    PlayFilter draft,collection;
    bool pickerOpen;
    Grid picksHost,posterHost,previousStage;
    string previousGame;
    Border pickWindow;
    ScrollViewer tagScroll;
    double pickWidth,pickHeight;
    string lastSuggestion;
    List<string> leadingTags;

    void DismissPicker(){
        pickerOpen=false;
        draft=null;
        pickWindow=null;
        picksHost=posterHost=previousStage=null;
        previousGame=null;
        tagScroll=null;
    }
    void PickerButton(StackPanel right){
        string text=collection==null?"Во что сыграть?":"Подборка";
        var line=Pair(Glyph(0xf074,16,white),text,14,white,650,10);
        var icon=line.Children[0] as System.Windows.Shapes.Path;
        if(icon!=null)icon.Fill=readable;
        var hint=Put(line,Box("#1CFFFFFF",5,T(usingPad?"LS":"R",11,white,700)),11,0,0,0,H.Left,V.Center);
        hint.Padding=M(6,2,6,2);
        Put(right,Btn(line,OpenPicker,collection==null?192:159,38,"#1CFFFFFF",11,"Подбор игр из всей библиотеки"),
            0,0,shown.Count>1?21:0,0,H.Left,V.Center);
    }
    string CollectionName(){
        if(collection.Exclude!=null)return "Похожие игры";
        if(collection.Tags.Count>0)return string.Join(collection.AllTags?" + ":" / ",collection.Tags);
        if(collection.Favorites)return "Избранные игры";
        return collection.Scope==PlayState.Ready?"Готовы к запуску":collection.Scope==PlayState.Download?"К установке":"Все игры";
    }
    void OpenPicker(){
        var choice=collection==null?new PlayFilter():collection.Copy();
        if(collection==null){
            if(page==6)choice.Scope=PlayState.Download;
            if(page==1)choice.Favorites=true;
            if(filter!="")choice.Tags.Add(filter=="Без типа"?PlayFilter.Untagged:filter);
        }
        BeginPicker(choice);
    }
    void Similar(Game seed){
        var query=new PlayFilter{Exclude=seed.Id,Scope=null};
        query.Tags.AddRange(Types(seed));
        BeginPicker(query);
    }
    void BeginPicker(PlayFilter query){
        foreach(var game in lib.Games.Where(x=>!x.Tool&&!x.E.Hidden))Availability.Check(game);
        if(collection!=null)UpdateLibrary();
        else if(cur!=null){Info();if(tiles.ContainsKey(index))UpdateCard(tiles[index],true,true);}
        settingsOpen=false;ApplyPalette();
        draft=query;
        leadingTags=new List<string>(query.Tags);
        pickerOpen=true;
        typing=null;
        shade.Visibility=Visibility.Visible;
        modalBody=new StackPanel();
        pickWindow=Box(panel,20,modalBody);
        pickWindow.HorizontalAlignment=H.Center;
        pickWindow.VerticalAlignment=V.Center;
        pickWindow.Effect=Glow("#000000",48,.48,16);
        shade.Child=pickWindow;
        pickWindow.Focusable=true;
        Keyboard.ClearFocus();
        pickWindow.Focus();
        MeasurePicker();
        var avoid=lib.Games.FirstOrDefault(g=>g.Id==lastSuggestion)??cur;
        DrawPicker(draft.Scope==PlayState.Ready?"scope":draft.Scope==null?"all":"download",avoid);
        Enter(pickWindow,12);
        Footer();
    }
    void MeasurePicker(){
        pickWidth=Math.Min(864,width-38);
        pickHeight=Math.Min(547,height-35);
        if(pickWindow!=null){pickWindow.Width=pickWidth;pickWindow.Height=pickHeight;}
    }
    void ResizePicker(){
        if(!pickerOpen||pickWindow==null)return;
        double w=pickWidth,h=pickHeight;
        MeasurePicker();
        if(w==pickWidth&&h==pickHeight)return;
        var focus=Keyboard.FocusedElement as Button;
        DrawPicker(focus==null?"scope":focus.Uid,null,false);
    }
    static Button Keyed(Button b,string id){
        b.Uid=id;return b;
    }
    void SelectButton(string id){
        if(!pickerOpen||modalBody==null)return;
        modalBody.UpdateLayout();
        var buttons=ControlsOf(modalBody).OfType<Button>().ToList();
        var b=buttons.Find(x=>x.Uid==id)??buttons.Find(x=>x.Uid=="scope")??buttons.FirstOrDefault();
        if(b!=null){b.Focus();b.BringIntoView();}
    }
    void ChangePick(string id,Action change){
        change();DrawPicker(id,null);
    }
    void ResetPick(){
        leadingTags.Clear();
        draft=new PlayFilter();
        if(!lib.Games.Any(draft.Includes))draft.Scope=null;
        DrawPicker("scope",null);
    }
    void DrawPicker(string focus,Game avoid,bool shuffle=true){
        if(!pickerOpen)return;
        double offset=tagScroll==null?0:tagScroll.VerticalOffset;
        if(shuffle)suggestions.Reset(lib.Games,draft,draft.Strategy==1?null:avoid);
        if(suggestions.Current!=null)lastSuggestion=suggestions.Current.Id;
        modalBody.Children.Clear();
        double col=Math.Floor((pickWidth-84)/2);
        double contentH=pickHeight-105;
        var header=Put(modalBody,new Grid{Height=48},28,14,19,17);
        var title=Put(header,Row(),0,0,48,0,H.Left,V.Center);
        Put(title,Glyph(0xf074,22,shadeAccent),0,1,13,0,H.Center,V.Center);
        var seed=lib.Games.FirstOrDefault(x=>x.Id==draft.Exclude);
        Put(title,TitleText(seed==null?"Во что сыграть?":"Похожие игры",21,true));
        if(seed!=null)title.ToolTip=seed.Name;
        var strategies=Put(header,Row(),0,0,50,0,H.Right,V.Center);
        string[] labelsForMode={"По вкусу","Давно не играл","Случайно"};
        string[] tips={"По тегам, избранному и времени в играх","Сначала игры с самой давней датой запуска","Перемешать все совпадения"};
        for(int i=0;i<3;i++){
            int mode=i;string id="mode"+i;
            bool active=draft.Strategy==i;
            var button=Btn(T(labelsForMode[i],13.5,active?shadeAccent:muted,650),
                ()=>ChangePick(id,()=>draft.Strategy=mode),i==1?130:96,35,active?Tint:"#0EFFFFFF",10,tips[i]);
            Put(strategies,Keyed(button,id),6);
        }
        Put(header,Icon("\uE711","Закрыть",CloseSheet,34,14,muted,"#10FFFFFF"),0,0,0,0,H.Right,V.Center);
        picksHost=Put(modalBody,new Grid{Height=contentH},28,0,28,26);
        var left=Put(picksHost,new Grid{Width=col},0,0,0,0,H.Left);
        posterHost=Put(picksHost,new Grid{Width=col},0,0,0,0,H.Right);
        var library=lib.Games.Where(draft.Eligible).ToList();
        var tagged=library.Where(draft.TagsMatch).ToList();

        Put(left,T("Готовность",15,white,700),0,0,0,0,H.Left,V.Top);
        var group=Put(left,new Grid{Height=42},0,31,0,0,H.Stretch,V.Top);
        var row=Row();Put(group,Box("#96080A0F",11,row));
        var all=new PlayState?[]{PlayState.Ready,PlayState.Download,null};
        foreach(var scope in all){
            bool selected=draft.Scope==scope;
            int n=tagged.Count(g=>!scope.HasValue||g.State==scope.Value);
            string label=scope==null?"Все":scope==PlayState.Ready?"Готовы":"К установке";
            string id=scope==PlayState.Ready?"scope":scope==null?"all":"download";
            var inside=Row();
            Put(inside,T(label,14,selected?white:muted,selected?700:500));
            Put(inside,T(n.ToString(),13,selected?shadeAccent:dim,700),7);
            double factor=scope==null?.245:scope==PlayState.Ready?.329:.426;
            var b=Keyed(Btn(inside,()=>ChangePick(id,()=>draft.Scope=scope),(col-8)*factor,34,selected?"#FF292D38":clear,8),id);
            if(scope==PlayState.Ready)b.ToolTip="Файлы и игровой клиент доступны на этом компьютере";
            if(scope==PlayState.Download)b.ToolTip="Игры Steam и Epic Games, которые нужно установить";
            Put(row,b,scope==PlayState.Ready?4:0,4,0,4);
        }
        var tagsTitle=Put(left,new Grid{Height=32},0,91,0,0,H.Stretch,V.Top);
        Put(tagsTitle,T("Теги"+(draft.Tags.Count==0?"":"  ·  "+draft.Tags.Count),15,white,700),0,0,0,0,H.Left,V.Center);
        var modes=Put(tagsTitle,Row(),0,0,0,0,H.Right,V.Center);
        foreach(bool required in new[]{false,true}){
            bool chosen=draft.AllTags==required;
            string id=required?"and":"or";
            var name=T(required?"Все сразу":"Любой",13,chosen?shadeAccent:muted,650);
            Put(modes,Keyed(Btn(name,()=>ChangePick(id,()=>draft.AllTags=required),required?85:67,30,chosen?Tint:clear,9,
                required?"Должны совпасть все выбранные теги":"Достаточно одного совпадения"),id),3);
        }
        var pool=library.Where(g=>!draft.Scope.HasValue||g.State==draft.Scope.Value).ToList();
        var counts=pool.SelectMany(PlayFilter.Keys).GroupBy(x=>x,StringComparer.CurrentCultureIgnoreCase)
            .ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.CurrentCultureIgnoreCase);
        var labels=HighlightTags.Concat(counts.Keys).Concat(draft.Tags).Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderByDescending(t=>leadingTags.Contains(t)).ThenByDescending(t=>t==HighlightTags[0]?2:t==HighlightTags[1]?1:0).ThenByDescending(t=>counts.ContainsKey(t)?counts[t]:0).ThenBy(t=>t).ToList();
        var chips=new WrapPanel();
        tagScroll=Put(left,new ScrollViewer{Content=chips,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=false,Height=168},0,135,0,110,H.Stretch,V.Top);
        DarkScrollbar(tagScroll);
        foreach(var tag in labels){
            bool selected=draft.Tags.Contains(tag,StringComparer.CurrentCultureIgnoreCase);
            string id="tag:"+tag;
            var chip=Row();
            chip.Margin=M(12,0,12,0);
            string tone=selected?shadeAccent:white;
            Put(chip,T(tag,13.5,tone,600)).MaxWidth=col-90;
            int count;counts.TryGetValue(tag,out count);
            Put(chip,T(count.ToString(),12.5,selected?shadeAccent:dim,600),8);
            var btn=Keyed(Btn(chip,()=>ChangePick(id,()=>{
                if(selected)draft.Tags.RemoveAll(t=>t.Equals(tag,StringComparison.CurrentCultureIgnoreCase));
                else draft.Tags.Add(tag);
            }),double.NaN,35,selected?Tint:"#12FFFFFF",10,tag),id);
            btn.BorderBrush=B(selected?shadeAccent:clear);btn.BorderThickness=new Thickness(1);
            Put(chips,btn,0,0,7,7);
        }
        if(labels.Count==0)Put(chips,T("Здесь пока нет игр с тегами",14,dim),1,5);
        var extras=Put(left,new Grid{Height=36},0,0,0,65,H.Stretch,V.Bottom);
        var fav=Pair(Glyph(draft.Favorites?0xf005:0xf006,16,draft.Favorites?shadeAccent:muted),
             "Только избранное",14,draft.Favorites?shadeAccent:muted,600);
        Put(extras,Keyed(Btn(fav,()=>ChangePick("fav",()=>draft.Favorites=!draft.Favorites),double.NaN,35),"fav"),0,0,0,0,H.Left,V.Center);
        Put(extras,Keyed(Btn(T("Сбросить",14,dim,600),ResetPick,85,35),"reset"),0,0,0,0,H.Right,V.Center);
        int total=suggestions.Matches.Count;
        var show=Keyed(Btn(Pair(Glyph(0xf009,16,muted),total>0?"Показать "+Total(total):"Нет совпадений",15,white,650,11),
                           ShowMatches,double.NaN,48,"#1CFFFFFF",11),"view");
        show.IsEnabled=total>0;show.Opacity=show.IsEnabled?1:.5;
        Put(left,show,0,0,0,0,H.Stretch,V.Bottom);
        DrawSuggestion(shuffle&&previousStage!=null);
        modalBody.UpdateLayout();
        tagScroll.ScrollToVerticalOffset(focus.StartsWith("tag:")||!shuffle?offset:0);
        if(usingPad||InputManager.Current.MostRecentInputDevice is KeyboardDevice)SelectButton(focus);
        else pickWindow.Focus();
    }

    void DrawSuggestion(bool animate){
        var host=posterHost;
        var game=suggestions.Current;
        var old=previousStage;
        if(old!=null&&old.Parent is Panel)((Panel)old.Parent).Children.Remove(old);
        host.Children.Clear();
        if(game==null){previousStage=null;previousGame=null;}
        if(game==null){
            var blank=Put(host,new Grid{Background=B("#87090B11")});
            ClipTo(blank,15);
            var contents=Put(blank,new StackPanel(),24,0,24,0,H.Stretch,V.Center);
            Put(contents,Glyph(0xf074,31,shadeAccent),0,0,0,17,H.Center);
            Put(contents,TitleText("Нет совпадений",18,true),0,0,0,10,H.Center);
            var loose=draft.Copy();loose.Scope=null;
            int extra=lib.Games.Count(loose.Includes);
            string reason=extra>0?"Во всей библиотеке по этим тегам есть "+Total(extra)+".":draft.Favorites?"Попробуйте отключить «Только избранное».":draft.Tags.Count>0?
                "Снимите один из тегов или выберите другой набор.":"Добавьте игру или обновите библиотеку через F5.";
            var desc=Put(contents,T(reason,14,muted),10,0,10,20,H.Center);
            desc.TextWrapping=TextWrapping.Wrap;desc.TextAlignment=TextAlignment.Center;
            if(extra>0)Put(contents,Keyed(Btn(T("Любая готовность",14,Contrast,700),()=>ChangePick("all",()=>draft.Scope=null),191,42,accent),"loose"),0,0,0,0,H.Center);
            else if(lib.Games.Any(g=>!g.Tool&&!g.E.Hidden))
                Put(contents,Keyed(Btn(T("Сбросить условия",14,white,650),ResetPick,197,42,"#1CFFFFFF"),"clear"),0,0,0,0,H.Center);
            else Put(contents,Keyed(Btn(T("Добавить игру",14,white,650),()=>{CloseSheet();AddGames();},187,42,"#1CFFFFFF"),"add"),0,0,0,0,H.Center);
            return;
        }
        var color=p.DynamicGameColor?game.accentColor:themeAccent;
        string fg=Lum(C(color))>.184?ink:white;
        string light=VisibleInk(color);
        var stage=Put(host,new Grid(),0,0,0,65);
        ClipTo(stage,15);
        stage.Background=B("#0A0C10");
        var art=Put(stage,new Grid{Height=pickHeight-305},0,0,0,0,H.Stretch,V.Top);
        var file=Artwork(game);
        if(!string.IsNullOrEmpty(file)){
            art.Background=Fade(color,back,.8,1);
            BitmapSource preview;
            if(images.TryGetValue(ImageKey(file,CardPixels(),false),out preview))art.Background=PosterBrush(game,preview);
            RequestArt(file,768,0,()=>pickerOpen&&previousStage==stage,img=>{
                if(img!=null)art.Background=PosterBrush(game,img);
            },false,game);
        }else {
            var alt=p.DynamicGameColor?game.accentSecondary:themeAccent;
            art.Background=Fade(color,alt,1,.62);
            var icon=Img(game.Icon,80,true);
            if(icon!=null)Put(art,new Image{Source=icon,Width=60},0,0,0,8,H.Center,V.Center);
            else {
                var letter=TitleText(game.Name.Substring(0,1).ToUpper(),96,true);
                letter.Opacity=.5;Put(art,letter,0,0,0,16,H.Center,V.Center);
            }
        }
        Put(art,new Border{Background=Gradient(false,"#150A0C10","0","#000A0C10",".4","#7A0A0C10",".73","#FF0A0C10","1")});
        Put(stage,new Border{Background=Gradient(false,"#00"+color.Substring(1),"0","#00"+color.Substring(1),".47","#1E"+color.Substring(1),"1")});
        var platform=Pair(Brand(game.Platform,white,16),game.Platform,12,white,650,6);
        var badge=Put(stage,Box("#D30A0C10",9,platform),13,13,0,0,H.Left,V.Top);
        badge.Padding=M(10,6,10,6);
        string reasonText=Reason(game);
        var why=Put(stage,Box("#D30A0C10",9,T(reasonText,12,white,650)),0,13,13,0,H.Right,V.Top);
        why.Padding=M(10,6,10,6);why.MaxWidth=217;
        why.ToolTip=reasonText;
        int n=suggestions.Matches.Count;
        if(n>1){
            var rail=Put(stage,new Grid{Height=3,Background=B("#16FFFFFF")},12,0,12,0,H.Stretch,V.Bottom);
            double progress=(host.Width-24)*suggestions.Position/n;
            var fill=Put(rail,Box(color,2),0,0,0,0,H.Left);fill.Width=progress;
            if(animate&&Motion)fill.BeginAnimation(WidthProperty,Tween(Math.Max(0,progress-(host.Width-24)/n),progress,300));
        }
        var info=Put(stage,new StackPanel(),19,0,18,19,H.Stretch,V.Bottom);
        var name=TitleText(game.Name,21,true);
        name.TextWrapping=TextWrapping.Wrap;name.MaxHeight=57;name.ToolTip=game.Name;
        name.SnapsToDevicePixels=true;
        Put(info,name,0,0,0,9);
        bool ready=game.State==PlayState.Ready,check=game.State==PlayState.Check;
        var status=Put(info,Row(),0,0,0,8);
        Put(status,Pair(Glyph(ready?0xf058:check?0xf06a:0xf019,14,light),game.Status,13.5,light,650,7));
        if(game.Minutes>0&&p.ShowTime&&!check)Put(status,T("·    "+game.Time.Trim(),13,muted,500),10);
        var sorted=Types(game).OrderByDescending(t=>draft.Tags.Contains(t,StringComparer.CurrentCultureIgnoreCase)).ToArray();
        string allTags=sorted.Length==0?PlayFilter.Untagged:string.Join("  ·  ",sorted);
        var tags=Put(info,T(allTags,13.5,muted,500));
        tags.ToolTip=allTags;
        if(animate&&Motion&&old!=null&&previousGame!=game.Id){
            old.IsHitTestVisible=false;
            host.Children.Insert(0,old);
            var exit=new TranslateTransform();
            old.RenderTransform=exit;
            exit.BeginAnimation(TranslateTransform.XProperty,Tween(0,-29,235));
            var fade=Tween(old.Opacity,0,235);
            fade.Completed+=delegate{host.Children.Remove(old);};
            old.BeginAnimation(OpacityProperty,fade);
            var slide=new TranslateTransform();
            stage.RenderTransform=slide;
            slide.BeginAnimation(TranslateTransform.XProperty,Tween(44,0,315));
            stage.BeginAnimation(OpacityProperty,Tween(.06,1,285));
            Enter(info,12,45);
        }
        previousStage=stage;previousGame=game.Id;
        var row=Put(host,new Grid{Height=48},0,0,0,0,H.Stretch,V.Bottom);
        double size=Math.Floor((host.Width-12)/2);
        var action=Keyed(Btn(Pair(Glyph(check?0xf05a:ready?0xf04b:0xf019,15,fg),check?"Свойства":ready?"Играть":"Установить",
                15,fg,700,10),PlaySuggestion,size,48,color,11),"play");
        action.Effect=Glow(color,21,.22,5);
        Put(row,action,0,0,0,0,H.Left);
        var redraw=Pair(Glyph(0xf074,16,white),"Ещё вариант",14,white,650,9);
        var key=Put(redraw,Box("#1CFFFFFF",5,T(usingPad?FilterKey:"R",11,white,700)),8,0,0,0,H.Left,V.Center);
        key.Padding=M(5,2,5,2);
        var next=Keyed(Btn(redraw,NextPick,
            size,48,"#1CFFFFFF",11,usingPad?"Ещё вариант   "+FilterKey:"Ещё вариант   R"),"next");
        next.IsEnabled=suggestions.Matches.Count>1;next.Opacity=next.IsEnabled?1:.42;
        Put(row,next,0,0,0,0,H.Right);
    }
    string Reason(Game game){
        if(draft.Strategy==1){
            if(game.Recent<=0)return "Без истории запусков";
            int days=(int)Math.Max(0,(Library.Now-game.Recent)/86400);
            return days==0?"Играли сегодня":days==1?"Играли вчера":days+" дн. назад";
        }
        if(draft.Tags.Count>0)return "Теги  "+draft.Hits(game)+" из "+draft.Tags.Count;
        if(draft.Strategy==2)return "Случайный выбор";
        if(game.E.Star)return "Из избранного";
        if(game.Recent<=0)return "Без истории запусков";
        if((Library.Now-game.Recent)/86400>14)return "Давно не играли";
        return "Из недавних";
    }
    void NextPick(){
        if(!pickerOpen||suggestions.Matches.Count<2)return;
        var focus=Keyboard.FocusedElement as Button;
        suggestions.Next();
        lastSuggestion=suggestions.Current.Id;
        DrawSuggestion(true);
        if(focus!=null&&(focus.Uid=="play"||focus.Uid=="next"))SelectButton(focus.Uid);
    }
    void ShowMatches(){
        if(!pickerOpen||suggestions.Current==null)return;
        collection=draft.Copy();
        page=0;
        source=find=filter="";
        searching=false;search.Clear();
        cur=suggestions.Current;p.Selection=cur.Id;
        CloseSheet();
        Render();
    }
    void PlaySuggestion(){
        var g=suggestions.Current;
        if(!pickerOpen||g==null)return;
        var previous=g.State;
        Availability.Check(g);
        if(previous!=g.State){
            DrawPicker("scope",null);
            Note("Готовность изменилась. "+g.Status);
            return;
        }
        if(g.State==PlayState.Check){Properties(g);return;}
        ShowMatches();
        Launch(g);
    }
}
