using UnityEngine;
using Rift;
using Tidings=Rift.News;

// The infection of the room before the player: its picture, its line under the clock, its short messages, its sound and its taps. The rules are in Core/Outbreak.cs.
public partial class Arena {
    Growth growth;
    int toldNews,feltBoss;float newsAt=-9,beatAt,ill;Tidings newsNow;bool heart;
    public const float NewsSeconds=2.4f;
    // After a victory it goes away behind the page of the result.
    void DrawInfection(){
        var f=mission==null?null:mission.infection;
        if(f==null||duel||hunting){if(growth)growth.Clear();return;}
        if(!growth)growth=Growth.Make();
        if(mission.done&&mission.outcome==1)mission.Fade(Time.deltaTime);
        growth.Show(f.blooms,(float)f.level,transform.position,feed.Relief?feel:null,effective==0,Time.deltaTime);
        if(f.newsCount<toldNews)toldNews=0;
        if(f.newsCount>toldNews&&page==Page.Game){toldNews=f.newsCount;Announce(f.news);}
    }
    // One message at a time; a small one does not cover a big one.
    static int Weight(Tidings n)=>n==Tidings.Last||n==Tidings.Clean?3:n==Tidings.Critical||n==Tidings.Mutation||n==Tidings.NestGone?2:1;
    void Announce(Tidings n){
        if(n==Tidings.Last||n==Tidings.Clean||Time.time-newsAt>NewsSeconds||Weight(n)>=Weight(newsNow)){newsNow=n;newsAt=Time.time;}
        if(n==Tidings.Focus||n==Tidings.Spread||n==Tidings.Nest)Sfx(Fx.Grow);
        else if(n==Tidings.Mutation||n==Tidings.Critical||n==Tidings.Last){Sfx(Fx.Warn);Feel(Haptic.Stage);}
        else if(n==Tidings.FocusGone){Sfx(Fx.Wither);Feel(Haptic.Event);}
        else if(n==Tidings.NestGone){Sfx(Fx.Wither);Feel(Haptic.Nest);}
        else if(n==Tidings.Clean){Sfx(Fx.Clean);Feel(Haptic.Clean);}
    }
    string Told(Tidings n)=>n==Tidings.Focus?T("A source of infection has been found","Обнаружен очаг заражения"):n==Tidings.Spread?T("The infection is spreading","Инфекция распространяется"):
        n==Tidings.Nest?T("A new nest has appeared","Появилось новое гнездо"):n==Tidings.Mutation?T("A mutation has been detected","Обнаружена мутация"):n==Tidings.Critical?T("Critical infection","Критическое заражение"):
        n==Tidings.Last?T("100 %: defeat the boss and save the room!","100 %: победи босса и спаси помещение!"):n==Tidings.FocusGone?T("Source destroyed","Очаг уничтожен"):n==Tidings.NestGone?T("Nest destroyed","Гнездо уничтожено"):n==Tidings.Clean?T("The room is clean","Помещение очищено"):"";
    static readonly string[] stagesEn={"Clean","First traces","Spreading","Nests","Mutation","Critical"},stagesRu={"Чисто","Первые следы","Распространение","Гнёзда","Мутация","Критическое"};
    readonly System.Collections.Generic.Dictionary<int,string> sickLines=new System.Collections.Generic.Dictionary<int,string>();bool sickRu;
    // "III  Nests   54 %". Kept, so that a frame makes no new strings.
    string SickLine(Infection f){
        if(sickRu!=ru){sickRu=ru;sickLines.Clear();}
        int n=Mathf.CeilToInt((float)f.level),key=n*8+f.stage;
        if(!sickLines.TryGetValue(key,out var s))sickLines[key]=s=Infection.Roman[f.stage]+"   "+(ru?stagesRu:stagesEn)[f.stage]+"   "+n+" %";
        return s;
    }
    // In the mode of the infection it stands where the goal of a mission stands. Red only from the fifth stage on.
    void InfectionLine(Infection f,float y){
        // A dark plate: the room behind the letters may be bright and green.
        Pic(new Rect(Mid-128,y-3,256,Counts?49:34),bar,new Color(ink.r,ink.g,ink.b,.55f*Quiet));
        bool bad=f.stage>=5;float pulse=bad?.75f+.25f*Mathf.Sin(Time.time*4):1;var c=bad?HudTheme.Critical:HudTheme.Fill;c.a=pulse;
        Gauge(new Rect(Mid-110,y+2,220,7),(float)f.level/100,c);
        // The borders of the stages.
        for(int i=1;i<5;i++)Pic(new Rect(Mid-110+44*i,y+2,1.4f,7),Texture2D.whiteTexture,new Color(.05f,.07f,.06f,.85f));
        Shade(new Rect(Mid-140,y+11,280,18),SickLine(f),14,bad?HudTheme.Critical:white);
    }
    void NewsLine(float y){
        float t=Time.time-newsAt;if(newsNow==Tidings.None||t<0||t>NewsSeconds)return;
        var c=newsNow==Tidings.Critical||newsNow==Tidings.Last||newsNow==Tidings.Mutation?HudTheme.Critical:newsNow==Tidings.Clean||newsNow==Tidings.NestGone||newsNow==Tidings.FocusGone?HudTheme.Highlight:white;
        c.a=Mathf.Clamp01(t*5)*Mathf.Clamp01((NewsSeconds-t)*3);Shade(new Rect(Mid-190,y,380,24),Told(newsNow),17,c,true);
    }
    // Layers of the room under the fight, the heart at the last health, the taps of the poison and of a hit on a boss.
    void HearInfection(bool playing){
        var f=mission==null||duel||hunting?null:mission.infection;
        sound.Sick(playing&&f!=null?(float)f.level:0,playing);
        if(!playing||solo==null||duel)return;
        if(ill<=0&&solo.venomUntil>solo.tick)Feel(Haptic.Poison);ill=(solo.venomUntil-solo.tick)/120f;
        if(heart&&hp>0&&hp<=25&&Time.time>=beatAt){beatAt=Time.time+Mathf.Lerp(.72f,1.05f,hp/25f);Sfx(Fx.Beat);}
        var u=Chief();int now=u==null?mission!=null&&mission.boss!=null?mission.boss.hp:0:u.hp;if(now<feltBoss&&now>0)Feel(Haptic.Core);feltBoss=now;
    }
}
