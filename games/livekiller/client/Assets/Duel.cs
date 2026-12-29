using System.Collections.Generic;
using UnityEngine;
using Rift;

// The network duel: best of three. The server decides everything; this part shows its state and sends the wishes of the player.
public partial class Arena {
    const float Slack=.03f;      // the network may bring two shots closer together than they were sent
    string nick="";
    int told=-1,shownRound=-1,tick=-1;
    float startAt,overAt,reloadUntil,joinedAt=-9;
    bool started,rivalThere,wasGone;
    string lastStage="";
    float Left=>Mathf.Max(0,snap.ms*.001f-net.Age);
    bool Counting=>snap!=null&&snap.phase=="COUNTDOWN";
    bool Broken=>snap!=null&&snap.stage=="DISCONNECTED";
    // Both phones count to the same moment of the server.
    bool Fighting=>snap!=null&&net.Online&&!Broken&&(snap.phase=="PLAY"||Counting&&Time.unscaledTime>=startAt);
    bool Reloading=>duel?Time.time<reloadUntil||snap!=null&&snap.reloadMs>150:solo!=null&&solo.recharge>0;
    float ReloadPart=>duel?1-Mathf.Clamp01((reloadUntil-Time.time)/WeaponAudioController.ReloadTime):1-solo.recharge/(float)solo.ReloadTicks;
    void OpenDuel(){
        nick=PlayerPrefs.GetString("nick","");
        if(PlayerPrefs.GetInt("asked")!=1&&!feed.Simulated){page=Page.Permissions;return;}
        duel=true;retries=0;round=told=shownRound=-1;rivalThere=wasGone=false;lastStage="";Calibrate(false);
    }
    static string Clean(string s){
        var b=new System.Text.StringBuilder();
        foreach(char c in s)if(b.Length<16&&(char.IsLetterOrDigit(c)||c==' '||c=='-'||c=='_'||c=='.'))b.Append(c);
        return b.ToString().Trim();
    }
    void JoinDuel(){
        nick=Clean(nick);PlayerPrefs.SetString("nick",nick);PlayerPrefs.Save();
        round=told=shownRound=-1;net.Join(host.Trim(),code,true);
    }
    // Tells the server about the model and the name once the tag of the rival has been seen.
    void Introduce(){
        if(!net.Online||!feed.Calibrated||told==weapon&&snap.calibrated)return;
        if(Time.unscaledTime-joinedAt<.4f)return;
        joinedAt=Time.unscaledTime;told=weapon;net.Send("calibrate",weapon,0,nick);
    }
    void Sync(){
        if(snap==null||page==Page.CameraIssue||page==Page.Calibration)return;
        feed.Opponent=3-snap.me;
        if(page==Page.Network){page=Page.Lobby;sound.events.Begin(0);}
        if(snap.enemyOnline!=rivalThere&&!net.Gone){rivalThere=snap.enemyOnline;if(rivalThere&&snap.phase=="LOBBY"){Sfx(Fx.Joined);Feel(Haptic.Event);}}
        if(snap.phase=="LOBBY"){if(page!=Page.Gear)page=Page.Lobby;Introduce();return;}
        if(snap.phase=="END"){
            if(page!=Page.Result&&page!=Page.Gear)EndDuel();
            if(net.Gone&&!wasGone){wasGone=true;Sfx(Fx.RoundLost);}
            Introduce();return;
        }
        if(snap.round!=round){round=snap.round;BeginRound();}
        if(Counting&&!Broken)startAt=Mathf.Min(startAt,Time.unscaledTime+Left);
        if(Broken&&lastStage!="DISCONNECTED"){startAt=float.MaxValue;sound.player.Stop();rig.Interrupt();chargeAt=-1;}
        lastStage=snap.stage;
        hp=snap.hp;ammo=snap.ammo!=null&&weapon<snap.ammo.Length?snap.ammo[weapon]:0;shots=snap.shots;hits=snap.hits;score=snap.score;seconds=snap.phase=="PLAY"?Left:0;
        if(page==Page.Game&&snap.phase=="BREAK")DamageFeedback();
        if(Counting)CountDown();
        else if(snap.phase=="PLAY"&&!started)Go();
        else if(snap.phase=="BREAK"&&shownRound!=round)EndRound();
        RivalShot();
    }
    void BeginRound(){
        bool paused=page==Page.Pause;
        StartRound();
        if(paused)page=Page.Pause;
        startAt=float.MaxValue;started=false;tick=-1;reloadUntil=0;result=0;told=weapon;
        previousHp=hp=snap.maxHp;previousHits=hits=snap.hits;score=snap.score;
        sound.player.Stop();sound.player.Play(weapon,EquipmentSound.Cue.Equip);
    }
    void CountDown(){
        float left=startAt-Time.unscaledTime;int now=Mathf.CeilToInt(left);
        if(left<=0){if(!started)Go();return;}
        if(now!=tick&&now<=3){tick=now;Sfx(Fx.Tick);Feel(Haptic.Light);}
    }
    void Go(){started=true;goAt=Time.unscaledTime;Sfx(Fx.Go);Feel(Haptic.Round);}
    float goAt=-9;
    void EndRound(){
        shownRound=round;overAt=Time.unscaledTime;
        sound.player.Stop();rig.Interrupt();chargeAt=-1;held=false;reloadUntil=0;CancelInvoke(nameof(Echo));
        result=snap.roundWinner==0?0:snap.roundWinner==snap.me?1:-1;
        Sfx(result>0?Fx.RoundWon:result<0?Fx.RoundLost:Fx.Draw);Feel(result>0?Haptic.Victory:Haptic.Event);
    }
    void EndDuel(){
        hp=snap.hp;shots=snap.shots;hits=snap.hits;score=snap.score;reloadUntil=0;
        sound.player.Stop();rig.Interrupt();CancelInvoke(nameof(Echo));wasGone=net.Gone;
        if(page==Page.Game)DamageFeedback();
        Finish(snap.winner==0?0:snap.winner==snap.me?1:-1);
    }
    // One sound and one flash for each shot of the rival, from the side where the tag is.
    void RivalShot(){
        if(!sound.events.Once(snap.enemyShotId)||snap.phase!="PLAY")return;
        bool seen=feed.Visible;Vector3 at=RivalPlace(seen);
        sound.opponent.Fire(Mathf.Clamp(snap.enemyWeapon,0,9),at,!seen);
        if(seen&&page==Page.Game)Forge.Shot(at,transform.position+transform.forward*.45f-transform.up*.12f,true,Effects,false);
    }
    Vector3 RivalPlace(bool seen){
        if(feed.Simulated&&stand)return stand.position;
        var p=seen?feed.TagPoint:Vector2.zero;
        float h=Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad)*4;
        return transform.position+transform.rotation*new Vector3(p.x*h*view.aspect,p.y*h,seen?4:7);
    }
    Transform stand=null;      // only in the preview on a computer
    int retries;
    float retryAt;
    // A lost line is restored without a question while the server still waits for this phone.
    void Mend(){
        if(net.Online){retries=0;return;}
        if(net.error==null||snap==null||Lost||Time.unscaledTime<retryAt)return;
        retries++;retryAt=Time.unscaledTime+2;net.Reconnect();
    }
    bool Lost=>net.error!=null&&(snap==null||net.error=="CLOSED"||retries>6);
    bool DuelReload(){
        if(!Fighting||Reloading||ammo>=config.weapons[weapon].magazine)return false;
        net.Send("reload",weapon);reloadUntil=Time.time+WeaponAudioController.ReloadTime+.02f;readyAt=reloadUntil;chargeAt=-1;return true;
    }
    // ---------- pages ----------
    void NetworkPage(){
        Header(T("Duel   1 / 1","Дуэль   1 / 1"));
        Label(new Rect(50,136,330,24),T("Your name","Твоё имя"),16,cyan);
        nick=GUI.TextField(new Rect(50,161,330,44),nick,16,field);
        Label(new Rect(50,209,330,24),T("Room code   (blank: create a room)","Код комнаты   (пусто: создать)"),16,cyan);
        code=GUI.TextField(new Rect(50,234,330,44),code,6,field);
        if(Local){
            Label(new Rect(455,209,330,24),T("Server IPv4","IPv4 сервера"),16,cyan);
            host=GUI.TextField(new Rect(455,234,330,44),host,15,field);
        }
        if(Btn(new Rect(455,161,330,44),T("Weapon:  ","Оружие:  ")+config.weapons[weapon].title)){weapon=Following(weapon);Save();}
        if(net.busy)Label(new Rect(50,290,600,50),T("Connecting…","Соединение…"),21,orange);
        else if(!feed.Live)Label(new Rect(50,290,600,50),feed.Denied?T("Camera unavailable","Камера недоступна"):T("Waiting for camera","Ожидание камеры"),21,orange);
        else if(host.Trim()=="")Label(new Rect(50,290,800,50),T("The duel server is not set up yet","Сервер дуэли ещё не подключён"),21,orange);
        else if(Btn(new Rect(50,290,330,50),code==""?T("Create room","Создать комнату"):T("Join room","Войти в комнату"),true))JoinDuel();
        Label(new Rect(50,352,660,88),T("Two phones, two printed tags on stands. Best of three rounds, 60 seconds each. Aim only at the tag.","Два телефона и две распечатанные метки на подставках. До двух побед, раунд 60 секунд. Целься только в метку."),17,white);
        Back();
    }
    void Player(float x,string name,bool there,bool calibrated,bool ready,int gun,int tag){
        Box(new Rect(x,196,405,122),panel,opacity);Box(new Rect(x,196,4,122),ready?cyan:violet);
        Label(new Rect(x+18,202,300,34),name,22,white);
        Label(new Rect(x+290,202,100,34),T("TAG ","МЕТКА ")+tag,15,cyan);
        Label(new Rect(x+18,238,370,28),there?config.weapons[Mathf.Clamp(gun,0,9)].title:"—",18,there?white:orange);
        Label(new Rect(x+18,270,370,38),!there?T("Waiting for the player","Ждём игрока"):ready?T("READY","ГОТОВ"):calibrated?T("Tag found","Метка найдена"):T("Looks for the tag","Ищет метку"),20,ready?cyan:calibrated?white:orange);
    }
    void LobbyPage(){
        Header(T("Room   ","Комната   ")+snap.code);
        Label(new Rect(50,138,850,50),snap.players<2?T("Tell this code to your partner","Сообщи этот код напарнику"):!feed.Calibrated?T("Put your tag ","Поставь свою метку ")+snap.me+T(" beside you and frame tag "," рядом и наведи камеру на метку ")+feed.Opponent:T("Best of three. Ready when both see the tags.","До двух побед. Старт, когда оба видят метки."),20,white);
        Player(50,Mine,true,snap.calibrated,snap.ready,weapon,snap.me);
        Player(505,snap.players<2?T("Rival","Соперник"):Theirs,snap.enemyOnline,snap.enemyCalibrated,snap.enemyReady,snap.enemyWeapon,3-snap.me);
        if(!net.Online)Label(new Rect(50,334,330,50),T("Connecting…","Соединение…"),20,orange);
        else if(snap.ready){if(Btn(new Rect(50,334,330,50),T("Cancel ready","Отменить готовность")))net.Send("unready");}
        else if(snap.calibrated&&snap.enemyCalibrated&&snap.enemyOnline){if(Btn(new Rect(50,334,330,50),T("Ready","Готов"),true)){net.Send("ready");Feel(Haptic.Event);}}
        else Label(new Rect(50,334,440,50),snap.calibrated?T("Waiting for the rival","Ждём соперника"):T("Looking for the tag…","Ищем метку…"),20,cyan);
        if(!snap.ready&&Btn(new Rect(505,334,330,50),T("Weapon:  ","Оружие:  ")+config.weapons[weapon].title)){weapon=Following(weapon);Save();}
        if(Btn(new Rect(745,398,167,49),T("LEAVE","ВЫЙТИ"))){ExitGame();return;}
#if LK_PREVIEW
        PreviewLobby();
#endif
    }
    string Mine=>nick!=""?nick:T("You","Ты");
    // The server names a player without a nick "Player 1"; it is shown in the language of the phone.
    string Theirs=>snap.enemyName=="Player "+(3-snap.me)||string.IsNullOrEmpty(snap.enemyName)?T("Rival","Соперник"):snap.enemyName;
    readonly List<string> marks=new List<string>();
    void DuelResult(){
        Header(result>0?T("VICTORY","ПОБЕДА"):result<0?T("DEFEAT","ПОРАЖЕНИЕ"):T("DRAW","НИЧЬЯ"));
        Label(new Rect(50,136,420,64),snap.wins+"  :  "+snap.enemyWins,50,result>0?cyan:result<0?orange:white);
        marks.Clear();if(!string.IsNullOrEmpty(snap.history))marks.AddRange(snap.history.Split(','));
        for(int i=0;i<marks.Count&&i<8;i++){
            int won=int.Parse(marks[i]);var r=new Rect(50+i*52,206,46,40);
            Box(r,won==0?white:won==snap.me?cyan:orange,.9f);Label(r,won==0?"=":won==snap.me?"+":"–",24,ink,true);
        }
        int time=snap.elapsedMs/1000;
        Label(new Rect(480,136,430,150),T("Hits   ","Попадания   ")+hits+" / "+shots+"\n"+T("Accuracy   ","Точность   ")+100*hits/Mathf.Max(1,shots)+"%\n"+T("Points   ","Очки   ")+score+" : "+snap.enemyScore+"\n"+T("Time   ","Время   ")+time/60+":"+(time%60).ToString("00"),22,white);
        Label(new Rect(50,254,420,34),net.Gone||!snap.enemyOnline?Theirs+T(" has left"," — вышел из игры"):snap.enemyReady?Theirs+T(" wants a rematch"," — хочет реванш"):Theirs,19,net.Gone?orange:cyan);
        if(!net.Gone&&net.Online&&snap.enemyOnline){
            if(snap.ready){if(Btn(new Rect(50,300,330,48),T("Waiting…  Cancel","Ждём…  Отменить")))net.Send("unready");}
            else if(Btn(new Rect(50,300,330,48),T("Rematch","Реванш"),true))net.Send("rematch");
            if(!snap.ready&&Btn(new Rect(50,355,330,44),T("Weapon:  ","Оружие:  ")+config.weapons[weapon].title)){weapon=Following(weapon);Save();}
        }
        if(Btn(new Rect(50,406,330,44),T("Main menu","Главное меню")))ExitGame();
    }
    // ---------- HUD ----------
    void Bar(Rect r,string name,int value,int most,Color c,bool mirrored=false){
        float part=Mathf.Clamp01((float)value/Mathf.Max(1,most));
        Label(new Rect(r.x,r.y,r.width-52,22),name,15,white);Label(new Rect(r.x+r.width-46,r.y,46,22),Say(value),17,white,true);
        Box(new Rect(r.x,r.y+23,r.width,6),white,.18f);
        Box(new Rect(mirrored?r.x+r.width*(1-part):r.x,r.y+23,r.width*part,6),value*100<=most*30?orange:c);
    }
    void DuelHud(){
        Health(Mine,hp,snap.maxHp);
        Nine(new Rect(636,12,218,44),plate,opacity);
        Bar(new Rect(650,18,190,30),Theirs,snap.enemyHp,snap.maxHp,orange,true);
        Nine(new Rect(330,10,300,66),plate,opacity);
        bool last=snap.phase=="PLAY"&&seconds<=10;
        Label(new Rect(420,15,120,36),snap.phase!="PLAY"?"–":Say(Mathf.CeilToInt(seconds)),last?32:28,last?orange:white,true);
        Label(new Rect(330,47,300,24),snap.overtime?T("EXTRA ROUND","ДОП. РАУНД"):Say(T("ROUND ","РАУНД "),snap.roundNumber),14,cyan,true);
        for(int i=0;i<snap.targetWins;i++){
            Box(new Rect(394-i*28,27,20,12),i<snap.wins?cyan:white,i<snap.wins?1:.22f);
            Box(new Rect(546+i*28,27,20,12),i<snap.enemyWins?orange:white,i<snap.enemyWins?1:.22f);
        }
        bool weak=net.Age>.45f;
        string line=!net.Online?T("NO CONNECTION","НЕТ СВЯЗИ"):!feed.Live?T("NO CAMERA","НЕТ КАМЕРЫ"):!feed.Calibrated?Say(T("FIND TAG ","НАЙДИ МЕТКУ "),feed.Opponent):feed.Locked?T("TAG IN SIGHT","МЕТКА В ПРИЦЕЛЕ"):feed.Visible?T("TAG SEEN","МЕТКА ВИДНА"):T("TAG LOST","МЕТКА ПОТЕРЯНА");
        Box(new Rect(642,59,206,24),ink,.62f);
        Box(new Rect(645,67,8,8),!net.Online?orange:weak?Color.yellow:cyan);
        Label(new Rect(660,59,180,24),line,13,feed.Visible&&net.Online?white:orange);
        if(feed.Simulated)Box(new Rect(330,78,300,24),ink,.72f);
        if(feed.Simulated)Label(new Rect(300,80,360,22),T("PREVIEW: SIMULATED TAG","ПРОСМОТР: МЕТКА ИМИТИРУЕТСЯ"),12,white,true);
    }
    void Big(string s,Color c,float grow,float alpha,float y=215){
        var saved=GUI.matrix;float k=scale*grow;
        GUI.matrix=Matrix4x4.TRS(origin+new Vector2(480,y)*scale-new Vector2(480,60)*k,Quaternion.identity,Vector3.one*k);
        var shade=ink;shade.a=alpha*.8f;Title(new Rect(3,3,960,120),s,72,shade);
        c.a=alpha;Title(new Rect(0,0,960,120),s,72,c);
        GUI.matrix=saved;
    }
    void DuelOverlay(){
        float now=Time.unscaledTime;
        if(Broken||!net.Online){
            Box(new Rect(210,168,540,96),ink,.82f);
            Label(new Rect(220,174,520,48),!net.Online?T("Restoring the connection…","Восстанавливаем связь…"):T("The rival lost the connection","Соперник потерял связь"),24,orange,true);
            Label(new Rect(220,218,520,36),T("The clock is stopped","Время остановлено"),18,white,true);return;
        }
        if(Counting&&startAt<now+60&&now<startAt){
            float left=startAt-now,part=left-Mathf.Floor(left);int n=Mathf.CeilToInt(left);
            Color c=n<=1?orange:white;
            // Every digit flies in and fades: the curve is continuous, so it is smooth at any frame rate.
            Big(Say(n),c,1.05f+1.0f*part*part,Mathf.Clamp01((1-part)*7)*Mathf.Clamp01(part*5));
            float whole=Mathf.Clamp01(left/3);
            Box(new Rect(330,292,300,5),white,.2f);Box(new Rect(480-150*whole,292,300*whole,5),c);
            Label(new Rect(230,304,500,30),n<=1?T("Get set!","Приготовься!"):snap.overtime?T("Extra round","Дополнительный раунд"):Say(T("Round ","Раунд "),snap.roundNumber),20,white,true);
        }
        float go=now-goAt;
        if(go>=0&&go<.8f&&snap.phase!="BREAK")Big("GO!",cyan,1.3f+go*.9f,Mathf.Clamp01((.8f-go)*2.4f));
        if(snap.phase=="BREAK"&&shownRound==round){      // the result of this round is already known
            float t=Mathf.Clamp01((now-overAt)*5);
            Box(new Rect(150,150,660,176),ink,.90f*t);
            Big(result>0?T("ROUND WON","РАУНД ЗА ТОБОЙ"):result<0?T("ROUND LOST","РАУНД ПРОИГРАН"):T("ROUND DRAW","НИЧЬЯ"),result>0?cyan:result<0?orange:white,.80f+.12f*(1-t),t,200);
            Label(new Rect(150,232,660,48),snap.wins+"  :  "+snap.enemyWins,36,white,true);
            Label(new Rect(150,284,660,30),result==0?T("A short extra round follows","Будет короткий дополнительный раунд"):T("Next round soon","Скоро следующий раунд"),18,white,true);
        }
    }
}
