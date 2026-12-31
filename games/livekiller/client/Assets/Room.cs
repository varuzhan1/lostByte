using UnityEngine;
using Rift;

// What the player sees of the real room: getting ready, the loss of the place, and drops of blood on the screen.
public partial class Arena {
    // Before a game, and again after a pause.
    void Ready(){
        bool waits=!feed.Live&&!feed.Stand,seeks=!duel&&!waits&&!Steady;float seen=feed.Stand||resuming||scanned?1:(float)scan.Cover(waveChoice?Wide:.5);
        Header(resuming?T("Back to the room","Возвращение в комнату"):T("Look around","Осмотрись"));
        string how=waits?T("Waiting for the camera…","Ожидание камеры…"):
            seeks?Hint(resuming?1:feed.Trouble):
            !duel?T("The flies live in your room, on every side. Turn and take small steps: they stay where they are. The mark is always in the middle of the screen.","Мухи живут в твоей комнате, со всех сторон. Поворачивайся и делай небольшие шаги: они остаются на своих местах. Прицел всегда в центре экрана."):
            T("Next you choose the room of the duel and find the tag.","Дальше выберешь комнату дуэли и найдёшь метку.");
        Label(new Rect(50,135,850,92),how,21,seeks?cyan:white);
        Label(new Rect(50,226,850,52),T("Make sure there is enough free space around you. Watch your surroundings.","Убедитесь, что вокруг достаточно свободного места. Следите за окружающей обстановкой."),17,orange);
        if(!duel&&!waits&&!seeks){
            if(seen<1)Sweep(new Rect(50,282,560,10),seen);
            else Label(new Rect(50,280,850,28),feed.Surfaces>1?T("Surfaces found: ","Найдено поверхностей: ")+feed.Surfaces:T("Look slowly at the floor and the walls: the flies will sit down there.","Медленно посмотри на пол и стены: мухи будут на них садиться."),17,cyan);
        }
        // A nest needs a found surface; if the phone finds none for long, the floor under the feet is taken.
        if(!waits&&!seeks&&seen>=1&&!resuming&&quest!=null&&quest.nests>0&&feed.Spatial&&!feed.Stand&&feed.Surfaces==0&&Time.unscaledTime-calibrationStart<25)Label(new Rect(50,326,850,50),T("The nests stick to walls and furniture: show the phone a wall or the floor.","Гнёзда держатся на стенах и мебели: покажи телефону стену или пол."),17,cyan);
        else if(!waits&&!seeks&&seen>=1&&Row(3,T("Ready","Готов"),true)){if(!duel)scanned=true;StartCalibrated();return;}
        // After a pause the player may stand in another place.
        if(resuming&&feed.Spatial&&Btn(new Rect(395,326,340,50),T("Start from this place","Начать с этого места"))){feed.Relearn();lastLive=Time.unscaledTime;if(solo!=null)solo.Forget();fitted=false;learnAt=0;Moved();}
        Back();
    }
    string Hint(int trouble)=>trouble==2?T("Too fast. Hold the phone still for a moment.","Слишком быстро. Задержи телефон на мгновение."):
        trouble==3?T("Point the camera slowly at the things around you","Медленно направьте камеру на окружающие предметы"):
        trouble==4?T("Not enough light","Недостаточно света"):T("Finding your place in the room…","Восстанавливаем отслеживание…");
    bool scanned;      // the player has already looked around since the start of the program
    // A new middle of the room: the old places mean nothing any more, but what has been cleared stays cleared.
    void Moved(){
        var m=mission;if(m==null)return;var a=m.zones.active;m.zones.Unbind();if(a!=null)m.zones.Link(a,0,0,0);
    }

    // ---------- drops on the screen ----------
    // They stay on the glass, not in the room: they do not move with the turn of the phone, run down a little and fade.
    struct Drop { public float x,y,size,since,life,run,power; public int cell; public bool sick; }
    const int MostDrops=12;
    readonly Drop[] wet=new Drop[MostDrops];
    int splats,nextDrop;
    float bloodClock;
    static float Any(float a,float b)=>a+(b-a)*(float)dice.NextDouble();
    static readonly System.Random dice=new System.Random(5);
    void Splash(Vector3 at,float size,bool sick=false){
        if(Effects<=0)return;
        var p=Quaternion.Inverse(transform.rotation)*(at-transform.position);float far=p.magnitude;
        if(far>2.6f||p.z<0&&far>.7f)return;                         // too far to reach the glass, or behind the back
        float near=Mathf.Clamp01((2.6f-far)/2.0f),big=Mathf.Clamp(size/.16f,.7f,1.8f);
        int n=Mathf.RoundToInt(Mathf.Lerp(1,6,near*near)*Mathf.Lerp(.7f,1.3f,(big-.7f)/1.1f)*Mathf.Lerp(.5f,1,Effects));
        for(int i=0;i<n;i++){
            var d=new Drop{sick=sick};
            for(int k=0;k<12;k++){d.x=Any(20,940);d.y=Any(30,430);if(Free(d.x,d.y))break;d.x=-99;}
            if(d.x<0)continue;
            float kind=Any(0,1);
            d.size=(kind<.5f?Any(34,62):kind<.88f?Any(80,135):Any(160,215))*Mathf.Lerp(.7f,1.15f,near)*Mathf.Sqrt(big);
            d.life=d.size<66?Any(.4f,1):d.size<145?Any(.8f,1.8f):Any(1.6f,2.5f);
            d.run=Any(3,11)*(d.size/110);d.power=Mathf.Lerp(.5f,.92f,near);d.cell=dice.Next(8);d.since=bloodClock+Any(0,.05f);
            wet[nextDrop]=d;nextDrop=(nextDrop+1)%MostDrops;splats=Mathf.Min(MostDrops,splats+1);
        }
    }
    // The middle, the health and the buttons stay clean.
    bool Free(float x,float y){
        float a=(x-480)/190,b=(y-240)/120;if(a*a+b*b<1||y<100&&(x<270||x>320&&x<640)||y<185&&x<190)return false;
        foreach(var pad in new[]{pads.fire,pads.reload,pads.kit,pads.aim,pads.pause,pads.stick,pads.swap,pads.change}){float u=x-pad.CX,v=y-pad.CY,r=pad.w*.5f+34;if(u*u+v*v<r*r)return false;}
        return true;
    }
    void Drops(){
        for(int i=0;i<splats;i++){
            var d=wet[i];float t=bloodClock-d.since;if(t<0||t>=d.life)continue;
            float alpha=d.power*Mathf.Clamp01(t*22)*Mathf.SmoothStep(0,1,(d.life-t)/(d.life*.55f)),wide=d.size*(.82f+.18f*Mathf.Clamp01(t*14)),tall=wide*(1+.10f*t);
            GUI.color=new Color(1,1,1,alpha);
            GUI.DrawTextureWithTexCoords(new Rect(d.x-wide*.5f,d.y-wide*.5f+d.run*t,wide,tall),d.sick?dropsSick:drops,new Rect(d.cell%4*.25f,d.cell/4*.5f,.25f,.5f));
        }
        GUI.color=Color.white;
    }
#if UNITY_IOS && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int LKCalm();
    static bool SystemCalm()=>LKCalm()!=0;
#else
    static bool SystemCalm()=>false;
#endif
}
