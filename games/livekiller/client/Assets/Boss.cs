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
    bool filmed;       // a picture of a room stands for the camera, see Capture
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
        // A slow or hot phone draws the creatures as before; so do the duel and the pages.
        bool real=filmed||feed.Live&&!feed.Simulated,shown=page==Page.Game||page==Page.Calibration;
        RoomLens.Step(view,real&&shown&&effective>0&&thermal<2&&!duel,!shown,new RoomLens.Video{noise=feed.Noise,shutter=feed.Shutter,light=dim>=0?dim:feed.Light,wide=feed.VideoWide},Covered(),Time.deltaTime);
    }
    // The part of the screen where creatures are, from 0 to 1.
    Rect Covered(){
        float x0=1,y0=1,x1=0,y1=0;var tall=view.projectionMatrix.m11*.5f;
        void Take(Vector3 p,float size){
            var s=view.WorldToViewportPoint(p);if(s.z<-size)return;float r=s.z<size*1.2f?2:size*tall/s.z,w=r*Screen.height/Mathf.Max(1,Screen.width);
            x0=Mathf.Min(x0,s.x-w);x1=Mathf.Max(x1,s.x+w);y0=Mathf.Min(y0,s.y-r);y1=Mathf.Max(y1,s.y+r);
        }
        foreach(var pair in actors)if(pair.Value)Take(pair.Value.transform.position,(float)pair.Key.size*1.6f+.03f);
        foreach(var fly in falling)if(fly)Take(fly.transform.position,fly.transform.localScale.x*1.6f+.03f);
        x0=Mathf.Clamp01(x0);y0=Mathf.Clamp01(y0);x1=Mathf.Clamp01(x1);y1=Mathf.Clamp01(y1);return x1>x0&&y1>y0?new Rect(x0,y0,x1-x0,y1-y0):new Rect(0,0,0,0);
    }
}
