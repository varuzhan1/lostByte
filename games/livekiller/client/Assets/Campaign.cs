using UnityEngine;
using System.Collections.Generic;
using Rift;

// The story: the page of a chapter, the goal on the screen of a mission, its result and the saved progress.
public partial class Arena {
    Story story;
    Progress progress;
    Quest quest;                 // the chosen mission; null in the free modes
    int chosen,sign;      // sign: the wave or the phase that has been announced
    bool fitted;
    float learnAt;
    Mission mission=>solo as Mission;
    string SavePath=>System.IO.Path.Combine(Application.persistentDataPath,"progress.json");
    void LoadStory(){
        story=JsonUtility.FromJson<Story>(Resources.Load<TextAsset>("Story").text);
        shop=JsonUtility.FromJson<Shop>(Resources.Load<TextAsset>("Shop").text);
        progress=Progress.Load(SavePath,s=>JsonUtility.FromJson<Progress>(s));
        LoadLife();progress.Settle(story,shop,life);progress.Dawn(Now);Tune();Keep();Log("session");OpenCloud();
        // An old version kept the choice in the settings. It stays when its mission has been won.
        if(string.IsNullOrEmpty(progress.gun))progress.gun=Story.Id(Mathf.Clamp(PlayerPrefs.GetInt("gun",Emitter.Swatter),0,Emitter.Swatter));
        weapon=viewing=progress.Chosen(story);
        rig.paint=Painted;
        while(chosen+1<story.quests.Length&&progress.Open(story.quests,chosen+1))chosen++;
    }
    string Name(Quest q)=>T(q.en,q.ru);
    string Aim(Quest q)=>q.goal=="hunt"?T("Destroy the flies: ","Уничтожь мух: ")+(solo!=null&&mission!=null&&mission.quest==q?solo.grade:Hard).Count(q.level.flies):
        q.goal=="source"?T("Find the source: ","Найди источник: ")+q.nests:
        q.goal=="nests"?T("Destroy the nests: ","Уничтожь гнёзда: ")+q.nests:
        q.goal=="endless"?T("Hold out as long as you can","Продержись как можно дольше"):q.goal=="defend"?T("Save the cake. Waves: ","Сохрани торт. Волны: ")+q.waves.Length:
        q.goal=="waves"?T("Survive the waves: ","Отрази волны: ")+q.waves.Length:q.Extra?T("Bring down the Queen in time","Победи Королеву, пока есть время"):T("Defeat: ","Победи: ")+Name(q);
    static string Dots(int stars)=>stars>=3?"★★★":stars==2?"★★☆":stars==1?"★☆☆":"☆☆☆";
    void StoryPage(){
        int chapter=story.quests[chosen].chapter,row=0;
        Header(T("Chapter ","Глава ")+chapter+". "+(ru?story.chaptersRu:story.chaptersEn)[chapter-1]);
        for(int i=0;i<story.quests.Length;i++){
            var q=story.quests[i];if(q.chapter!=chapter)continue;
            bool open=progress.Open(story.quests,i);
            var r=new Rect(50,142+row++*49,400,43);
            if(Btn(r,open?q.id+".  "+Name(q)+"   "+Dots(progress.Stars(q.id)):q.id+".  "+T("Locked","Закрыто"),i==chosen)&&open)chosen=i;
        }
        for(int n=1;n<=story.chaptersEn.Length;n++){
            int first=System.Array.FindIndex(story.quests,q=>q.chapter==n);
            if(Btn(new Rect(50+(n-1)*135,398,130,49),T("Chapter ","Глава ")+n,n==chapter)&&n!=chapter){
                if(progress.Open(story.quests,first)){chosen=first;while(chosen+1<story.quests.Length&&story.quests[chosen+1].chapter==n&&progress.Open(story.quests,chosen+1))chosen++;}
                else note=Time.unscaledTime+2.5f;
            }
        }
        var c=story.quests[chosen];var best=progress.Of(c.id);
        Title(new Rect(480,140,430,40),Name(c),27,white,false);
        Label(new Rect(480,182,430,58),T(c.briefEn,c.briefRu),18,white);
        Label(new Rect(480,236,430,26),Aim(c),18,cyan);
        Label(new Rect(480,262,430,40),T("Stars: victory, half of the health, accuracy ","Звёзды: победа, половина здоровья, точность ")+c.accuracy+"%",15,white);
        if(Time.unscaledTime<note)Label(new Rect(480,298,430,24),T("Win the chapter before to open this one","Пройди предыдущую главу, чтобы открыть эту"),15,orange);
        else Label(new Rect(480,298,430,24),T("Stars ","Звёзды ")+progress.AllStars+" / "+3*story.quests.Length+(best!=null?"     "+T("Best ","Рекорд ")+best.best:"")+(c.Rooms>1?"     "+T("Rooms or stages: ","Комнат или этапов: ")+c.Rooms:""),15,cyan);
        for(int i=0;i<config.balance.grades.Length;i++)if(Btn(new Rect(480+i*145,354,140,38),Named(config.balance.grades[i]),i==grade))Grade(i);
        if(Btn(new Rect(480,398,250,49),T("Start","Начать"),true)){quest=c;Calibrate(true);}
        Back();
    }
    void StartMission(){
        solo=new Mission(quest,tuned,config.balance,null,++games*7919+System.Environment.TickCount,Hard,weapon);
        mission.zones.Confirm(0,0,0);      // the place where the player stands now is the first room
        fitted=!feed.Spatial;mission.bare=feed.Spatial;sign=0;levelAt=Time.time;
    }
    Covers covers;
    Probe feel;
    // Called in every frame of a game: the walls of the real room, and the course of a mission.
    void Lead(){
        // The planes grow while the player looks around, so they are read again and again.
        if(feed.Spatial&&Time.time>=learnAt){
            bool begins=learnAt==0;learnAt=Time.time+(begins?.4f:2);
            var room=begins?null:feed.Room();      // the first moment still has the old middle
            if(room!=null){
                if(mission==null)solo.walls=room;
                else if(!fitted){mission.Refit(room);fitted=true;}
                else mission.Learn(room);
                // Real things hide the flies that are behind them: the relief where there is one, otherwise the planes.
                if(!covers)covers=Covers.Make();if(feed.Relief)covers.Clear();else covers.Show(solo.walls);
            }
        }
        if(feel==null)feel=feed.Touch;
        solo.probe=feed.Relief?feel:null;solo.senseEvery=effective==0?18:10;      // a slow phone asks half as often
        var m=mission;if(m==null)return;
        int now=m.quest.Waves?m.wave:m.quest.goal=="boss"?m.phase+1:1;
        if(sign!=now){if(sign>0){Sfx(Fx.Level);Feel(Haptic.Event);}sign=now;levelAt=Time.time;}
    }
    void Keep(){progress.Save(SavePath,p=>JsonUtility.ToJson(p));}
    // ---------- weapons that belong to the player ----------
    int reward=-1,viewing;       // the weapon that has just been bought; the one that is looked at
    float rewardFrom,note;
    bool opened;
    bool Owns(int gun)=>progress.Has(story,gun);
    int Following(int gun){
        if(hunting)return Hunt.Kit[(System.Array.IndexOf(Hunt.Kit,gun)+1)%Hunt.Kit.Length];
        if(!duel)return progress.After(story,gun,config.weapons.Length);
        for(int i=1;i<=10;i++)if(Owns((gun+i)%10))return (gun+i)%10;      // a duel knows only the ten weapons with cartridges
        return 0;
    }
    void Take(int gun){if(!Owns(gun))return;weapon=viewing=gun;progress.gun=Story.Id(gun);Keep();}
    void Rewards(){
        rig.closed=page==Page.Reward&&Time.unscaledTime-rewardFrom<OpenAt;
        Hands.Wear(page==Page.Gloves?fitting:progress.Glove(shop));
        rig.middle=page==Page.Reward;if(!rig.middle)rig.lit=0;
        rig.stage=page==Page.Gear||page==Page.Store&&shelf!=Shelf.Coins;
        if(rig.stage){
            // The weapon stands on the podium of the laboratory, in the arsenal beside the list.
            var r=page==Page.Gear?At(520,175,1040,380):shelf==Shelf.Parts?At(300,250,820,440):At(420,245,830,440);
            rig.place=new Rect((origin.x+r.x*scale)/Screen.width,1-(origin.y+r.yMax*scale)/Screen.height,r.width*scale/Screen.width,r.height*scale/Screen.height);
            rig.bright=page==Page.Gear?.42f:1;
        }
        if(page==Page.Reward&&!opened&&Time.unscaledTime-rewardFrom>=OpenAt){opened=true;Sfx(Fx.Unlock);Feel(Haptic.Victory);}
    }
    // A weapon that has just been bought.
    void Unveil(int gun){reward=gun;rewardBack=page;page=Page.Reward;rewardFrom=Time.unscaledTime;opened=false;sound.Prepare(gun);}
    const float OpenAt=1.25f;      // the lock shakes, opens and goes away
    void RewardPage(){
        float t=Time.unscaledTime-rewardFrom;var g=config.weapons[reward];
        var full=new Rect(-origin.x/scale,-origin.y/scale,Screen.width/scale,Screen.height/scale);
        // Light of a studio behind the weapon: a soft green spot on the dark.
        float lit=Mathf.SmoothStep(0,1,(t-OpenAt)*1.6f);
        rig.lit=.12f+.55f*lit;
        if(t<OpenAt+.55f){
            float open=Calm?t>=OpenAt?1:0:Mathf.SmoothStep(0,1,(t-OpenAt+.25f)*4),gone=Mathf.Clamp01((t-OpenAt-.15f)*3.2f);
            float shake=Calm||t<.45f||t>OpenAt-.25f?0:4*Mathf.Sin(t*58)*(t-.45f);
            float show=Mathf.SmoothStep(0,1,t*2.6f)*(1-gone);
            Pic(new Rect(480-64+shake,150-34*open,128,128),shackle,new Color(1,1,1,show));
            Pic(new Rect(480-64+shake,150,128,128),lockArt,new Color(1,1,1,show));
        }
        if(t<.5f)Box(full,ink,1-t*2);
        if(t>=OpenAt){
            var a=white;a.a=lit;var b=cyan;b.a=lit;
            Title(new Rect(80,40,800,48),T("NEW WEAPON","НОВОЕ ОРУЖИЕ"),32,b);
            Title(new Rect(80,300,800,50),g.title,38,a);
            Label(new Rect(80,346,800,26),Facts(g),16,a,true);
        }
        if(Btn(new Rect(262,390,212,52),T("Equip","Экипировать"),true)){Take(reward);Leave();return;}
        if(Btn(new Rect(486,390,212,52),T("Continue","Продолжить")))Leave();
    }
    Page rewardBack;
    void Leave(){
        page=rewardBack;viewing=reward;reward=-1;Face();
    }
    string Facts(Emitter g)=>g.mode==FireMode.Swing?T("Damage ","Урон ")+g.power+T("     Reach 1.4 m     No cartridges","     Дальность 1,4 м     Без патронов"):
        T("Damage ","Урон ")+g.power+T("     Shots per minute ","     Выстрелов в минуту ")+Mathf.RoundToInt(7200f/g.cooldown)+T("     Magazine ","     Магазин ")+g.magazine;
    string Called(int gun)=>gun==Emitter.Swatter?T("Fly Swatter","Мухобойка"):config.weapons[gun].title;
    string Task(Mission m)=>Say(m.quest.goal=="hunt"?T("Flies ","Мухи "):m.quest.Waves?T("Waves ","Волны "):m.quest.goal=="source"?T("Sources ","Источники "):m.quest.goal=="nests"?T("Nests ","Гнёзда "):T("Phase ","Фаза "),
        m.quest.goal=="boss"?Mathf.Min(3,m.phase+1):m.Progress,Of(m.Total));
    void MissionHud(){
        var m=mission;
        if(m.boss!=null){
            Gauge(new Rect(Mid-150,Under+2,300,7),(float)Mathf.Max(0,m.boss.hp)/m.boss.full,m.boss.open?cyan:orange);
            string trick=Trick(m);Shade(new Rect(Mid-150,Under+10,300,18),trick??(m.boss.open?T("The shell is open: strike!","Панцирь раскрыт: бей!"):Task(m)),13,m.act==Mission.Flank||m.spits.Count>0?orange:m.boss.open?cyan:white);
        }else{
            if(!m.Endless)Gauge(new Rect(Mid-80,Under+3,160,5),(float)m.Progress/m.Total,cyan);
            Shade(new Rect(Mid-140,Under+(m.Endless?3:9),280,18),m.Endless?Say(T("Wave ","Волна "),m.wave):Task(m),14,white);
        }
        // Beside a living boss the swarm is only its help: without it there is nothing to count.
        // How many are left is told when it changes and at the end; the rest of the time the line is not there.
        if(m.Left!=toldLeft||m.stage!=toldStage){toldLeft=m.Left;toldStage=m.stage;toldAt=Time.time;}
        float t=Time.time-levelAt;bool wave=sign>1&&t>=0&&t<=Opening;
        if(!wave&&(m.Left<=3||Time.time-toldAt<4)&&(m.boss==null||m.boss.hp<=0||m.Left>0))Shade(new Rect(Mid-150,Under+(m.boss!=null?28:26),300,18),Say(T("Left here: ","Осталось здесь: "),m.Left)+(m.Rooms>1?Say(T("     Room ","     Комната "),m.stage,Of(m.Rooms)):""),12,m.Left<=1?cyan:white);
        CakeHud();
        if(m.Away){
            var z=m.zones.active;Pic(new Rect(230,140,500,70),bar,new Color(ink.r,ink.g,ink.b,.55f));
            Shade(new Rect(230,146,500,32),T("You have left the place of the fight","Ты вышел из места боя"),20,orange);
            Shade(new Rect(230,178,500,26),T("Everything waits. Come back calmly.","Всё ждёт. Спокойно вернись."),15,white);
            Arrow(new Vector3((float)z.x,(float)z.y,(float)z.z),false);return;
        }
        const float length=Opening;
        if(t<0||t>length)return;
        float show=Mathf.SmoothStep(0,1,t*4)*Mathf.SmoothStep(0,1,(length-t)*3);
        // The next wave comes in the middle of a fight: a small line under the goal, never over the reticle.
        if(wave){
            var name=white;name.a=show;var why=cyan;why.a=show;
            Shade(new Rect(Mid-200,Under+28,400,34),m.quest.Waves?Say(T("Wave ","Волна "),sign):Say(T("Phase ","Фаза "),sign),24,name,true);
            Shade(new Rect(Mid-200,Under+60,400,22),m.quest.goal=="boss"?m.quest.mutant?T("It becomes faster","Он становится быстрее"):T("She calls the swarm","Она зовёт рой"):T("They come again","Они возвращаются"),14,why);return;
        }
        Pic(new Rect(480-330*show,136,660*show,122),bar,new Color(ink.r,ink.g,ink.b,.34f*show));
        var head=white;head.a=show;var low=cyan;low.a=show;
        Shade(new Rect(150,150,660,54),Name(m.quest),38,head,true);
        Shade(new Rect(150,210,660,28),Aim(m.quest),18,low);
    }
    int toldLeft=-1,toldStage;float toldAt=-9;
    // An arrow at the edge of the screen: an attack from outside the view, the Queen, a nest after some time of searching,
    // and the nearest fly when none is in sight. It shows the side only; the player aims.
    void Arrows(){
        var m=mission;if(m!=null&&m.Away)return;bool any=false;Transform lost=null;float near=1e9f;
        foreach(var pair in actors){
            var u=pair.Key;if(u.stage==Stage.Spawn)continue;
            Vector3 at=pair.Value.transform.position,s=view.WorldToScreenPoint(at);
            if(s.z>0&&s.x>0&&s.x<Screen.width&&s.y>0&&s.y<Screen.height){any=true;continue;}
            bool danger=u.stage==Stage.Warn||u.stage==Stage.Attack;
            if(danger||u.kind==Mission.Queen||u.kind==Mission.Nest&&m!=null&&!m.quest.silent&&(m.quest.goal=="nests"||u.age>120*9))Arrow(at,danger);
            else if(u.kind<Mission.Nest&&(at-transform.position).sqrMagnitude<near){near=(at-transform.position).sqrMagnitude;lost=pair.Value.transform;}
        }
        if(!any&&lost&&!(m!=null&&m.quest.silent&&m.Left>1))Arrow(lost.position,false);
    }
    void Arrow(Vector3 at,bool danger){
        float half=Screen.width*.5f/scale;Vector3 p=Quaternion.Inverse(transform.rotation)*(at-transform.position);
        if(p.z>0&&Mathf.Abs(p.x)<p.z*.35f){Shade(new Rect(464,p.y>0?112:300,32,30),p.y>0?"▲":"▼",24,danger?orange:cyan);return;}
        bool right=p.x>0;float x=right?Mathf.Min(925,480+half-44):Mathf.Max(3,480-half+8);
        Shade(new Rect(x,205,36,44),right?"►":"◄",danger?34:27,danger?orange:cyan);
    }
}
