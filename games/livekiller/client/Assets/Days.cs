using System;
using UnityEngine;
using Rift;

// What brings a player back: the tasks and the present of a day, honours, titles, the other modes, the thing to defend.
public partial class Arena {
    Life life;
    Story modes;
    Journal journal=new Journal();
    int mode;                    // the chosen mode in the list
    float dawnAt;
#if UNITY_EDITOR||LK_CAPTURE||LK_PREVIEW||LK_HARNESS
    public static DateTime? clock;      // a fixed day for pictures and checks
    DateTime Now=>clock??DateTime.Now;
#else
    DateTime Now=>DateTime.Now;
#endif
    string JournalPath=>System.IO.Path.Combine(Application.persistentDataPath,"journal.json");
    void LoadLife(){
        life=JsonUtility.FromJson<Life>(Resources.Load<TextAsset>("Life").text);
        modes=JsonUtility.FromJson<Story>(Resources.Load<TextAsset>("Modes").text);
        try{if(System.IO.File.Exists(JournalPath))journal=JsonUtility.FromJson<Journal>(System.IO.File.ReadAllText(JournalPath))??new Journal();}catch(Exception){journal=new Journal();}
    }
    void Log(string name,int value=0,string text=""){
        if(!journal.Write(name,DateTime.UtcNow,value,text))return;
        try{System.IO.File.WriteAllText(JournalPath,JsonUtility.ToJson(journal));}catch(Exception){}
    }
    // ---------- the server, when there is one ----------
    Cloud cloud;
    void OpenCloud(){
        cloud=config.cloud?Cloud.Open(config.endpoint):null;if(cloud==null)return;
        cloud.key=PlayerPrefs.GetString("cloudKey");cloud.revision=PlayerPrefs.GetInt("cloudRevision");StartCoroutine(Share(null));
    }
    System.Collections.IEnumerator Share(Mission m){
        if(cloud==null)yield break;
        yield return cloud.Sync(progress,p=>{progress=p;progress.Settle(story,shop,life);Tune();Keep();});
        if(m!=null)yield return cloud.Send(m,grade);
        PlayerPrefs.SetString("cloudKey",cloud.key);PlayerPrefs.SetInt("cloudRevision",cloud.revision);PlayerPrefs.Save();
    }
    // A new day may begin while the game is open.
    void Dawn(){
        if(Time.unscaledTime<dawnAt)return;dawnAt=Time.unscaledTime+2;
        if(progress.Dawn(Now))Keep();
    }
    bool Unlocked(Quest q)=>string.IsNullOrEmpty(q.after)||progress.Stars(q.after)>0;
    string TitleName{get{var t=life.titles[progress.Career()];return T(t.en,t.ru);}}
    // What is special today, except for a training.
    void Celebrate(){
        if(!solo.campaign)return;
        if(quest==null||quest.id!="1-1")solo.fest=life.Today(Now);
        int had=progress.pack;progress.Equip(solo);if(progress.pack!=had)Keep();
        mendSeen=0;Log("game",grade,quest!=null?quest.id:"swarm");
    }
    // ---------- the page of the modes ----------
    void ModesPage(){
        Header(T("Modes","Режимы"));
        for(int i=0;i<modes.quests.Length;i++){
            var q=modes.quests[i];bool open=Unlocked(q);var r=new Rect(50,142+i*52,400,45);
            if(Btn(r,open?Name(q):Name(q)+"   ("+T("locked","закрыто")+")",i==mode))mode=i;
        }
        if(HuntReady&&Btn(new Rect(50,142+modes.quests.Length*52,400,45),T("Duel: two rooms, one hunt","Дуэль: две комнаты, одна охота"))){OpenHunt();return;}
        var c=Special(modes.quests[mode]);var best=progress.Of(c.mode,false);
        Title(new Rect(480,140,430,40),Name(c),27,white,false);
        Label(new Rect(480,182,430,58),T(c.briefEn,c.briefRu),18,white);
        Label(new Rect(480,244,430,26),best==null?T("No record yet","Рекорда пока нет"):T("Record: ","Рекорд: ")+best.score+(c.goal=="endless"?T("     Wave ","     Волна ")+best.waves+"     "+Minutes(best.seconds):""),17,cyan);
        var f=life.Today(Now);if(f!=null)Label(new Rect(480,272,430,26),T("Today: ","Сегодня: ")+T(f.en,f.ru),16,orange);
        for(int i=0;i<config.balance.grades.Length;i++)if(Btn(new Rect(480+i*145,346,140,42),Named(config.balance.grades[i]),i==grade))Grade(i);
        if(Unlocked(c)){if(Btn(new Rect(480,398,250,49),T("Start","Начать"),true)){quest=c;Calibrate(true);}}
        else Label(new Rect(480,300,430,40),T("Opens after the mission ","Откроется после задания ")+c.after,17,orange);
        Back();
    }
    // In the week of its trial the boss hunt has another boss, and says so.
    Quest Special(Quest c){
        var q=progress.Special(c);if(q==c)return c;var b=config.balance.breeds[q.champion-1];
        q.en=c.en+": "+b.en;q.ru=c.ru+": "+b.ru;q.briefEn="Boss of the week. Its flies come first, then the big one.";q.briefRu="Босс недели. Сначала рой, затем он сам.";return q;
    }
    string Minutes(int s)=>s/60+":"+(s%60).ToString("00");
    // ---------- the page of the day ----------
    string Reward(Present p){
        string s="";void Add(string x){s+=(s==""?"":" + ")+x;}
        if(p.coins>0)Add(p.coins+T(" coins"," монет"));if(p.xp>0)Add(p.xp+T(" XP"," опыта"));if(p.kits>0)Add(T("medkits: ","аптечки: ")+p.kits);
        if(p.tickets>0)Add(T("free improvement","улучшение даром"));if(p.skin>0&&progress.giftStep<life.week.Length)Add(T("a paint","раскраска"));return s;
    }
    string Wording(Duty d){var e=life.Find(d.id);if(e==null)return d.id;return T(e.en,e.ru)+(e.gun?Called(Mathf.Max(0,Story.Gun(d.gun))):"");}
    void Errand(Duty d,float y,float h=42){
        var e=life.Find(d.id);if(e==null)return;
        Nine(new Rect(50,y,490,h),plate,.9f);
        Say(new Rect(64,y+3,330,h-10),Wording(d),28,d.paid?cyan:white,false);
        Label(new Rect(402,y+2,130,h-9),d.paid?T("Done","Выполнено")+"  ✓":Mathf.Min(d.have,e.need)+" / "+e.need+"     +"+e.coins,14,d.paid?cyan:white);
        if(!d.paid)Pic(new Rect(508,y+h/2-11,16,16),MenuArt.Sign("CoinS"),white);
        Gauge(new Rect(64,y+h-6,462,3),(float)d.have/e.need,cyan);
    }
    void DayPage(){
        Header(T("Today","Сегодня"));
        var f=life.Today(Now);
        Label(new Rect(50,134,690,24),f!=null?T("Event: ","Событие: ")+T(f.en,f.ru):T("Three tasks, new ones every day","Три задания, каждый день новые"),16,f!=null?orange:white);
        for(int i=0;i<progress.duties.Count;i++){
            Errand(progress.duties[i],158+i*45);
        }
        Label(new Rect(50,293,490,20),T("Trials of the week, new ones on Monday","Испытания недели, новые в понедельник"),14,cyan);
        for(int i=0;i<progress.trials.Count;i++)Errand(progress.trials[i],313+i*41,38);
        int day=progress.giftStep%life.week.Length;bool can=progress.CanGift(Now);if(!can)day=(progress.giftStep-1)%life.week.Length;
        Label(new Rect(570,134,342,24),T("Present of the day ","Подарок дня ")+(day+1)+" / "+life.week.Length,16,cyan);
        for(int i=0;i<life.week.Length;i++){
            bool got=i<day||i==day&&!can;var r=new Rect(570,162+i*25,342,23);
            if(i==day)Box(r,cyan,.18f);
            Label(new Rect(578,r.y,330,23),(got?"✓  ":i+1+".  ")+Reward(life.week[i]),14,got?cyan:white);
        }
        if(can){if(Btn(new Rect(570,344,342,46),T("Take the present","Забрать подарок"),true))TakeGift();}
        else if(giftToken!=null&&giftCoins>0&&Offers("gift")&&!progress.Granted(giftToken)){if(Btn(new Rect(570,344,342,46),"▶  "+Plus(progress.VideoCoins(shop.economy,"gift",giftCoins))+T(" coins"," монет")))Watch("gift",giftCoins,giftToken,null);}
        else Label(new Rect(570,344,342,46),T("The next one tomorrow. A missed day loses nothing.","Следующий завтра. Пропущенный день ничего не отнимает."),14,white);
        Label(new Rect(316,398,410,24),T("All three tasks:  ","Все три задания:  ")+(progress.allPaid?"✓":Plus(shop.economy.allDuties)+T(" coins"," монет")),15,progress.allPaid?cyan:white);
        Label(new Rect(316,422,420,24),T("Coins ","Монеты ")+Sum(progress.Coins)+(progress.pack>0?T("      Medkits in the bag ","      Аптечки в сумке ")+progress.pack:"")+(progress.tickets>0?T("      Free improvements ","      Улучшения даром ")+progress.tickets:""),14,cyan);
        if(Btn(new Rect(50,398,250,49),T("Achievements","Достижения")))page=Page.Honours;
        Back();
    }
    string giftToken;int giftCoins;      // of the present that has just been taken: a video may add as much, up to its limit
    void TakeGift(){
        var p=progress.Gift(Now,shop);if(p==null)return;
        giftToken="gift:"+progress.giftDay;giftCoins=p.coins;
        Keep();Sfx(Fx.Level);Feel(Haptic.Victory);Log("gift",progress.giftStep);
    }
    // ---------- honours, the career ----------
    void HonoursPage(){
        int have=0;foreach(var h in life.honours)if(progress.honours.Contains(h.id))have++;
        Header(T("Achievements   ","Достижения   ")+have+" / "+life.honours.Length);
        var all=Even(new Rect(50,138,862,250));const float high=58,gap=6;
        honourRoll.area=all;honourRoll.most=(life.honours.Length+1)/2*(high+gap)-gap-all.height;GUI.BeginGroup(all);grouped=true;
        for(int i=0;i<life.honours.Length;i++){
            var h=life.honours[i];bool done=progress.honours.Contains(h.id);var r=new Rect(i%2*434,i/2*(high+gap)-honourRoll.at,428,high);if(r.y>all.height||r.y+high<0)continue;
            Card(r,done);int now=Mathf.Min(h.need,progress.Count(h.stat));
            Sign(new Rect(r.x+8,r.y+9,40,40),h.icon,done?HudTheme.Highlight:new Color(1,1,1,.55f));
            Say(new Rect(r.x+58,r.y+5,270,22),T(h.en,h.ru),32,done?cyan:white,false);
            Say(new Rect(r.x+58,r.y+26,270,18),T(h.noteEn,h.noteRu),24,HudTheme.Second,false);
            Label(new Rect(r.x+334,r.y+4,66,22),"+"+h.coins,15,done?cyan:white);Pic(new Rect(r.x+402,r.y+7,16,16),MenuArt.Sign("CoinS"),white);
            Label(new Rect(r.x+334,r.y+26,88,18),done?T("Received","Получено"):Sum(now)+" / "+Sum(h.need),12,done?cyan:HudTheme.Second);
            Gauge(new Rect(r.x+58,r.y+49,360,3),(float)now/h.need,cyan);
        }
        GUI.EndGroup();grouped=false;
        if(Btn(new Rect(50,398,250,49),T("Today","Сегодня")))page=Page.Day;
        if(Btn(new Rect(310,398,250,49),T("Bestiary","Бестиарий")))OpenZoo(Page.Honours);
        Back();
    }
    void ProfilePage(){
        int n=progress.Career();var now=life.titles[n];
        Header(TitleName);
        // A mark for every step of the career.
        for(int i=0;i<life.titles.Length;i++)Shade(new Rect(480+i*46,136,44,40),i<=n?"★":"☆",32,i==n?orange:i<n?cyan:white);
        Label(new Rect(50,140,400,24),T("Level ","Уровень ")+progress.Rank+T("     Experience ","     Опыт ")+Sum(progress.xp)+T("     Coins ","     Монеты ")+Sum(progress.Coins),16,cyan);
        Gauge(new Rect(50,167,400,7),(float)progress.RankPart,cyan);
        int hits=progress.Count("hits"),shots=progress.Count("shots");
        Label(new Rect(50,182,400,210),
            T("Flies destroyed   ","Уничтожено мух   ")+progress.kills+
            T("\nAccuracy   ","\nТочность   ")+100*hits/Mathf.Max(1,shots)+"%"+
            T("\nMissions   ","\nЗадания   ")+progress.Count("missions")+" / "+story.quests.Length+T("     Stars ","     Звёзды ")+progress.AllStars+
            T("\nBosses   ","\nБоссы   ")+progress.Count("bosses")+T("     Wins without a bite ","     Победы без укусов ")+progress.Count("clean")+
            T("\nLongest survival   ","\nДольше всего в «Выживании»   ")+Minutes(progress.Count("survive"))+
            T("\nWeapons   ","\nОружие   ")+progress.Arsenal(story,config.weapons.Length)+" / "+config.weapons.Length+T("     Skins of the chosen one ","     Скины выбранного ")+Paints()+" / "+shop.skins.Length+
            T("\nFly swarm: record   ","\n«Атака мух»: рекорд   ")+PlayerPrefs.GetInt("record1")+T(", level ",", уровень ")+PlayerPrefs.GetInt("level")+" / "+config.balance.levels.Length+
            T("\nTraining: record   ","\nТренировка: рекорд   ")+PlayerPrefs.GetInt("record0"),17,white);
        if(n+1<life.titles.Length){
            var t=life.titles[n+1];
            Label(new Rect(480,182,430,24),T("Next title: ","Следующее звание: ")+T(t.en,t.ru),17,cyan);
            Label(new Rect(480,206,430,70),T("Experience ","Опыт ")+Mathf.Min(t.xp,progress.xp)+" / "+t.xp+T("\nFlies ","\nМухи ")+Mathf.Min(t.kills,progress.kills)+" / "+t.kills+(t.bosses>0?T("\nBosses ","\nБоссы ")+Mathf.Min(t.bosses,progress.Count("bosses"))+" / "+t.bosses:""),16,white);
        }else Label(new Rect(480,182,430,24),T("The highest title","Высшее звание"),17,cyan);
        string marks="";foreach(var q in modes.quests){var m=progress.Of(q.mode,false);if(m!=null)marks+=(marks==""?"":"\n")+Name(q)+"   "+m.score+(q.goal=="endless"?T("   wave ","   волна ")+m.waves:"");}
        Label(new Rect(480,284,430,96),marks==""?T("The records of the modes will be here","Здесь будут рекорды режимов"):marks,16,white);
        if(Btn(new Rect(50,398,167,49),T("Achievements","Достижения")))page=Page.Honours;
        if(Btn(new Rect(223,398,167,49),T("Bestiary","Бестиарий"))){OpenZoo(Page.Profile);return;}
        if(config.diagnostics&&Btn(new Rect(396,398,167,49),T("Diagnostics","Диагностика"))){if(stats==null)CaptureStats();page=Page.Diagnostics;}
        if(Btn(new Rect(570,398,165,49),T("History","История")))OpenHistory();
        Back();
    }
    int Paints(){int n=0;foreach(var s in shop.skins)if(progress.Owns(s,weapon))n++;return n;}
    // The news of a finished game in one line, above its numbers.
    string News(){
        if(income==null)return "";
        string s="";void Add(string x){s+=(s==""?"":"     ")+x;}
        if(income.title>=0)Add(T("New title: ","Новое звание: ")+T(life.titles[income.title].en,life.titles[income.title].ru));
        foreach(var d in income.trials){var e=life.Find(d.id);Add(T("Trial of the week done  +","Испытание недели выполнено  +")+e.coins);}
        foreach(string id in income.found)foreach(var b in config.balance.breeds)if(b.id==id)Add(T("New in the bestiary: ","Новое в бестиарии: ")+T(b.en,b.ru));
        foreach(var d in income.duties){var e=life.Find(d.id);Add(T("Task of the day done  +","Задание дня выполнено  +")+e.coins);}
        if(income.honours.Count==1)Add(T("Achievement: ","Достижение: ")+T(income.honours[0].en,income.honours[0].ru));
        else if(income.honours.Count>1)Add(T("Achievements: +","Достижений: +")+income.honours.Count);
        return s;
    }
    // ---------- the game itself ----------
    GameObject cakeView;
    int mendSeen;
    void Extras(){
        var c=!duel&&mission!=null&&!mission.resting?mission.cake:null;bool on=c!=null&&(page==Page.Game||page==Page.Result);
        if(on&&!cakeView)cakeView=Forge.Cake();
        if(cakeView){
            if(cakeView.activeSelf!=on)cakeView.SetActive(on);
            if(on){
                cakeView.transform.position=new Vector3((float)c.x,(float)c.y,(float)c.z);
                cakeView.transform.localScale=new Vector3(1,.35f+.65f*Mathf.Clamp01((float)c.hp/c.full),1);      // what has been eaten is gone
                var stand=cakeView.transform.GetChild(0);stand.gameObject.SetActive(c.stand>0);
                stand.localScale=new Vector3(1,(float)c.stand/cakeView.transform.localScale.y,1);
            }
        }
        if(page!=Page.Game||duel||solo==null)return;
        if(solo.mended!=mendSeen){
            mendSeen=solo.mended;
            if(actors.TryGetValue(solo.mendFrom,out var a)&&actors.TryGetValue(solo.mendTo,out var b))Forge.Shot(a.transform.position,b.transform.position,true,Effects*.6f,false,true);
        }
    }
    void CakeHud(){
        var m=mission;
        if(m.cake==null)return;
        float part=(float)m.cake.hp/m.cake.full,t=Time.time-levelAt;
        if(sign<2||t>Opening){Shade(new Rect(Mid-150,Under+43,300,18),Say(T("Cake ","Торт "),Mathf.CeilToInt(part*100),"%"),14,part<.4f?orange:white);Gauge(new Rect(Mid-80,Under+62,160,6),part,part<.4f?orange:cyan);}
        if(!cakeView||!cakeView.activeSelf)return;
        // The way to the cake when it is out of sight and somebody eats it.
        bool eaten=false;foreach(var u in solo.units)if(u.eats&&u.stage==Stage.Rest)eaten=true;
        if(!eaten)return;
        Vector3 s=view.WorldToScreenPoint(cakeView.transform.position);
        if(s.z<=0||s.x<0||s.x>Screen.width)Arrow(cakeView.transform.position,true);
    }
    // Who attacks, told by a shape: nothing depends on colour or sound.
    static readonly string[] threat={"!","▲!","!!!","!","■!","+!","○!","▼▼!"};
    // ---------- a video of the own game ----------
    // The recorder belongs to iOS: it asks for a consent, the player looks at the video, cuts, keeps or shares it. The game gets no file.
    bool clips;
    bool clipReady;
    void ClipStart(){
        if(!clips||duel)return;
        if(clipReady){Recorder.Discard();clipReady=false;}
        Recorder.Start();
    }
    void ClipStop(){if(Recorder.On){Recorder.Stop();clipReady=true;}}
    void ClipHud(){if(Recorder.On)Shade(new Rect(pads.pause.CX-60,pads.Y(200)+36,120,18),T("● video","● запись"),12,orange);}
    // ---------- what the phone keeps ----------
    void DataPage(){
        Header(T("Data and video","Данные и видео"));
        if(Recorder.Able){
            if(Row(0,T("Video of the game:  ","Видео игры:  ")+(clips?T("on","вкл."):T("off","выкл.")))){clips=!clips;PlayerPrefs.SetInt("clips",clips?1:0);PlayerPrefs.Save();if(!clips&&Recorder.On){Recorder.Stop();Recorder.Discard();}}
            Label(new Rect(400,146,512,58),T("iOS records the screen with your room and asks you first. After the game you cut the video, keep it, share it or throw it away. No microphone.","iOS записывает экран вместе с комнатой и сначала спросит тебя. После игры видео можно обрезать, сохранить, отправить или удалить. Без микрофона."),14,white);
        }
        if(Row(1,T("Journal of the game:  ","Журнал игры:  ")+(journal.on?T("on","вкл."):T("off","выкл.")))){journal.Allow(!journal.on);try{System.IO.File.WriteAllText(JournalPath,JsonUtility.ToJson(journal));}catch(Exception){}}
        Label(new Rect(400,205,512,58),T("Starts, wins, losses, weapons: only on this phone, nothing is sent. Switching off deletes it. Notes: ","Запуски, победы, поражения, оружие: только на этом телефоне, ничего не отправляется. При выключении удаляется. Записей: ")+journal.notes.Count,14,white);
        if(Row(2,T("Camera access","Доступ к камере")))feed.OpenSettings();
        if(Row(3,T("Privacy policy","Конфиденциальность")))page=Page.Privacy;
        if(Btn(new Rect(745,398,167,49),T("Close","Закрыть")))page=Page.Options;
    }
}
