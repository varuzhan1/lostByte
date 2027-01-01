using UnityEngine;
using System.Collections.Generic;
using Rift;

// Virus Green: the colours, the letters and the pictures of the screen, one place for all of them.
public static class HudTheme {
    public static readonly Color Primary=Hex(0x31B438),Highlight=Hex(0x50CB48),Dark=Hex(0x155720),Deep=Hex(0x0B2912),
        Panel=Hex(0x101412),Button=Hex(0x141715),White=Color.white,Second=Hex(0xD8DED9),Off=Hex(0x707770),
        Fill=Hex(0x3FCA28),Spent=Hex(0x2B7721),Critical=Hex(0xF0402F);
    static Color Hex(int c)=>new Color((c>>16&255)/255f,(c>>8&255)/255f,(c&255)/255f);
    public static Font Plain,Heavy;      // Roboto, Apache License 2.0
    public static Texture2D Health,Segment,Ammo,Rounds,Title,Bio,Fire,FireOn,Reload,Aim,Kit,Badge,On,Arc,Pause,Stick,Knob;
    public static void Load(){
        Plain=Resources.Load<Font>("Fonts/Roboto-Bold");Heavy=Resources.Load<Font>("Fonts/Roboto-BlackItalic");
        Texture2D Art(string n)=>Resources.Load<Texture2D>("Hud/"+n);
        Health=Art("Health");Segment=Art("Segment");Ammo=Art("Ammo");Rounds=Art("Rounds");Title=Art("Title");Bio=Art("Bio");
        Fire=Art("Fire");FireOn=Art("FireOn");Reload=Art("Reload");Aim=Art("Aim");Kit=Art("Kit");Badge=Art("Badge");On=Art("On");Arc=Art("Arc");
        Pause=Art("Pause");Stick=Art("Stick");Knob=Art("Knob");
    }
}
// The screen of a match. Positions are pixels of the approved picture, see TouchLayout.
public partial class Arena {
    // ---------- buttons ----------
    enum Key { Fire, Aim, Reload, Kit, Pause, Ammo, Change }
    const int Keys=7;
    readonly float[] dip=new float[Keys],pushedAt=new float[Keys];
    void Push(Key key){pushedAt[(int)key]=Time.unscaledTime+.07f;}
    // How deep a button is pressed, 0..1: down in 60 ms, up in 100 ms. Only the picture moves, the place of the touch stays.
    float Dip(Key key,bool down){
        int i=(int)key;down|=Time.unscaledTime<pushedAt[i];
        return dip[i]=Mathf.MoveTowards(dip[i],down?1:0,Time.unscaledDeltaTime/(down?.06f:.10f));
    }
    // The plates of the pictures are drawn with the usual opacity of 90 %.
    float Quiet=>Mathf.Min(1,opacity/.9f);
    static Rect Around(float x,float y,float look,float grow=1){float r=look*.5f*58/46*grow;return new Rect(x-r,y-r,r*2,r*2);}
    Rect Round(TouchLayout.Pad pad,Texture2D art,float dip,float alpha=1){
        var r=Around(pad.CX,pad.CY,pad.look,1-.07f*dip);Pic(r,art,new Color(1,1,1,Quiet*alpha));return r;
    }
    Rect Panel(float x,float y,float w,float h)=>new Rect(pads.X(x),pads.Y(y),w*pads.k,h*pads.k);
    // A height of capital letters on the picture gives the size of the letters.
    int Letters(float capital)=>Mathf.Max(8,Mathf.RoundToInt(capital*pads.k/.711f));
    // ---------- panels ----------
    float shownHp=-1;
    void Health(int value,int most){
        float full=Mathf.Max(1,most),part=value/full*100;bool low=value*100<=most*config.balance.lowHealth;
        shownHp=shownHp<0||part>shownHp+60?part:Mathf.MoveTowards(shownHp,part,Time.unscaledDeltaTime*90);
        Pic(Panel(37,107,448,76),HudTheme.Health,new Color(1,1,1,Quiet));
        for(int i=0;i<5;i++){
            // A part goes out smoothly while its last quarter is lost.
            float lit=Mathf.Clamp01((shownHp-i*20)/5);
            Pic(Panel(125.6f+i*51.7f,130.6f,55,32),HudTheme.Segment,Color.Lerp(HudTheme.Spent,low?HudTheme.Critical:HudTheme.Fill,lit));
        }
        Title(Panel(376,122,109,48),Say(value),Letters(value>99?28:33),low?HudTheme.Critical:white);
    }
    int namedGun=-1;float namedAt=-9;
    void Magazine(Emitter gun){
        float d=Dip(Key.Ammo,false);var r=Panel(37,190,274.7f,78);
        if(d>0){r.x+=r.width*.02f*d;r.y+=r.height*.02f*d;r.width*=1-.04f*d;r.height*=1-.04f*d;}
        Pic(r,HudTheme.Ammo,new Color(1,1,1,Quiet));
        if(namedGun!=weapon){namedGun=weapon;namedAt=Time.time;}
        if(Melee){Title(Panel(52,205,230,48),Called(weapon),Letters(22),white);return;}
        Pic(Panel(68.3f,205,51.4f,46.6f),HudTheme.Rounds,white);
        string s=Say("",ammo,Slash(gun.magazine));
        Title(Panel(130,204,162,48),s,Letters(s.Length>5?25:34),ammo*4<=gun.magazine?HudTheme.Critical:white);
        // The name of a weapon is told when it is taken, then the line is free again.
        float t=Time.time-namedAt;
        if(t<2){var c=white;c.a=Mathf.Clamp01((2-t)*3);Shade(Panel(41,268,266,34),gun.title,Letters(19),c);}
    }
    void Clock(int seconds,bool ends){
        Pic(Panel2(693,90,378,92),HudTheme.Title,new Color(1,1,1,Quiet));
        Pic(Panel2(775,101,68,68),HudTheme.Bio,HudTheme.Fill);
        Title(Panel2(850,107,160,52),Minute(seconds),Letters(36),ends&&seconds<=10?HudTheme.Critical:white);
    }
    Rect Panel2(float x,float y,float w,float h)=>new Rect(pads.M(x),pads.Y(y),w*pads.k,h*pads.k);
    // The middle of the panel of time and the line under it: the goal of the moment is written there.
    float Mid=>pads.M(881);
    float Under=>pads.Y(184);
    readonly Dictionary<int,string> ofs=new Dictionary<int,string>(),slashes=new Dictionary<int,string>(),minutes=new Dictionary<int,string>();
    string Of(int n){if(!ofs.TryGetValue(n,out var s))ofs[n]=s=" / "+n;return s;}
    string Slash(int n){if(!slashes.TryGetValue(n,out var s))slashes[n]=s="/"+n;return s;}
    string Minute(int n){n=Mathf.Clamp(n,0,5999);if(!minutes.TryGetValue(n,out var s))minutes[n]=s=(n/60).ToString("00")+":"+(n%60).ToString("00");return s;}
    void SoloHud(){
        Health(hp,config.balance.health);
        bool ends=!solo.campaign||mission!=null&&mission.SecondsLeft>=0;
        Clock(!solo.campaign?Mathf.CeilToInt(seconds):ends?Mathf.CeilToInt((float)mission.SecondsLeft):solo.tick/Match.Rate,ends);
        // Points and the series are small: they stand under the pause.
        float x=pads.pause.CX,y=pads.Y(200);
        Shade(new Rect(x-60,y,120,20),Say(score),16,white,true);
        int many=solo.Multiplier;if(many>1)Shade(new Rect(x-60,y+18,120,18),Say("x",many),14,cyan,true);
        if(solo.campaign){AidHud();FootHud();if(solo.BonusOpen&&solo.combo>1&&Time.time-namedAt>=2)Shade(Panel(41,268,266,34),Say(T("To a medkit ","До аптечки "),Mathf.Min(solo.combo,solo.Streak),Of(solo.Streak)),12,white);}
        if(mission!=null)return;
        if(solo.campaign){
            Gauge(new Rect(Mid-80,Under+3,160,5),(float)solo.cleared/solo.Now.flies,cyan);
            Shade(new Rect(Mid-130,Under+9,260,20),Say(Say(T("Level ","Уровень "),solo.level,T("     Flies ","     Мухи ")),solo.cleared,Of(solo.Now.flies)),14,white);
        }else Shade(new Rect(Mid-100,Under+2,200,18),Say(T("Hits ","Попадания "),hits,Of(config.balance.trainingGoal)),14,white);
    }
    void AidHud(){
        bool can=solo.CanHeal;float alpha=can?1:.5f;
        var r=Round(pads.kit,HudTheme.Kit,Dip(Key.Kit,false),alpha);if(can&&solo.Low)Pic(r,HudTheme.On,white);
        float k=pads.kit.look/120,x=pads.kit.CX+(Tilted?38:left?40:-40)*k,y=pads.kit.CY+39*k;
        Pic(Around(x,y,52*k),HudTheme.Badge,new Color(1,1,1,Quiet*alpha));
        Title(new Rect(x-20,y-15,40,30),Say(solo.Aid),Mathf.RoundToInt(31*k),can?white:HudTheme.Off);
        if(!Application.isMobilePlatform&&Input.touchCount==0&&Tap(pads.kit)){Push(Key.Kit);UseKit();}
    }
    // The other weapon: its picture turns in while the hands change.
    float changedAt=-9;
    void ChangeHud(){
        int other=Following(weapon);if(other==weapon)return;
        var r=Round(pads.change,HudTheme.Badge,Dip(Key.Change,false));float t=Calm?1:Mathf.Clamp01((Time.unscaledTime-changedAt)/.24f),s=1-(1-t)*(1-t);
        float wide=pads.change.look*.88f,high=wide/2;      // its own picture in its own paint
        var kept=GUI.matrix;Vector3 middle=r.center;GUI.matrix=kept*Matrix4x4.TRS(middle,Quaternion.Euler(0,0,-50*(1-s)),Vector3.one*(.6f+.4f*s))*Matrix4x4.TRS(-1*middle,Quaternion.identity,Vector3.one);
        Thumb(new Rect(middle.x-wide/2,middle.y-high/2,wide,high),other,PaintOf(other),new Color(1,1,1,s));GUI.matrix=kept;
        // Cartridges that wait in it; the swatter needs none.
        if(!duel&&config.weapons[other].mode!=FireMode.Swing)Shade(new Rect(middle.x-30,middle.y+pads.change.look*.26f,60,16),Say(solo.Left(other)),11,solo.Left(other)>0?white:orange);
    }
    // The way of a reload runs around the button.
    void ReloadHud(bool empty){
        var r=Round(pads.reload,HudTheme.Reload,Dip(Key.Reload,false),!Reloading&&ammo>=Gun.magazine?.6f:1);
        if(!Reloading){if(empty)Pic(r,HudTheme.On,white);return;}
        const int parts=20;float done=ReloadPart*parts;var kept=GUI.matrix;Vector3 middle=r.center;var back=Matrix4x4.TRS(-1*middle,Quaternion.identity,Vector3.one);
        for(int i=0;i<parts&&i<done;i++){
            GUI.matrix=kept*Matrix4x4.TRS(middle,Quaternion.Euler(0,0,(i+.5f)*360f/parts),Vector3.one)*back;
            Pic(r,HudTheme.Arc,new Color(1,1,1,Mathf.Clamp01(done-i)));GUI.matrix=kept;
        }
    }
    // The passage between two levels: a line opens, the name of the level comes in, the line closes.
    void LevelBanner(){
        float length=shownLevel<0?(float)config.balance.levelPauseSeconds:1.7f,t=Time.time-levelAt;
        if(!solo.campaign||t<0||t>length)return;
        bool passed=shownLevel<0;float turn=length*.46f;bool next=!passed||t>turn;
        float local=passed?next?t-turn:t:t,left=passed&&!next?turn-t:length-t;
        float show=Mathf.SmoothStep(0,1,local*5)*Mathf.SmoothStep(0,1,left*4),wide=Mathf.SmoothStep(0,1,t*3)*Mathf.SmoothStep(0,1,(length-t)*3);
        Pic(new Rect(480-330*wide,136,660*wide,132),bar,new Color(ink.r,ink.g,ink.b,.34f*wide));
        Box(new Rect(480-250*wide,150,500*wide,1.5f),cyan,.9f*wide);Box(new Rect(480-250*wide,252,500*wide,1.5f),cyan,.9f*wide);
        int number=passed&&next?solo.level+1:solo.level;
        var c=next?white:cyan;
        Big(next?Say(T("LEVEL ","УРОВЕНЬ "),number):T("LEVEL CLEARED","УРОВЕНЬ ПРОЙДЕН"),c,(next?.74f:.60f)+.10f*(1-Mathf.SmoothStep(0,1,local*3)),show,186);
        var small=white;small.a=show;
        if(next)Shade(new Rect(280,216,400,28),Say(T("Flies: ","Мух: "),config.balance.levels[Mathf.Clamp(number-1,0,solo.Levels-1)].flies),19,small);
        else if(config.balance.levelHeal>0)Shade(new Rect(280,216,400,28),Say(T("Health +","Здоровье +"),config.balance.levelHeal),19,small);
    }
    // Bars, signs and numbers in the room: a real room has none, so they are only for those who ask for them.
    bool overhead;
    void Points(){
        if(!overhead)return;
        for(int i=0;i<pops.Length;i++){
            var p=pops[i];float t=(Time.time-p.since)/.9f;
            if(p.points==0||t<0||t>=1)continue;
            Vector3 s=view.WorldToScreenPoint(p.at);if(s.z<=0)continue;
            var v=Virtual(s);float jump=1+.55f*Mathf.Exp(-t*14),alpha=Mathf.Clamp01((1-t)*2.6f);
            var c=p.kill?cyan:white;c.a=alpha;int size=Mathf.RoundToInt((p.kill?27:20)*jump);
            Shade(new Rect(v.x-90,v.y-44-46*(1-(1-t)*(1-t)),180,34),Say("+",p.points),size,c,true);
            if(p.kill&&p.many>1){c=white;c.a=alpha;Shade(new Rect(v.x-60,v.y-20-46*(1-(1-t)*(1-t)),120,20),Say("x",p.many),14,c);}
        }
    }
    void PauseHud(){
        float d=Dip(Key.Pause,false),w=96*pads.k*(1-.07f*d),h=84*pads.k*(1-.07f*d);
        Pic(new Rect(pads.pause.CX-w/2,pads.pause.CY-h/2,w,h),HudTheme.Pause,new Color(1,1,1,Quiet));
    }
    void Hud(){
        // Touches are read in ControlsInput; on a phone only the drawing pass is needed.
        var now=Event.current.type;
        if(now!=EventType.Repaint&&(Application.isMobilePlatform||now!=EventType.MouseDown&&now!=EventType.MouseUp))return;
        if(!duel&&blind){Blind();PauseHud();if(!Application.isMobilePlatform&&Input.touchCount==0&&Tap(pads.pause))Pause();return;}
        // Bites redden the edges of the screen; weak health makes them pulse.
        float red=hitAt>Time.time?Mathf.Clamp01((hitAt-Time.time)/.35f)*.85f:0;
        if(hp>0&&hp*100<=(duel?snap.maxHp:config.balance.health)*config.balance.lowHealth)red=Mathf.Max(red,.30f+.16f*Mathf.Sin(Time.time*5));
        Drops();Ills();
        if(red>0)Pic(new Rect(-origin.x/scale,-origin.y/scale,Screen.width/scale,Screen.height/scale),glow,new Color(.80f,.07f,.04f,red*(.55f+.45f*Effects)));
        if(!duel&&overhead)foreach(var pair in actors){
            var u=pair.Key;if(u.stage==Stage.Spawn||u.hp>=u.full&&u.stage!=Stage.Warn&&u.stage!=Stage.Attack)continue;
            Vector3 p=view.WorldToScreenPoint(pair.Value.transform.position);
            if(p.z<=0)continue;
            var v=Virtual(p);float top=Mathf.Max(Under+30,v.y-240*view.projectionMatrix.m11*(float)u.size*.5f/Mathf.Max(.3f,p.z)-12);
            if(u.hp<u.full)Gauge(new Rect(v.x-24,top,48,5),(float)u.hp/u.full,orange);
            if(u.stage==Stage.Warn||u.stage==Stage.Attack){
                // The shape of the sign tells who attacks, the bar tells when: nothing depends on colour or sound.
                Shade(new Rect(v.x-40,top-36,80,32),threat[Mathf.Clamp(u.mood,0,threat.Length-1)],28,orange,true);
                if(u.stage==Stage.Warn&&u.kind<Mission.Nest)Gauge(new Rect(v.x-22,top-6,44,4),(u.age-u.since)/(float)(solo.Warning(u)*Match.Rate),white);
            }
        }
        if(duel)DuelHud();else if(hunting)HuntHud();else SoloHud();
        PauseHud();ClipHud();
        Vector2 c=Virtual(new Vector2(Screen.width*.5f,Screen.height*.5f));
        // The reticle never tells what is under it; it only confirms a hit that has already happened.
        bool hit=Time.time<flashAt;float wide=(hit?52:45)*pads.k*(duel||Melee?1:1+.42f*Mathf.Min(1.6f,Mathf.Max(0,(float)hand.Cone(weapon,aim,Gun.kick)-(aim?0:Hand.Of(weapon).hip))));
        // Nothing lies over the reticle: during a title there is none.
        if(!Titled)Pic(new Rect(c.x-wide,c.y-wide,wide*2,wide*2),cross,hit?HudTheme.Critical:white);
        if(duel)DuelOverlay();else if(hunting){Points();if(!Early)Arrows();HuntOverlay();}else {Points();BiteHud();if(mission!=null&&mission.resting)ClearedHud();else{Arrows();if(mission!=null)MissionHud();else LevelBanner();}}
        if(chargeAt>=0)Gauge(new Rect(c.x-50,c.y+38,100,6),(Time.time-chargeAt)/.65f,cyan);
        var gun=Gun;
        bool empty=ammo<=0&&!Reloading;
        if(Melee){if(Time.time-farAt<1.1f)Shade(new Rect(c.x-190,c.y+46,380,26),T("Too far: come closer","Далеко: подойди ближе"),17,cyan);}
        else if(Reloading)Shade(new Rect(c.x-150,c.y+46,300,24),T("Reloading","Перезарядка"),14,white);
        else if(empty)Shade(new Rect(c.x-190,c.y+46,380,26),T("Empty: press reload","Магазин пуст: перезаряди"),dryAt>Time.time?19:16,orange);
        var f=Round(pads.fire,HudTheme.Fire,Dip(Key.Fire,held));if(held)Pic(f,HudTheme.FireOn,white);
        if(gun.mode==FireMode.Hold)Shade(new Rect(pads.fire.CX-50,pads.fire.CY+pads.fire.look*.31f,100,20),T("HOLD","УДЕРЖИ"),11,white);
        if(!Melee){var a=Round(pads.aim,HudTheme.Aim,Dip(Key.Aim,false));if(aim)Pic(a,HudTheme.On,white);ReloadHud(empty);}
        ChangeHud();
        if(Tilted){
            Round(pads.stick,HudTheme.Stick,0);
            float r=pads.stick.look*.5f,far=r*.36f;
            Pic(Around(pads.stick.CX+stick.x*far,pads.stick.CY+stick.y*far,r*.82f),HudTheme.Knob,new Color(1,1,1,Quiet));
        }
        Magazine(gun);
        // Editor and desktop checks use the mouse for the same pads.
        if(Application.isMobilePlatform||Input.touchCount>0)return;
        if(Tap(pads.pause)){Pause();return;}
        if(!Melee&&Tap(pads.aim)){Push(Key.Aim);aim=!aim;}
        if(Tap(pads.swap)){Push(Key.Ammo);Next();}
        if(Tap(pads.change)){Push(Key.Change);Next();}
        if(!Melee&&Tap(pads.reload)){Push(Key.Reload);Recharge();}
    }
    // A large title in the middle of the screen: the beginning of a mission, a passage between two levels, a cleared room, the way back.
    const float Opening=2.4f;
    bool Titled{get{
        if(duel||hunting&&!Early)return false;if(hunting)return true;float t=Time.time-levelAt;
        if(mission!=null)return mission.resting||mission.Away||sign<=1&&t>=0&&t<=Opening;
        return solo.campaign&&t>=0&&t<=(shownLevel<0?(float)config.balance.levelPauseSeconds:1.7f);
    }}
    bool Tap(TouchLayout.Pad pad)=>GUI.Button(BoundsOf(pad),GUIContent.none,GUIStyle.none);
}
