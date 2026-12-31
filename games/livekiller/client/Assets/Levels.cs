using System;
using System.Collections.Generic;
using UnityEngine;
using Rift;

// The campaign "Swarm Protocol": six chapters, five cards with pictures, a line about the chosen mission.
// The rules of opening, the stars and the coins live in Core (Progress, Bill): the page only shows them.
public partial class Arena {
    enum Sheet { None, Grade, Coins, Mission }
    Sheet sheet;                          // the small window over the page
    int trying;                           // the difficulty that is looked at in the window
    string hint;
    float hintTill,turnAt=-9,chosenAt=-9,playedAt=-9;
    int turnTo;                           // where the cards of a new chapter come from
    bool[] knownOpen;                     // what the player has already seen on this page
    int[] knownStars;
    float[] openedAt,starredAt;
    void Remember(){
        int n=story.quests.Length;knownOpen=new bool[n];knownStars=new int[n];openedAt=new float[n];starredAt=new float[n];
        for(int i=0;i<n;i++){knownOpen[i]=progress.Open(story.quests,i);knownStars[i]=progress.Stars(story.quests[i].id);openedAt[i]=starredAt[i]=-9;}
    }
    // The choice of the last time, when it is still open; otherwise the last open mission.
    void Recall(){
        chosen=0;while(chosen+1<story.quests.Length&&progress.Open(story.quests,chosen+1))chosen++;
        string id=PlayerPrefs.GetString("quest","");int at=Array.FindIndex(story.quests,q=>q.id==id);if(at>=0&&progress.Open(story.quests,at))chosen=at;
        Remember();
    }
    void Choose(int i){if(i==chosen)return;chosen=i;chosenAt=Time.unscaledTime;PlayerPrefs.SetString("quest",story.quests[i].id);PlayerPrefs.Save();}
    int First(int chapter)=>Array.FindIndex(story.quests,q=>q.chapter==chapter);
    string ChapterName(int n)=>(ru?story.chaptersRu:story.chaptersEn)[n-1];
    void Advise(string s){hint=s;hintTill=Time.unscaledTime+2.6f;}
    void Launch(Quest q){quest=q;playedAt=Time.unscaledTime;if(!Warns(q))Calibrate(true);}
    // Why a mission is still closed: the one before it, or the rank of the account.
    string Why(int i){
        var before=story.quests[i-1];if(progress.Stars(before.id)==0)return T("Win the mission «","Пройди задание «")+Name(before)+T("» first","», чтобы открыть это");
        return T("Account level ","Нужен уровень аккаунта ")+story.quests[i].rank+T(" is needed, now ",", сейчас ")+progress.Rank;
    }
    // The first mission that has not been won yet; in a finished chapter the last one.
    void ShowChapter(int n){
        int from=story.quests[chosen].chapter;if(n==from||n<1||n>story.chaptersEn.Length)return;
        int i=First(n);
        if(!progress.Open(story.quests,i)){Advise(progress.Stars(story.quests[i-1].id)>0?Why(i):T("Win the chapter «","Пройди главу «")+ChapterName(n-1)+T("» to open this one","», чтобы открыть эту"));Sfx(Fx.Click);return;}
        while(progress.Stars(story.quests[i].id)>0&&i+1<story.quests.Length&&story.quests[i+1].chapter==n)i++;
        turnTo=n>from?1:-1;turnAt=Time.unscaledTime;hintTill=0;Choose(i);
    }
    // A finger that goes far along the cards turns the page of the chapter.
    void Swiped(Vector2 way){
        if(page!=Page.Story||sheet!=Sheet.None||order!=null||!At(0,215,1672,560).Contains(grabAt))return;
        if(Mathf.Abs(way.x)>90&&Mathf.Abs(way.x)>2.2f*Mathf.Abs(way.y))ShowChapter(story.quests[chosen].chapter+(way.x<0?1:-1));
    }
    Bill Forecast(Quest q,int g){
        var f=life.Today(Now);return Bill.Promise(q,progress,shop.economy,story.quests,shop.economy.grades[g]*(f==null||f.coins<=0?1:f.coins),Now);
    }
    static float Ease(float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(t));
    // A picture fills its place and is never squeezed.
    void Fill(Rect r,Texture2D t,Color c){
        if(!t)return;float a=r.width/r.height,p=(float)t.width/Mathf.Max(1,t.height);if(p<=0)p=a;
        float w=Mathf.Min(1,a/p),h=Mathf.Min(1,p/a);GUI.color=c;GUI.DrawTextureWithTexCoords(r,t,new Rect((1-w)/2,(1-h)/2,w,h));GUI.color=Color.white;
    }
    // since: when the stars above the number `had` have begun to fill.
    void Stars(Rect r,int won,int had=3,float since=-9){
        float s=Mathf.Min(r.height,r.width/3.3f),x=r.center.x-s*1.6f;
        for(int i=0;i<3;i++){
            var p=new Rect(x+i*s*1.1f,r.center.y-s/2,s,s);float on=i>=won?0:i<had||Calm?1:Mathf.Clamp01((Time.unscaledTime-since-(i-had)*.22f)/.3f);
            if(on<1)Pic(p,MenuArt.Sign("StarO"),new Color(.78f,.84f,.79f,.80f));
            if(on>0){float k=s*(1+.55f*Mathf.Sin(on*Mathf.PI)*(1-on*.4f));var c=HudTheme.Highlight;c.a=on;Pic(Middle(p,k,k),MenuArt.Sign("Star"),c);}
        }
    }
    void Bars(Rect r,int on,Color c){
        float w=r.width/3.6f;for(int i=0;i<3;i++){float h=r.height*(.52f+.24f*i);var k=i<on?c:new Color(.44f,.47f,.44f,.75f);Box(new Rect(r.x+i*w*1.3f,r.yMax-h,w,h),k,k.a);}
    }
    static string TwoLines(string s){
        int best=-1;for(int i=0;i<s.Length;i++)if(s[i]==' '&&(best<0||Mathf.Abs(i-s.Length/2)<Mathf.Abs(best-s.Length/2)))best=i;
        return best<0?s:s.Substring(0,best)+"\n"+s.Substring(best+1);
    }
    void StoryPage(){
        Box(Whole,night);if(knownOpen==null)Remember();
        float now=Time.unscaledTime;int chapter=story.quests[chosen].chapter;
        if(page!=Page.Story)return;
        var back=At(47,24,104,96);Sign(Inside(Deep(back),.05f,.1f,.9f,.8f),"Back",white);if(Press(back)){ExitGame();return;}
        Mark(At(160,24,480,90));Box(At(664,37,3,64),white,.85f);
        Say(At(684,24,650,90),T("SWARM PROTOCOL","ПРОТОКОЛ «РОЙ»"),58,white,false,true);
        if(Balance(At(1350,27,285,84))){OpenStore(Shelf.Guns,Page.Story);return;}
        for(int n=1;n<=story.chaptersEn.Length;n++)Tab(n,chapter);
        chapter=story.quests[chosen].chapter;
        float turn=Calm?1:Ease((now-turnAt)/.22f);int first=First(chapter),count=0;foreach(var q in story.quests)if(q.chapter==chapter)count++;
        float step=1609f/count;for(int i=0;i<count;i++)MissionCard(first+i,At(47+i*step+(1-turn)*turnTo*70,240,step-22,510),Mathf.Min(Come(i+1),.35f+.65f*turn));
        MenuArt.Near(first,count,now-Mathf.Max(pageAt,turnAt)>.5f?story.quests.Length:0);
        Panel(story.quests[chosen]);
        if(now<hintTill){float a=Mathf.Clamp01((hintTill-now)*4);var r=At(336,640,1000,78);Box(new Rect(r.x+4,r.y+4,r.width-8,r.height-8),night,.9f*a);Nine(r,plate,a);var c=white;c.a=a;Say(Inside(r,.04f,0,.92f,1),hint,32,c);}
        Sheets();
    }
    void Tab(int n,int chapter){
        // The chosen chapter is wide and has its name, the others only their number.
        const float broad=527,small=198,gap=14;float left=47+(n-1)*(small+gap)+(n>chapter?broad-small:0);
        bool on=n==chapter;var place=At(left,124,on?broad:small,82);var r=Deep(place);bool open=progress.Open(story.quests,First(n));int won=0,all=0;
        foreach(var q in story.quests)if(q.chapter==n){all++;if(progress.Stars(q.id)>0)won++;}
        Nine(r,on?plateHot:plate,on||open?1:.55f);Color c=on?night:open?HudTheme.Second:HudTheme.Off;
        if(on){Say(Inside(r,.05f,0,.76f,1),n+". "+ChapterName(n).ToUpperInvariant(),38,c);Say(Inside(r,.83f,0,.13f,1),won+"/"+all,29,c);}
        else{Say(Inside(r,.04f,0,.66f,1),T("CH. ","ГЛАВА ")+n,25,c);if(open)Say(Inside(r,.70f,0,.26f,1),won+"/"+all,24,c);else Sign(Inside(r,.70f,.24f,.22f,.52f),"Locked",c);}
        if(Press(new Rect(place.x,place.y-3,place.width,place.height+8)))ShowChapter(n);
    }
    void MissionCard(int i,Rect place,float come){
        var q=story.quests[i];float now=Time.unscaledTime;bool open=progress.Open(story.quests,i),on=i==chosen;int stars=progress.Stars(q.id);
        // Something new since the last look at this page: the lock opens, the stars fill one after another.
        if(open&&!knownOpen[i]){knownOpen[i]=true;openedAt[i]=now+.35f;Sfx(Fx.Unlock);Feel(Haptic.Event);}
        int had=knownStars[i];if(stars>had&&starredAt[i]<0)starredAt[i]=now+.35f;
        if(starredAt[i]>0&&now>starredAt[i]+1.2f){knownStars[i]=stars;starredAt[i]=-9;}
        float free=!open?0:Calm?1:Ease((now-openedAt[i])/.5f),grow=!on?0:Calm?1:Ease((now-chosenAt)/.15f);
        var r=Deep(place);r=Middle(r,r.width*(1+.03f*grow),r.height*(1+.03f*grow));
        var inner=new Rect(r.x+1.5f,r.y+1.5f,r.width-3,r.height-3);float light=Mathf.Lerp(.44f,Mathf.Lerp(.93f,1,grow),free);
        Fill(inner,MenuArt.Mission(i),new Color(light,light,light));
        if(free<1)Box(inner,new Color(.10f,.11f,.105f),.42f*(1-free));      // a closed one is grey and dark
        Pic(new Rect(inner.x,inner.y,inner.width,inner.height*.24f),MenuArt.Sign("Fade"),new Color(1,1,1,.62f));
        if(open){GUI.color=new Color(1,1,1,.70f);GUI.DrawTextureWithTexCoords(new Rect(inner.x,inner.yMax-inner.height*.24f,inner.width,inner.height*.24f),MenuArt.Sign("Fade"),new Rect(0,1,1,-1));GUI.color=Color.white;}
        Nine(r,MenuArt.Sign(open?"Frame":"FrameOff"),1);if(on)Nine(r,MenuArt.Sign("Chosen"),grow);
        Say(Inside(r,.075f,.035f,.5f,.11f),q.number.ToString("00"),50,white,false,true);
        float k=r.width*.19f;var corner=new Rect(r.xMax-k*1.36f,r.y+r.height*.035f,k,r.height*.11f);
        if(free<1){var c=white;c.a=1-free;var p=Middle(corner,k,k);p.y-=k*.25f*free;Pic(p,MenuArt.Sign("Locked"),c);}
        else if(stars==3&&starredAt[i]<0)Sign(corner,"Star",HudTheme.Highlight);
        if(open)Stars(Inside(r,.14f,.865f,.72f,.095f),stars,starredAt[i]>0?had:3,starredAt[i]);
        Veil(r,come);
        if(!Press(place))return;
        if(open)Choose(i);else Advise(Why(i));
    }
    void Panel(Quest q){
        float now=Time.unscaledTime,fresh=Calm?1:Ease((now-Mathf.Max(chosenAt,turnAt))/.15f),come=Come(6);var c=white;c.a=.3f+.7f*fresh;
        var r=At(47,778,1587,126);Card(r);
        var about=At(62,786,520,110);string name=Name(q).ToUpperInvariant();float room=At(0,0,425,0).width;if(Breadth(name)*Pt(52)>room)name=TwoLines(name);
        Say(new Rect(At(84,0,0,0).x,about.y,room,about.height),name,name.IndexOf('\n')<0?52:43,c,false,true);
        Sign(At(518,816,54,50),"Info",HudTheme.Second);if(Press(about))sheet=Sheet.Mission;
        int i=chosen;Stars(At(588,812,170,58),progress.Stars(q.id),starredAt[i]>0?knownStars[i]:3,starredAt[i]);
        var place=At(774,794,212,94);var g=Deep(place);Nine(g,plate,1);Bars(Inside(g,.09f,.30f,.20f,.38f),grade+1,HudTheme.Highlight);Say(Inside(g,.33f,0,.62f,1),Named(config.balance.grades[grade]),29,white,false);
        if(Press(place)){trying=grade;sheet=Sheet.Grade;}
        place=At(998,794,162,94);g=Deep(place);Nine(g,plate,1);float s=g.height*.46f;var b=Forecast(q,grade);Pic(new Rect(g.x+g.width*.09f,g.center.y-s/2,s,s),MenuArt.Sign("CoinS"),white);
        Say(new Rect(g.x+g.width*.15f+s,g.y,g.width*.78f-s,g.height),Plus(b.Total),42,HudTheme.Highlight,true,true);
        if(Press(place))sheet=Sheet.Coins;
        place=At(1172,787,452,108);g=Deep(place);Nine(g,plateHot,1);s=g.height*.62f;Pic(new Rect(g.x+g.width*.13f,g.center.y-s/2,s,s),MenuArt.Sign("Play"),night);
        Say(new Rect(g.x+g.width*.34f,g.y,g.width*.60f,g.height),T("PLAY","ИГРАТЬ"),60,night,false,true);
        Veil(r,come);
        if(Press(place)){Launch(q);}
    }
    // ---------- the small windows ----------
    void Sheets(){
        if(sheet==Sheet.None)return;
        onQuestion=true;Box(Whole,night,.76f);var q=story.quests[chosen];
        var r=sheet==Sheet.Grade?At(436,150,800,640):sheet==Sheet.Coins?At(386,90,900,770):At(196,90,1280,770);Nine(r,plate,1);Nine(r,plate,1);
        if(sheet==Sheet.Grade)GradeSheet();else if(sheet==Sheet.Coins)CoinSheet(q);else MissionSheet(q);
        onQuestion=false;
        // A tap beside the window closes it, a tap on the window itself does nothing.
        if(sheet!=Sheet.None&&!GUI.Button(r,GUIContent.none,GUIStyle.none)&&GUI.Button(Whole,GUIContent.none,GUIStyle.none))sheet=Sheet.None;
    }
    void GradeSheet(){
        Say(At(476,172,720,66),T("DIFFICULTY","СЛОЖНОСТЬ"),48,white,true,true);var all=config.balance.grades;
        for(int i=0;i<all.Length;i++){
            var place=At(486,252+i*102,700,90);var g=Deep(place);bool on=i==trying;Nine(g,plate,1);if(on)Nine(g,MenuArt.Sign("Chosen"),1);
            Bars(Inside(g,.05f,.28f,.09f,.42f),i+1,HudTheme.Highlight);Say(Inside(g,.19f,0,.50f,1),Named(all[i]),40,white,false);
            Say(Inside(g,.72f,0,.23f,1),"×"+shop.economy.grades[i].ToString("0.0",System.Globalization.CultureInfo.InvariantCulture).Replace('.',ru?',':'.'),44,on?HudTheme.Highlight:HudTheme.Second,true,true);
            if(Press(place))trying=i;
        }
        Label(At(496,562,680,84),T("The factor counts for coins for flies, nests, bosses and for a repeated mission. Single rewards stay the same.","Множитель действует на монеты за мух, гнёзда, боссов и повторное прохождение. Разовые награды не меняются."),Pt(23),HudTheme.Second,true);
        if(Tile(At(586,664,500,98),T("APPLY","ПРИМЕНИТЬ"),46,true)){Grade(trying);sheet=Sheet.None;}
    }
    void CoinSheet(Quest q){
        var e=shop.economy;var b=Forecast(q,grade);int row=0;
        Say(At(426,110,820,66),T("REWARDS FOR THE MISSION","НАГРАДЫ ЗА МИССИЮ"),46,white,true,true);
        void Line(string name,string value,bool sure=false){
            float y=196+row++*61;Say(At(436,y,600,52),name,30,sure?white:HudTheme.Second,false);Say(At(1010,y,226,52),value,sure?40:34,sure?HudTheme.Highlight:white,true,sure);Box(At(436,y+55,800,1.5f),HudTheme.Dark,.8f);
        }
        if(b.first>0)Line(T("First victory","Первое прохождение"),Plus(b.first),true);else Line(T("Victory once more","Повторное прохождение"),Plus(b.Usual),true);
        if(b.chapter>0)Line(T("The chapter is complete","Глава пройдена"),Plus(b.chapter),true);
        if(b.campaign>0)Line(T("The campaign is complete","Кампания пройдена"),Plus(b.campaign),true);
        Line(T("Without a bite","Без получения урона"),Plus(b.Scaled(e.clean)));
        Line(T("Accuracy above ","Точность выше ")+e.sharpPercent+"%",Plus(b.Scaled(e.sharp)));
        if(!progress.Paid("stars",q.id))Line(T("Three stars for the first time","Три звезды впервые"),Plus(e.stars));
        Line(q.goal=="boss"?T("Flies and the boss","Мухи и босс"):q.nests>0?T("Flies and nests","Мухи и гнёзда"):T("Destroyed flies","Уничтожение мух"),T("by the result","по результату"));
        string note=T("Difficulty: ","Сложность: ")+Named(config.balance.grades[grade])+". "+T("Single rewards do not depend on it.","Разовые награды от неё не зависят.");
        if(b.part<1)note+=" "+T("Usual coins are fewer until tomorrow: a lot has been earned today.","Обычных монет до завтра меньше: сегодня уже заработано много.");
        Label(At(436,636,800,84),note,Pt(23),HudTheme.Second,true);
        if(Tile(At(636,738,400,94),T("Clear","Понятно"),38,true))sheet=Sheet.None;
    }
    void MissionSheet(Quest q){
        var best=progress.Of(q.id);int stars=progress.Stars(q.id);
        var art=At(222,116,430,718);Fill(art,MenuArt.Mission(chosen),white);
        Say(At(684,112,760,74),Name(q).ToUpperInvariant(),54,white,false,true);
        Label(At(684,188,760,104),T(q.briefEn,q.briefRu),Pt(29),HudTheme.Second);
        int row=0;void Line(string name,string value){float y=300+row++*54;Say(At(684,y,250,48),name,26,HudTheme.Highlight,false);Say(At(944,y,500,48),value,28,white,false);}
        Line(T("Goal","Цель"),Aim(q));
        if(q.goal=="boss")Line(T("Boss","Босс"),Name(q));else if(q.champion>0){var b=config.balance.breeds[q.champion-1];Line(T("Leader","Вожак"),T(b.en,b.ru));}
        if(q.Rooms>1)Line(T("Rooms or stages","Комнат или этапов"),q.Rooms.ToString());
        if(q.silent)Line(T("Special","Особенность"),T("No signs, only the sound","Без указателей, только звук"));
        Line(T("Difficulty","Сложность"),Named(config.balance.grades[grade]));
        Line(T("Reward","Награда"),Plus(Forecast(q,grade).Total)+T(" coins for the victory"," монет за победу"));
        Line(T("Best result","Лучший результат"),best==null?T("not played yet","ещё не пройдено"):stars+"/3     "+Sum(best.best)+T(" points"," очков"));
        Stars(At(684,632,190,60),stars);Label(At(890,622,554,80),T("Victory, half of the health, accuracy ","Победа, половина здоровья, точность ")+q.accuracy+"%",Pt(26),HudTheme.Second);
        if(Tile(At(684,730,240,98),T("Close","Закрыть"),34))sheet=Sheet.None;
        else if(Tile(At(944,730,500,98),T("Play","Играть"),46,true)){sheet=Sheet.None;Launch(q);}
    }
}
