using System.Collections.Generic;
using UnityEngine;
using Rift;

// What the infected creatures leave in the room and on the screen: infected places, webs, pollen, poison; and the words that help against the big ones.
public partial class Arena {
    readonly List<GameObject> stains=new List<GameObject>();
    int heardStuns,heardThreads,heardPulses,heardLeaps,heardBroken;
    Texture2D webbed,pollen;
    void DropBeasts(){foreach(var o in stains)o.SetActive(false);if(growth)growth.Clear();heardStuns=heardThreads=heardPulses=heardLeaps=heardBroken=0;}
    void DrawBeasts(){
        int n=solo.blights.Count;
        for(int i=0;i<stains.Count||i<n;i++){
            if(i>=stains.Count)stains.Add(Forge.Stain());
            var o=stains[i];bool on=i<n;if(o.activeSelf!=on)o.SetActive(on);if(!on)continue;
            var b=solo.blights[i];float t=b.age/120f,left=(float)Blight.Seconds-t,big=(float)Blight.Radius*Mathf.SmoothStep(0,1,t*1.4f)*Mathf.SmoothStep(0,1,left)*(1+.03f*Mathf.Sin(t*3));
            o.transform.position=new Vector3((float)b.x,(float)b.y+.004f*(i+1),(float)b.z);o.transform.localScale=new Vector3(big,1,big);
        }
        if(solo.stuns>heardStuns){Feel(Haptic.Event);foreach(var pair in actors)if(pair.Key.stunned)sound.Play(Fx.Ram,pair.Value.transform.position);}
        if(solo.pulses>heardPulses){foreach(var pair in actors)if(pair.Key.breed==Match.Parasite)sound.Play(Fx.Pulse,pair.Value.transform.position);Feel(Haptic.Warn);}
        heardStuns=solo.stuns;heardPulses=solo.pulses;
        // The voice of a creature that is going to attack: heard before it is seen.
        foreach(var pair in actors){
            var u=pair.Key;if(u.breed==0||u.stage!=Stage.Warn&&u.stage!=Stage.Attack){voiced.Remove(u);continue;}
            if(!voiced.Add(u))continue;
            var fx=u.breed==Match.Snake||u.breed==Match.Centipede||u.breed==Match.Roach?Fx.Hiss:u.breed==Match.Scorpion||u.breed==Match.Beetle||u.breed==Match.Spider||u.breed==Match.Mother?Fx.Snap:u.breed==Match.Parasite||u.breed==Match.Worm?Fx.Pulse:Fx.Husk;
            if(fx!=Fx.Husk)sound.Play(fx,pair.Value.transform.position);
        }
    }
    readonly HashSet<Unit> voiced=new HashSet<Unit>();
    // Over the picture of the room, under the buttons. The middle stays clear enough to aim.
    void Ills(){
        if(solo==null||duel)return;
        var all=new Rect(-origin.x/scale,-origin.y/scale,Screen.width/scale,Screen.height/scale);
        float web=(solo.webUntil-solo.tick)/120f,dust=(solo.dustUntil-solo.tick)/120f,ill=(solo.venomUntil-solo.tick)/120f;
        if(dust>0){if(!pollen)pollen=Resources.Load<Texture2D>("Hud/Pollen");Pic(all,pollen,new Color(1,1,1,.75f*Mathf.Clamp01(dust*.9f)));}
        if(web>0){if(!webbed)webbed=Resources.Load<Texture2D>("Hud/Webbed");Pic(all,webbed,new Color(1,1,1,.85f*Mathf.Clamp01(web)));}
        if(ill>0)Pic(all,glow,new Color(.24f,.62f,.08f,Mathf.Clamp01(ill)*(.34f+.14f*Mathf.Sin(Time.time*5))));
    }
    Unit Chief(){if(solo!=null)foreach(var u in solo.units)if(u.Chief)return u;return null;}
    // The name, the health and what helps now.
    bool ChiefHud(){
        var u=Chief();if(u==null)return false;
        Gauge(new Rect(Mid-150,Under+2,300,7),(float)Mathf.Max(0,u.hp)/u.full,u.open?cyan:orange);
        bool warns=u.stage==Stage.Warn;string help=null;
        if(mission!=null&&mission.spits.Count>0)help=T("Shoot the web or lean aside!","Сбей паутину или уклонись!");
        else if(u.breed==Match.Mother)help=warns?u.style==3?T("She calls her brood: strike the sac!","Зовёт выводок: бей в брюшко!"):u.style==2?T("She is about to throw a web!","Готовит паутину!"):T("She is about to jump!","Сейчас прыгнет!"):null;
        else if(u.breed==Match.Parasite)help=warns?u.style==1?T("It wakes the others: hit the core!","Усиливает рой: бей в ядро!"):u.style==2?T("It infects the floor: hit the core!","Заражает пол: бей в ядро!"):T("Tentacles: lean aside or shoot!","Щупальца: уклонись или стреляй!"):u.open?T("The core is open: strike!","Ядро открыто: бей!"):null;
        Shade(new Rect(Mid-170,Under+10,340,18),help??T(u.kin.en,u.kin.ru),13,warns?orange:u.open?cyan:white);return true;
    }
}
