using System.Collections.Generic;
using UnityEngine;
using Rift;

// What is seen and heard of the attacks of the bosses, and the light of the real room on everything the game draws into it.
public partial class Arena {
    readonly List<GameObject> spitViews=new List<GameObject>(),webViews=new List<GameObject>();
    int spitsSeen,callsSeen;
    void DrawSpits(){
        int n=mission==null?0:mission.spits.Count;
        for(int i=0;i<spitViews.Count||i<n;i++){
            if(i>=spitViews.Count){spitViews.Add(Forge.Spit());webViews.Add(null);}
            bool web=i<n&&mission.spits[i].web;if(web&&!webViews[i])webViews[i]=Forge.Web();
            if(webViews[i]&&webViews[i].activeSelf!=web)webViews[i].SetActive(web);if(web&&spitViews[i].activeSelf)spitViews[i].SetActive(false);
            var o=web?webViews[i]:spitViews[i];bool on=i<n;if(o.activeSelf!=on)o.SetActive(on);if(!on)continue;
            var s=mission.spits[i];var way=new Vector3((float)s.vx,(float)s.vy,(float)s.vz);
            o.transform.position=new Vector3((float)s.x,(float)s.y,(float)s.z);
            // It wobbles in the air and spins around its way.
            if(web){o.transform.rotation=Quaternion.LookRotation(way)*Quaternion.Euler(0,0,s.age*2.2f);o.transform.localScale=Vector3.one*(.05f+.17f*Mathf.Min(1,s.age/70f));continue;}
            float a=s.age*.16f,w=.13f*Mathf.Sin(a*2.3f);
            o.transform.rotation=Quaternion.LookRotation(way)*Quaternion.Euler(0,0,a*57);
            o.transform.localScale=new Vector3(1+w,1-w,1+.5f*w)*(.13f*Mathf.Min(1,s.age/10f));
        }
        if(mission==null){spitsSeen=callsSeen=0;return;}
        if(mission.spat>spitsSeen){Sfx(Fx.Slap);Feel(Haptic.Warn);}
        if(mission.calls>callsSeen){Sfx(Fx.Warn);Feel(Haptic.Warn);}
        spitsSeen=mission.spat;callsSeen=mission.calls;
    }
    void DropSpits(){foreach(var o in spitViews)o.SetActive(false);foreach(var o in webViews)if(o)o.SetActive(false);}
    // A spit was hit in the air.
    void Splat(){
        var at=new Vector3((float)solo.parryX,(float)solo.parryY,(float)solo.parryZ);
        Forge.Bleed(at,at-transform.position,.12f,false,Effects);sound.Play(Fx.Burst,at);
    }
    // What the boss does now and what helps against it.
    string Trick(Mission m){
        if(m.spits.Count>0)return T("Shoot the spit or lean aside!","Сбей плевок или уклонись!");
        if(m.boss==null||m.boss.stage!=Stage.Warn)return null;
        return m.act==Mission.Call?T("She calls the swarm: interrupt her!","Зовёт рой: сбей её!"):
            m.act==Mission.Flank?T("She goes behind your back!","Заходит за спину!"):
            m.act==Mission.Spew?T("It is about to spit: strike!","Готовит плевок: бей!"):null;
    }
    // The flies are as bright and as warm as the room, but never so dark that they are lost in it.
    Color lamp=Color.white;
    float dim=-1;      // a room of the camera man, see Capture/Shots.cs
    static readonly int Lamp=Shader.PropertyToID("_Room");
    void Lit(){
        var want=Color.white;
        if(dim>=0||feed.Live&&!feed.Simulated){
            float power=Mathf.Clamp(.46f+1.08f*(dim>=0?dim:feed.Light),.46f,1.15f);
            want=Color.Lerp(Color.white,feed.Warmth,.35f)*power;
        }
        lamp=Color.Lerp(lamp,want,1-Mathf.Exp(-3*Time.deltaTime));lamp.a=1;Shader.SetGlobalColor(Lamp,lamp);
        RoomLight.Step(effective==0||duel?null:feed.Around,feed.AroundBytes,feed.AroundTurn,Time.deltaTime);
    }
}
