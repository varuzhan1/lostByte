using System;
using System.Collections.Generic;
using UnityEngine;
using Rift;

// The page after a solo game: where the coins come from, their way to the balance, the score, what to do next.
// The coins are credited before the page appears (Settled); the button and the flight only show it.
public partial class Arena {
    class Gained { public string sign,name;public int n; }
    readonly List<Gained> gained=new List<Gained>();
    int gainedAll;
    float claimAt=-1;                     // the coins are on their way since then; -1: they wait
    float shownAt;
    bool claimed;
    const float Flight=1.0f;
    void Gain(string sign,string name,int n){if(n!=0)gained.Add(new Gained{sign=sign,name=name,n=n});}
    // Only sources that have given something. Together the lines are exactly what the wallet has got.
    void Gather(Income got){
        gained.Clear();var b=got.bill;
        Gain("Bug",T("Flies","Мухи"),b.flies);Gain("Nest",T("Nests","Гнёзда"),b.nests);Gain("Crown",T("Bosses","Боссы"),b.bosses);Gain("Loop",T("Waves","Волны"),b.waves);Gain("Bio",T("Rare mutations","Редкие мутации"),b.twists);
        Gain("Flag",T("Mission","Задание"),b.first+b.again);Gain("Target",T("Accuracy","Точность"),b.sharp);Gain("Shield",T("Without a bite","Без укусов"),b.clean);Gain("Star",T("Three stars","Три звезды"),b.stars);Gain("Bio",T("Clean room","Чистая комната"),b.cure);Gain("Clock",T("Quick cleaning","Быстрая зачистка"),b.fast);Gain("Eye",T("New species","Новый вид"),b.finds);
        if(b.Extra!=0)Gain("Speed",b.part<1?T("Difficulty and day","Сложность и день"):T("Difficulty x","Сложность x")+(b.part<1?"":Number((float)b.factor)),b.Extra);
        Gain("Flag",T("Chapter","Глава"),b.chapter);Gain("Crown",T("Campaign","Кампания"),b.campaign);
        int tasks=got.coins-b.Total,honours=0;foreach(var h in got.honours)honours+=h.coins;
        int week=0;foreach(var d in got.trials)week+=life.Find(d.id).coins;Gain("Day",T("Tasks of the day","Задания дня"),tasks-week);Gain("Loop",T("Trial of the week","Испытание недели"),week);Gain("Check",T("Achievements","Достижения"),honours);
        gainedAll=0;foreach(var g in gained)gainedAll+=g.n;
        owed=gainedAll;claimAt=-1;claimed=gainedAll<=0;shownAt=0;
    }
    float RowsDone=>.25f+gained.Count*.10f;
    void Claim(){if(claimAt>=0||claimed)return;claimAt=Time.unscaledTime;Sfx(Fx.Coin);Feel(Haptic.Light);if(Calm)Landed();}
    void Landed(){claimed=true;owed=0;claimAt=claimAt<0?0:claimAt;}
    void ResultPage(){
        if(shownAt==0)shownAt=Time.unscaledTime;
        float t=Calm?99:Time.unscaledTime-shownAt;var m=mission;bool won=result>0,far=solo.campaign;
        Box(Whole,night,.90f);
        Mark(At(60,58,360,78));
        string head=!far?won?T("Training passed","Тренировка пройдена"):T("Time is up","Время вышло"):won?m!=null?T("Mission complete","Задание выполнено"):T("Victory!","Победа!"):m!=null&&m.Endless&&m.wave>1?T("You held out ","Ты продержался ")+Minutes(m.tick/Match.Rate):"GAME OVER";
        Say(At(440,48,800,70),head,60,won?HudTheme.Highlight:white,true,true);
        Say(At(440,118,800,36),m!=null?Name(m.quest)+(m.quest.Extra?"":"     "+Dots(m.Stars))+"     "+Named(m.grade):far?T("Fly swarm","Атака мух")+"     "+Named(solo.grade):T("Hits needed: ","Нужно попаданий: ")+config.balance.trainingGoal,26,HudTheme.Second);
        if(far&&Balance(At(1290,54,327,92))){}
        // Lines on the left: they come one after another.
        float all=532,step=Mathf.Min(96,all/Mathf.Max(1,gained.Count)),y0=180+(all-step*gained.Count)/2;int sum=0;
        for(int i=0;i<gained.Count;i++){
            var g=gained[i];float come=Mathf.SmoothStep(0,1,(t-.15f-i*.10f)*6);if(come<=0)continue;sum+=Mathf.RoundToInt(g.n*come);
            var r=At(55-24*(1-come),y0+i*step,690,step-10);Card(r,false,come);var c=white;c.a=come;
            Sign(new Rect(r.x+r.height*.3f,r.y+r.height*.12f,r.height*.76f,r.height*.76f),g.sign,c);
            Say(new Rect(r.x+r.height*1.5f,r.y,r.width*.62f-r.height*.6f,r.height),g.name,32,c,false);
            Say(new Rect(r.x+r.width*.72f,r.y,r.width*.24f,r.height),Plus(g.n),38,c);
        }
        float right=far?At(860,0,0,0).x:At(120,0,0,0).x;
        if(gained.Count>0){
            float open=Mathf.SmoothStep(0,1,(t-RowsDone+.1f)*5);var line=white;line.a=open;
            float h=At(0,0,0,Mathf.Max(150,step*gained.Count-10)).height;var mid=At(760,0,70,0);Pic(new Rect(mid.x,At(0,460,0,0).y-h/2,mid.width,h),MenuArt.Sign("Brace"),line);
            var box=At(860,205,757,178);Card(box,true);
            float size=box.height*1.05f,turns=Calm?0:claimAt>=0&&!claimed?(Time.unscaledTime-claimAt)*1.6f:Mathf.Max(0,1-(t-RowsDone)*1.2f);
            float up=Mathf.SmoothStep(0,1,(t-.1f)*4);SpinCoin(new Rect(box.x+box.width*.07f,box.center.y-size/2,size,size),turns,new Color(1,1,1,up));
            Say(new Rect(box.x+box.width*.36f,box.y,box.width*.58f,box.height),Plus(t>RowsDone?gainedAll:sum),112,HudTheme.Highlight,true,true);
        }else if(far)Say(At(55,380,690,80),T("No coins this time","В этот раз без монет"),34,HudTheme.Second);
        // The score, the experience and the records stay apart from the coins.
        int f=0;float top=gained.Count>0?410:220,cell=far?252:470;
        void Mini(string name,string value){float x=(far?860:120)+f%3*cell,y=top+f/3*94;f++;Say(At(x,y,cell-14,30),name,22,HudTheme.Highlight,false);Say(At(x,y+30,cell-14,50),value,40,white,false,true);}
        Mini(T("SCORE","ОЧКИ"),Sum(score));Mini(T("BEST RESULT","ЛУЧШИЙ РЕЗУЛЬТАТ"),Sum(record));
        if(m==null)Mini(T("FLIES DESTROYED","УНИЧТОЖЕНО МУХ"),Sum(solo.kills));else if(m.Endless)Mini(T("WAVE","ВОЛНА"),Say(m.wave));else Mini(T("GOAL","ЦЕЛЬ"),m.Progress+" / "+m.Total);
        if(m==null&&far)Mini(T("LEVEL REACHED","ДОСТИГНУТ УРОВЕНЬ"),solo.level+" / "+solo.Levels);
        else if(m==null)Mini(T("HITS","ПОПАДАНИЯ"),hits+" / "+shots);else Mini(T("EXPERIENCE","ОПЫТ"),Plus(income!=null?income.total:0));
        Mini(T("ACCURACY","ТОЧНОСТЬ"),100*hits/Mathf.Max(shots,1)+"%");Mini(T("BEST STREAK","ЛУЧШАЯ СЕРИЯ"),Say(solo.best));
        if(newBest)Say(At(860,600,460,46),T("New record!","Новый рекорд!"),38,HudTheme.Highlight,false,true);
        if(clipReady&&Recorder.Ready&&Tile(At(1335,596,282,56),T("Watch the video","Смотреть видео"),24))Recorder.Preview();
        if(far)Label(At(860,655,757,56),Paid(),Pt(21),HudTheme.Second);
        Say(At(55,722,1562,34),News(),24,HudTheme.Highlight);
        Buttons(t);Stream();
        // A tap anywhere: everything stands where it belongs.
        if(t<RowsDone&&far&&order==null&&GUI.Button(Whole,GUIContent.none,GUIStyle.none))shownAt=Time.unscaledTime-RowsDone-.2f;
        else if(claimAt>=0&&!claimed&&GUI.Button(Whole,GUIContent.none,GUIStyle.none))Landed();
    }
    void Buttons(float t){
        var m=mission;var e=shop.economy;
        if(!claimed){
            if(claimAt>=0)return;
            // The usual reward never depends on a video.
            string token="match:"+solo.run;int plus=income==null?0:progress.VideoCoins(e,"match",income.bill.Usual);bool video=plus>0&&Offers("match")&&!progress.Granted(token);
            if(Tile(At(55,765,video?1030:1562,120),T("COLLECT","ЗАБРАТЬ"),56,true)){Claim();return;}
            if(video&&Tile(At(1115,765,502,120),"▶ "+Plus(plus),50))Watch("match",income.bill.Usual,token,n=>{Gain("Play",T("Video","Видео"),n);gainedAll+=n;owed+=n;shownAt=Time.unscaledTime-99;});
            return;
        }
        int at=m==null?-1:Array.IndexOf(story.quests,m.quest);bool next=result>0&&at>=0&&at+1<story.quests.Length&&progress.Open(story.quests,at+1),can=solo.campaign&&Affords(weapon);
        int count=2+(next?1:0)+(solo.campaign?1:0),i=0;float w=(1562-20*(count-1))/count;Rect Place()=>At(55+i++*(w+20),765,w,120);
        if(next&&Tile(Place(),T("Next mission","Следующее задание"),36,true)){ClearUnits();Choose(at+1);Launch(story.quests[chosen]);return;}
        if(Tile(Place(),T("Play again","Играть заново"),36,!next)){ClearUnits();Calibrate(solo.campaign);return;}
        if(Tile(Place(),m==null?T("Main menu","Главное меню"):m.quest.Extra?T("Modes","Режимы"):T("Missions","Задания"),36)){ExitGame();return;}
        if(solo.campaign&&Tile(Place(),can?T("Improvement ready","Доступно улучшение"):T("Shop","Магазин"),32)){viewing=weapon;var s=can?Shelf.Parts:Shelf.Guns;ExitGame();OpenStore(s,Page.Home);}
    }
    // A few coins on their way from the sum to the balance; the number there grows while they arrive.
    void Stream(){
        if(claimAt<0||claimed)return;
        float t=Time.unscaledTime-claimAt;var a=At(960,294,0,0);var b=At(1335,100,0,0);const int coins=9;int came=0;
        for(int i=0;i<coins;i++){
            float k=Mathf.Clamp01((t-i*.045f)/(Flight-coins*.045f));if(k<=0)continue;if(k>=1){came++;continue;}
            float s=k*k*(3-2*k),bow=Mathf.Sin(k*Mathf.PI),size=Mathf.Lerp(54,24,s);
            float x=Mathf.Lerp(a.x,b.x,s)+bow*(i%3-1)*26,y=Mathf.Lerp(a.y,b.y,s)-bow*(18+i%4*13);
            SpinCoin(new Rect(x-size/2,y-size/2,size,size),t*1.7f+i*.13f,white);
        }
        owed=gainedAll-gainedAll*came/coins;
        if(t>=Flight){Landed();Feel(Haptic.Light);}
    }
}
