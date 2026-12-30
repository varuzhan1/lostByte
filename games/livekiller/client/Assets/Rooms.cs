using System.Collections.Generic;
using UnityEngine;
using Rift;

// The game and the real place: when the picture or the place in the room is lost, everything waits; first aid; what lies in a cleared room;
// the way to the next one; traces of shots.
public partial class Arena {
    // ---------- the gate ----------
    // Nothing of the game is alive unless the camera gives fresh pictures and the phone knows where it is.
    bool blind;                  // the world is hidden, the player has to continue
    float lostAt=-1,seenAt=-1;   // since when; real seconds
    bool Frozen=>!duel&&solo!=null&&(page==Page.Pause||page==Page.Calibration||page==Page.CameraIssue||page==Page.Permissions||page==Page.Game&&(blind||lostAt>=0));
    bool Found=>blind&&seenAt>=0&&Time.unscaledTime-seenAt>1;      // the place is found and stays
    static readonly Rect Resume=new Rect(355,274,250,58);
    // Returns true when the simulation may go on in this frame.
    bool Watch(){
        float now=Time.unscaledTime;
        if(feed.Sees){
            if(seenAt<0)seenAt=now;
            lostAt=-1;
        }else{
            seenAt=-1;if(lostAt<0)lostAt=now;
            // A blink of the tracking only holds the game for its own length. A longer one asks the player to be ready again.
            if(!blind&&(!feed.Live||feed.Lost)){
                blind=true;chargeAt=-1;held=aim=false;CancelInvoke(nameof(Echo));sound.player.Stop();rig.Interrupt();buzz.Silence();
            }
        }
        return !blind&&lostAt<0;
    }
    void Continue(){
        if(!Found)return;
        blind=false;learnAt=0;solo.Settle();held=false;chargeAt=-1;Feel(Haptic.Round);
    }
    // Which of the things of the game the eye may see now, and whether their clock runs.
    void Curtain(){
        bool world=feed.Stand||solo==null||duel||page==Page.Game&&!Hidden||page==Page.Zone||page==Page.Result;
        view.cullingMask=world?everything:0;
        Time.timeScale=Frozen?0:1;
        AudioListener.pause=page==Page.Game&&!duel&&blind;
        buzz.Tick();
    }
    int everything=~0;
    // A blink of a few frames is not shown; after it nothing of the game stays on the picture.
    bool Hidden=>!duel&&solo!=null&&(blind||lostAt>=0&&Time.unscaledTime-lostAt>.12f);
    // The last picture of a stopped camera is not a room: it is covered.
    void Cover(){
        if(page!=Page.Game&&page!=Page.Zone&&page!=Page.Calibration||feed.Live||feed.Stand)return;
        Box(new Rect(-2000,-1000,5000,3000),ink,1);
    }
    void Blind(){
        Pic(new Rect(180,150,600,200),bar,new Color(ink.r,ink.g,ink.b,.72f));
        Shade(new Rect(200,162,560,40),Found?T("The place is found","Место найдено"):feed.Live?Hint(feed.Trouble):T("The camera gives no picture","Камера не передаёт изображение"),22,white);
        Shade(new Rect(200,204,560,46),Found?T("Everything is as you left it. The flies start in a moment.","Всё как было. Мухи начнут не сразу."):T("The game waits: no attacks, no time, no losses","Игра ждёт: ни атак, ни времени, ни потерь"),16,cyan);
        if(Found)Press(Resume,T("Continue","Продолжить"),true);
        else if(lostAt>=0&&Time.unscaledTime-lostAt>6)Press(Resume,T("Find the place","Найти место"));
    }
    // A button over a running game: touches are read in ControlsInput, the mouse is for checks on a computer.
    void Press(Rect r,string s,bool hot=false){
        Nine(r,hot?plateHot:plate,1);Label(r,s,18,hot?ink:white,true);
        if(!Application.isMobilePlatform&&Input.touchCount==0&&GUI.Button(r,GUIContent.none,GUIStyle.none))Pressed(r.center);
    }
    // Everything on the screen of a game that is not a round pad. Returns true when the touch has been used.
    bool Pressed(Vector2 p){
        if(blind){
            if(!Resume.Contains(p))return false;
            if(Found)Continue();
            else if(lostAt>=0&&Time.unscaledTime-lostAt>6)Calibrate(solo.campaign,true);
            return true;
        }
        if(solo==null||duel)return false;
        if(solo.campaign&&Aid.Contains(p)){UseKit();return true;}
        var m=mission;
        if(m!=null&&m.resting){
            if(Onward.Contains(p)){Between(Walk.Rest);return true;}
            if(gift&&gift.activeSelf){
                Vector3 s=view.WorldToScreenPoint(gift.transform.position);
                if(s.z>0&&(Virtual(s)-p).magnitude<62){Fetch(m);return true;}
            }
        }
        return false;
    }
    // ---------- first aid ----------
    static readonly Rect Aid=new Rect(22,130,150,46), Onward=new Rect(355,330,250,54);
    void UseKit(){
        if(!solo.Heal())return;
        hp=previousHp=solo.hp;Sfx(Fx.Heal);Feel(Haptic.Event);
    }
    void AidHud(){
        bool can=solo.CanHeal;var c=can?white:new Color(white.r,white.g,white.b,.55f);
        Nine(Aid,can&&solo.Low?plateHot:plate,can?1:opacity*.6f);
        var k=can&&solo.Low?ink:c;
        Cross(new Rect(Aid.x+13,Aid.y+12,22,22),k);
        // One line while it cannot be used, two when it can: nothing of it ever touches the frame.
        Label(new Rect(Aid.x+42,can?Aid.y+4:Aid.y+10,96,can?20:26),solo.kits==0?T("No medkits","Аптечек нет"):Say(T("Medkits ","Аптечки "),solo.kits),13,k);
        if(can)Label(new Rect(Aid.x+42,Aid.y+22,96,18),Say(T("health +","здоровье +"),solo.rules.kitHeal),11,k);
        if(!Application.isMobilePlatform&&Input.touchCount==0&&GUI.Button(Aid,GUIContent.none,GUIStyle.none))UseKit();
    }
    void Cross(Rect r,Color c){Box(new Rect(r.x+r.width*.34f,r.y,r.width*.32f,r.height),c,c.a);Box(new Rect(r.x,r.y+r.height*.34f,r.width,r.height*.32f),c,c.a);}
    // ---------- the signal of a bite: one side, one moment ----------
    int feltBites;float biteAt=-9;Vector3 biteFrom;
    void BiteSide(){
        if(solo.bites==feltBites)return;
        feltBites=solo.bites;biteAt=Time.time;biteFrom=new Vector3((float)solo.biteX,0,(float)solo.biteZ);
    }
    void BiteHud(){
        float t=(Time.time-biteAt)/.9f;if(t<0||t>=1)return;
        var p=Quaternion.Inverse(transform.rotation)*biteFrom;float a=Mathf.Atan2(p.x,p.z)*Mathf.Rad2Deg;
        var c=orange;c.a=1-t*t;
        if(Mathf.Abs(a)<45)Shade(new Rect(440,140,80,40),"▼",34,c);
        else if(Mathf.Abs(a)>135)Shade(new Rect(440,318,80,40),"▲",34,c);
        else Shade(new Rect(a>0?590:310,215,60,50),a>0?"◄":"►",38,c);
    }
    // ---------- the medkit in the room ----------
    GameObject gift;
    void Gift(){
        var g=mission!=null&&mission.resting?mission.gift:null;bool on=g!=null&&g.placed&&!g.taken&&(page==Page.Game||page==Page.Zone&&walk==Walk.Rest);
        if(on&&!gift)gift=Forge.Kit();
        if(!gift)return;
        if(gift.activeSelf!=on)gift.SetActive(on);
        if(!on)return;
        var at=new Vector3((float)g.x,(float)g.y,(float)g.z);gift.transform.position=at;
        var way=at-transform.position;way.y=0;if(way.sqrMagnitude>.01f)gift.transform.rotation=Quaternion.LookRotation(way);
    }
    void Fetch(Mission m){if(m.Collect()){Sfx(Fx.Heal);Feel(Haptic.Event);}}
    // ---------- between two rooms ----------
    enum Walk { Rest, Move, Scan }
    Walk walk;
    float restAt=-1,walkAt;
    readonly Zones scan=new Zones();      // only its sectors: how much of the circle has been seen
    void Between(Walk step){walk=step;page=Page.Zone;walkAt=Time.unscaledTime;scan.Unsee();held=aim=false;chargeAt=-1;buzz.Silence();sound.player.Stop();rig.Interrupt();}
    void Look360(){
        if(!feed.Sees){if(feed.Lost||!feed.Live)steadyAt=-1;return;}
        if(steadyAt<0)steadyAt=Time.unscaledTime;
        var f=transform.forward;scan.Look(f.x,f.z,Mathf.Atan(view.aspect/view.projectionMatrix.m11));
    }
    float steadyAt=-1;
    bool Steady=>feed.Stand||steadyAt>=0&&Time.unscaledTime-steadyAt>1;
    double Wide=>quest!=null?quest.level.around:1;      // the later levels come from every side
    // The room has just become empty.
    void Cleared(){
        var m=mission;if(m==null||page!=Page.Game)return;
        if(!m.resting){restAt=-1;return;}
        if(restAt<0){restAt=Time.unscaledTime;Sfx(Fx.Level);Feel(Haptic.Victory);buzz.Silence();held=aim=false;chargeAt=-1;}
        if(!m.gift.placed&&Time.unscaledTime-restAt>1.6f)Between(Walk.Rest);      // no surface to lay it on: the page gives the reward
    }
    void ClearedHud(){
        var m=mission;
        Pic(new Rect(230,126,500,92),bar,new Color(ink.r,ink.g,ink.b,.5f));
        Shade(new Rect(230,134,500,42),T("ROOM CLEARED","КОМНАТА ЗАЧИЩЕНА"),30,cyan,true);
        Shade(new Rect(230,178,500,28),!m.gift.placed?T("Take a breath","Можно перевести дух"):m.gift.taken?T("Medkit taken","Аптечка взята"):T("Touch the medkit in the room","Коснись аптечки в комнате"),16,white);
        if(m.gift.placed){
            if(!m.gift.taken&&gift&&gift.activeSelf){
                Vector3 s=view.WorldToScreenPoint(gift.transform.position);
                if(s.z>0&&s.x>0&&s.x<Screen.width&&s.y>0&&s.y<Screen.height){var v=Virtual(s);Shade(new Rect(v.x-60,v.y-74,120,30),"▼",24,cyan);}else Arrow(gift.transform.position,false);
            }
            Press(Onward,T("Next","Дальше"),m.gift.taken);
        }
    }
    void ZonePage(){
        var m=mission;if(m==null){page=Page.Home;return;}
        if(walk==Walk.Rest){
            Header(T("Room cleared   ","Комната зачищена   ")+m.emptied+" / "+m.Rooms);
            Label(new Rect(50,136,420,26),T("Nobody comes back here before the end of the mission.","До конца задания сюда никто не вернётся."),16,white);
            Label(new Rect(50,170,200,24),Say(T("Health ","Здоровье "),m.hp," / "+m.rules.health),17,m.Low?orange:white);Gauge(new Rect(50,196,300,10),(float)m.hp/m.rules.health,m.Low?orange:cyan);
            if(Btn(new Rect(50,216,300,50),m.CanHeal?Say(T("Medkit: +","Аптечка: +"),m.rules.kitHeal)+Say("     x",m.kits):m.kits==0?T("No medkits","Аптечек нет"):T("Health is full","Здоровье полное")+Say("     x",m.kits),m.CanHeal&&m.hp*2<=m.rules.health))UseKit();
            if(!m.gift.taken&&Btn(new Rect(50,272,300,46),T("Take the medkit","Забрать аптечку"),true))Fetch(m);
            Label(new Rect(520,136,390,26),T("Go on where it suits you:","Продолжай там, где удобно:"),17,cyan);
            if(Btn(new Rect(520,170,390,56),T("Stay in this room","Остаться в этой комнате"),true)){Stay(m);return;}
            Label(new Rect(520,228,390,40),T("The next stage comes to you. The goals and the rewards are the same.","Следующий этап придёт к тебе. Цели и награды те же."),14,white);
            if(Btn(new Rect(520,276,390,50),T("Go to another room","Перейти в другую комнату")))Between(Walk.Move);
            Label(new Rect(520,330,390,40),T("The fight waits. There is no hurry.","Бой подождёт. Спешить некуда."),14,white);
            if(Btn(new Rect(50,398,300,49),T("Leave the mission","Выйти из задания"))){ExitGame();return;}
            return;
        }
        if(walk==Walk.Move){
            Header(T("On the way","Переход"));
            Label(new Rect(50,140,860,120),T("Lower the phone and look at your way, not at the screen. Walk calmly, never backwards, not on stairs. Stop in the middle of the next room.","Опусти телефон и смотри на дорогу, а не на экран. Иди спокойно, не пяться и не выходи на лестницу. Остановись посреди следующей комнаты."),23,white);
            Label(new Rect(50,262,860,40),T("Nothing attacks and no time is counted.","Никто не нападает, время не идёт."),18,cyan);
            if(Btn(new Rect(50,326,330,54),T("I have stopped","Я на месте"),true))Between(Walk.Scan);
            if(Btn(new Rect(395,326,330,54),T("Back","Назад")))Between(Walk.Rest);
            return;
        }
        Header(T("Look at the new room","Осмотри новую комнату"));
        if(!feed.Sees&&!Steady){
            Label(new Rect(50,140,860,60),feed.Live?Hint(feed.Trouble):T("The camera gives no picture","Камера не передаёт изображение"),22,cyan);
            if(Time.unscaledTime-walkAt>8&&Btn(new Rect(50,326,330,54),T("Start a new map","Начать новую карту"))){feed.Relearn();m.zones.Unbind();walkAt=Time.unscaledTime;}
            if(Btn(new Rect(395,326,330,54),T("Back","Назад")))Between(Walk.Rest);
            return;
        }
        var p=transform.position;var where=m.zones.Judge(p.x,p.y,p.z);float seen=(float)scan.Cover(Wide);
        if(where==Ground.Cleared||where==Ground.Same){
            Label(new Rect(50,140,860,64),T("This place is already cleared. Go a little farther, or play the next stage right here.","Это место уже зачищено. Отойди немного дальше или играй следующий этап прямо здесь."),21,orange);
            if(Btn(new Rect(50,326,330,54),T("Stay in this room","Остаться в этой комнате"),true)){Stay(m);return;}
        }else{
            Label(new Rect(50,140,860,64),where==Ground.Unsure?T("The map was lost on the way, the phone cannot compare the rooms. Is it a room where you have not fought yet?","По дороге карта потерялась, телефон не может сравнить комнаты. Это комната, где ты ещё не сражался?"):
                T("Turn slowly on the spot and show the floor and the walls. The flies come from this circle.","Медленно повернись на месте и покажи пол и стены. Мухи появятся в этом круге."),21,white);
            Sweep(new Rect(50,216,560,12),seen);
            if(seen>=1&&Btn(new Rect(50,326,330,54),where==Ground.Unsure?T("Yes, a new room","Да, новая комната"):T("Start here","Начать здесь"),true)){
                if(m.zones.Confirm(p.x,p.y,p.z,where==Ground.Unsure)){Known(m);if(m.NextRoom(false)){feed.Hold();Enter();}}
                return;
            }
            if(where==Ground.Unsure&&Btn(new Rect(50,390,330,50),T("No, stay with the cleared one","Нет, она уже зачищена"))){Stay(m);return;}
        }
        if(Btn(new Rect(395,326,330,54),T("Back","Назад")))Between(Walk.Rest);
    }
    void Stay(Mission m){
        var a=m.zones.active;var p=transform.position;
        if(a!=null&&(!a.bound||m.zones.Judge(p.x,p.y,p.z)!=Ground.Cleared))m.zones.Link(a,p.x,p.y,p.z);
        Known(m);if(m.NextRoom(true))Enter();
    }
    // The walls around and the place of the player, before the next stage puts anything there.
    void Known(Mission m){Stance();var walls=feed.Sees&&feed.Spatial?feed.Room():null;if(walls!=null)m.Learn(walls);}
    void Enter(){page=Page.Game;sign=0;levelAt=Time.time;learnAt=0;restAt=-1;blind=false;lostAt=-1;feltBites=solo.bites;Sfx(Fx.Go);Feel(Haptic.Round);}
    void Sweep(Rect r,float part){
        Gauge(r,part,part>=1?cyan:orange);
        Label(new Rect(r.x,r.y+14,r.width,24),part>=1?T("Enough: you can start","Достаточно, можно начинать"):Say(T("Seen: ","Осмотрено: "),Mathf.RoundToInt(part*100),"%"),15,part>=1?cyan:white);
    }
    // ---------- traces of shots ----------
    Marks traces;
    // Only a surface that the phone has found gets a trace. Without one there is no trace in the air.
    void Graze(Ray way,float power){
        if(!feed.Behind(way,out var at,out var up,out _))return;
        if(!traces)traces=Marks.Make();
        traces.Add(at,up,way.direction,power);sound.Play(Fx.Thud,at);endpoint=at;
    }
    // What a dead fly can fall on: everything found, and the floor beyond the seen part of it. With nothing found it falls and fades.
    readonly List<Surface> solid=new List<Surface>();
    List<Surface> Solid(){
        solid.Clear();bool floor=false;foreach(var s in solo.walls)if(!s.guess&&s.place==Place.Floor)floor=true;
        foreach(var s in solo.walls)if(!s.guess||floor&&s.place==Place.Floor||feed.Stand)solid.Add(s);
        return solid.Count>0?solid:null;
    }
}
