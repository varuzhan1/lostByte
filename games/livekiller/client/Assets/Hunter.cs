using System.Collections.Generic;
using UnityEngine;
using Rift;

// The duel "Fly Hunter" on the phone: an ordinary hunt in the own room (Core/Hunt.cs) with one clock and one count for two players.
// Every shot is told to the server; its points, not those of the phone, are shown and compared.
public partial class Arena {
    bool hunting,flushed;            // from the choice of the mode to its end; everything of this match has been told
    long saidAt;
    int length=90,homeGun,rivalWas;
    float copiedAt=-9,rivalAt=-9;
    Hunt hunt=>solo as Hunt;
    // In a build for players the mode exists only together with a server.
    bool HuntReady=>config.hunt&&(config.lan||Local||!string.IsNullOrEmpty(config.endpoint));
    bool Early=>hunting&&(hunt==null||!hunt.Runs);
    void OpenHunt(){
        nick=PlayerPrefs.GetString("nick","");homeGun=weapon;hunting=true;quest=null;retries=0;round=-1;rivalThere=wasGone=false;code="";
        if(host=="")host=PlayerPrefs.GetString("server","");
        if(System.Array.IndexOf(Hunt.Kit,weapon)<0)weapon=Hunt.Kit[0];
        page=Page.Network;
    }
    void JoinHunt(){
        nick=Clean(nick);PlayerPrefs.SetString("nick",nick);if(host!=config.endpoint)PlayerPrefs.SetString("server",host.Trim());PlayerPrefs.Save();
        round=-1;Link.Lan=config.lan||Local;net.Join(host.Trim(),code.Trim(),false,length);
    }
    void HuntSync(){
        if(snap==null)return;
        if(page==Page.Network){page=Page.Lobby;Feel(Haptic.Light);}
        if(snap.enemyOnline!=rivalThere&&!net.Gone){rivalThere=snap.enemyOnline;if(rivalThere&&snap.phase=="LOBBY"){Sfx(Fx.Joined);Feel(Haptic.Event);}}
        if(snap.phase=="LOBBY")return;
        if(snap.phase=="END"){
            if(round==snap.round&&page!=Page.Result)EndHunt();
            if(net.Gone&&!wasGone){wasGone=true;Sfx(Fx.RoundLost);}
            return;
        }
        if(snap.round!=round){round=snap.round;StartHunt();}
        if(hunt==null)return;
        hunt.clock=net.ServerNow-snap.startMs;
        if(page==Page.Game&&hunt.clock<0){int now=Mathf.CeilToInt((float)(-hunt.clock/1000));if(now!=tick&&now<=3){tick=now;Sfx(Fx.Tick);Feel(Haptic.Light);}}
        if(!started&&hunt.clock>=0){started=true;goAt=Time.unscaledTime;Sfx(Fx.Go);Feel(Haptic.Round);}
        if(snap.enemyScore!=rivalWas){rivalWas=snap.enemyScore;rivalAt=Time.time;}
        if(hunt.clock>=hunt.length&&!flushed){flushed=true;held=false;chargeAt=-1;sound.player.Stop();rig.Interrupt();net.Send("done");}
    }
    void StartHunt(){
        duel=false;quest=null;ClearUnits();diving.Clear();Tune();MenuArt.Leave();owed=0;income=null;
        // The weapons as they are in the box: improvements of the campaign give nothing here.
        solo=new Hunt(config.weapons,config.balance,snap.seed,snap.length){weapon=weapon};solo.walls=feed.Spatial?new List<Surface>():Surface.Plain();
        if(feed.Spatial)feed.Recenter();
        slapped=0;spitsSeen=callsSeen=0;feltBites=0;biteAt=-9;restAt=-1;blind=false;lostAt=seenAt=-1;
        started=flushed=false;saidAt=0;tick=-1;rivalWas=0;rivalAt=-9;goAt=-9;
        StartRound();learnAt=0;shownLevel=1;levelAt=-99;
    }
    void EndHunt(){
        resuming=false;
        int won=snap.winner==0?0:snap.winner==snap.me?1:-1;hunt?.Close(won);
        result=won;page=Page.Result;score=snap.score;shots=snap.shots;hits=snap.hits;
        Sfx(won>0?Fx.Victory:won<0?Fx.Defeat:Fx.Draw);Feel(won>0?Haptic.Victory:Haptic.Event);
        Rest();buzz.Silence();splats=0;DropSpits();ClearUnits();sound.player.Stop();rig.Interrupt();CancelInvoke(nameof(Echo));AudioListener.pause=false;wasGone=net.Gone;
    }
    // What the hand has just done, with the moment by the common clock.
    void Tell(string action,int marker=0){
        if(!hunting||hunt==null||flushed)return;
        // The common clock is corrected by some milliseconds now and then; the moments that are told never go back.
        saidAt=System.Math.Max(saidAt,(long)System.Math.Max(0,System.Math.Min(hunt.length,hunt.clock)));net.Send(action,weapon,marker,"",saidAt);
    }
    // ---------- pages ----------
    void HuntPage(){
        Header(T("Duel: Fly Hunter","Дуэль: охотник на мух"));
        Label(new Rect(50,132,860,24),T("Two players, each in the own room. The same flies for both; more points win.","Два игрока, каждый в своей комнате. Мухи одинаковые, побеждает тот, у кого больше очков."),17,white);
        Label(new Rect(50,162,330,24),T("Your name (not the real one)","Имя в игре (не настоящее)"),15,cyan);
        nick=GUI.TextField(new Rect(50,187,330,44),nick,16,field);
        Label(new Rect(50,240,330,24),T("Room code from your friend","Код комнаты от друга"),15,cyan);
        code=GUI.TextField(new Rect(50,265,330,44),code,6,field);
        bool can=!net.busy&&host.Trim()!="";
        if(Btn(new Rect(50,318,330,50),T("Join room","Войти в комнату"),can&&code.Length==6)&&can&&code.Length==6){JoinHunt();return;}
        Label(new Rect(480,162,430,24),T("Length of the match","Длительность матча"),15,cyan);
        for(int i=0;i<3;i++){int n=60+i*30;if(Btn(new Rect(480+i*146,187,138,44),n+T(" s"," с"),length==n))length=n;}
        if(config.lan||Local){
            Label(new Rect(480,240,430,24),T("Test server in your Wi-Fi (IP)","Тестовый сервер в вашей Wi-Fi (IP)"),15,cyan);
            host=GUI.TextField(new Rect(480,265,430,44),host,40,field);
        }
        if(Btn(new Rect(480,318,430,50),T("Create room","Создать комнату"),can)&&can){code="";JoinHunt();return;}
        string line=net.busy?T("Connecting…","Соединение…"):host.Trim()==""?T("Type the address of the test server","Укажи адрес тестового сервера"):net.error!=null?Trouble:"";
        Label(new Rect(50,398,680,49),line,18,orange);
        Back();
    }
    string Trouble=>net.error=="HTTP 404"?T("No such room. Check the code.","Такой комнаты нет. Проверь код."):net.error=="HTTP 409"?T("The room is full or already plays.","Комната занята или уже играет."):
        net.error=="HTTP 429"?T("Too many tries or the server is full. Wait a minute.","Слишком много попыток или сервер занят. Подожди минуту."):net.error=="IP / CODE"?T("Check the address and the code.","Проверь адрес и код."):
        T("The server does not answer. Solo modes work as always.","Сервер не отвечает. Одиночные режимы работают как обычно.");
    void Hunter(float x,string name,bool there,bool scan,bool ready,int ping){
        Nine(new Rect(x,212,420,96),plate,1);
        Label(new Rect(x+20,218,270,40),name,23,white);if(ping>0)Label(new Rect(x+310,218,96,40),ping+T(" ms"," мс"),15,ping<150?cyan:orange);
        Label(new Rect(x+20,258,380,40),!there?T("Waiting for the player","Ждём игрока"):ready?T("READY","ГОТОВ"):scan?T("Room is scanned","Комната осмотрена"):T("Looks around the room","Осматривает комнату"),18,ready?cyan:there?white:orange);
    }
    void HuntLobby(){
        Header(T("Room   ","Комната   ")+snap.code);
        if(snap.players<2){
            Label(new Rect(50,140,560,60),T("Tell this code to your friend","Сообщи этот код другу"),20,white);
            if(Btn(new Rect(620,146,290,48),Time.unscaledTime-copiedAt<2?T("Copied","Скопировано"):T("Copy code","Скопировать код"))){GUIUtility.systemCopyBuffer=snap.code;copiedAt=Time.unscaledTime;Feel(Haptic.Switch);}
        }else Label(new Rect(50,140,860,60),T("The match: ","Матч: ")+snap.length/1000+T(" seconds. The clock does not stop, even if the connection breaks."," секунд. Время не останавливается, даже если связь пропала."),18,white);
        Hunter(50,Mine,true,snap.calibrated,snap.ready,net.Ping);
        Hunter(490,snap.players<2?T("Rival","Соперник"):Theirs,snap.enemyOnline,snap.enemyCalibrated,snap.enemyReady,snap.enemyPing);
        if(!net.Online)Label(new Rect(50,326,420,50),T("Connecting…","Соединение…"),20,orange);
        else if(!snap.calibrated){if(Btn(new Rect(50,326,420,50),T("Look around the room","Осмотреть комнату"),true)){ScanHunt();return;}}
        else if(snap.ready){if(Btn(new Rect(50,326,420,50),T("Cancel ready","Отменить готовность")))net.Send("unready");}
        else if(snap.enemyCalibrated&&snap.enemyOnline){if(Btn(new Rect(50,326,420,50),T("Ready","Готов"),true)){net.Send("ready");Feel(Haptic.Event);}}
        else Label(new Rect(50,326,420,50),T("Waiting for the rival","Ждём соперника"),20,cyan);
        if(Btn(new Rect(490,326,420,50),T("Weapon:  ","Оружие:  ")+Called(weapon)))weapon=Following(weapon);
        Label(new Rect(50,390,660,60),T("Both have the same four weapons, without improvements. They can be changed in the match.","У обоих одни и те же четыре оружия без улучшений. В матче их можно менять."),16,HudTheme.Second);
        if(Btn(new Rect(745,398,167,49),T("LEAVE","ВЫЙТИ")))ExitGame();
    }
    void ScanHunt(){if(PlayerPrefs.GetInt("asked")!=1&&!feed.Simulated&&!feed.Stand){PlayerPrefs.SetInt("asked",1);PlayerPrefs.Save();}Calibrate(true);}
    void HuntResult(){
        Header(result>0?T("VICTORY","ПОБЕДА"):result<0?T("DEFEAT","ПОРАЖЕНИЕ"):T("DRAW","НИЧЬЯ"));
        bool mine=snap.winner==snap.me;
        string why=snap.reason=="left"?mine?T("The rival has left the match","Соперник вышел из матча"):T("You left the match","Ты вышел из матча"):
            snap.reason=="lost"?snap.winner==0?T("Both lost the connection","Связь пропала у обоих"):mine?T("The rival did not come back in time","Соперник не успел вернуться"):T("The connection was lost for too long","Связи не было слишком долго"):T("Time is up. Counted by the server.","Время вышло. Счёт подтверждён сервером.");
        Label(new Rect(50,130,860,26),why,17,HudTheme.Second);
        Label(new Rect(330,160,280,28),Mine,18,cyan,true);Label(new Rect(630,160,280,28),Theirs,18,white,true);
        int row=0;
        void Pair(string name,string a,string b,int size=20){float y=186+row++*36;Box(new Rect(50,y,860,33),panel,.6f);Label(new Rect(62,y,270,33),name,16,HudTheme.Second);Label(new Rect(330,y,280,33),a,size,white,true);Label(new Rect(630,y,280,33),b,size,white,true);}
        Pair(T("Points","Очки"),Sum(snap.score),Sum(snap.enemyScore),25);
        Pair(T("Flies","Мухи"),Say(snap.kills),Say(snap.enemyKills));
        Pair(T("Hits","Попадания"),snap.hits+" / "+snap.shots,snap.enemyHits+" / "+snap.enemyShots);
        Pair(T("Accuracy","Точность"),100*snap.hits/Mathf.Max(1,snap.shots)+"%",100*snap.enemyHits/Mathf.Max(1,snap.enemyShots)+"%");
        Pair(T("Best streak","Лучшая серия"),Say(snap.best),Say(snap.enemyBest));
        string line=net.Gone||!snap.enemyOnline?Theirs+T(" has left"," больше не в игре"):snap.enemyReady?Theirs+T(" wants a rematch"," хочет реванш"):"";
        Label(new Rect(50,370,560,24),line,16,orange);
        if(!net.Gone&&net.Online&&snap.enemyOnline){
            if(snap.ready){if(Btn(new Rect(50,398,330,49),T("Waiting…  Cancel","Ждём…  Отменить")))net.Send("unready");}
            else if(Btn(new Rect(50,398,330,49),T("Rematch","Реванш"),true))net.Send("rematch");
        }
        if(Btn(new Rect(612,398,300,49),T("Leave the room","Выйти из комнаты")))ExitGame();
    }
    // ---------- during the match ----------
    void HuntHud(){
        Clock(Early?snap.length/1000:Mathf.CeilToInt((float)(hunt.length-hunt.clock)/1000),true);
        // Two numbers under the clock: mine at the left, the rival's at the right.
        var r=Panel2(673,190,418,80);Nine(r,plate,Quiet);float half=r.width/2;
        Say(new Rect(r.x,r.y,half,r.height*.42f),Mine,25,HudTheme.Highlight);Say(new Rect(r.x+half,r.y,half,r.height*.42f),Theirs,25,HudTheme.Second);
        Say(new Rect(r.x,r.y+r.height*.36f,half,r.height*.60f),Sum(snap.score),34,white,true,true);
        Say(new Rect(r.x+half,r.y+r.height*.36f,half,r.height*.60f),Sum(snap.enemyScore),34,Time.time-rivalAt<.5f?orange:white,true,true);
        Box(new Rect(r.center.x-.5f,r.y+6,1,r.height-12),HudTheme.Primary,.7f);
        string line=!net.Online?T("NO CONNECTION: SHOTS ARE KEPT","НЕТ СВЯЗИ: ВЫСТРЕЛЫ СОХРАНЯЮТСЯ"):!snap.enemyOnline?T("THE RIVAL HAS LOST THE CONNECTION","У СОПЕРНИКА ПРОПАЛА СВЯЗЬ"):net.Ping>250?T("SLOW CONNECTION","МЕДЛЕННАЯ СВЯЗЬ"):null;
        if(line!=null)Shade(new Rect(Mid-170,r.yMax+3,340,18),line,12,orange,true);
        int many=solo.Multiplier;if(many>1)Shade(new Rect(pads.pause.CX-60,pads.Y(200),120,18),Say("x",many),14,cyan,true);
    }
    void HuntOverlay(){
        if(hunt==null)return;
        if(hunt.clock<0){
            float left=(float)(-hunt.clock/1000),part=left-Mathf.Floor(left);int n=Mathf.CeilToInt(left);if(n>3)Big(T("Get ready","Приготовься"),white,.6f,1);
            else Big(Say(n),n<=1?orange:white,1.05f+part*part,Mathf.Clamp01((1-part)*7)*Mathf.Clamp01(part*5));
            return;
        }
        float go=Time.unscaledTime-goAt;if(go>=0&&go<.8f)Big("GO!",cyan,1.3f+go*.9f,Mathf.Clamp01((.8f-go)*2.4f));
        if(hunt.clock>=hunt.length)Big(net.Online?T("The server counts…","Сервер считает…"):T("Waiting for the connection…","Ждём связь…"),white,.45f,1);
    }
}
