#if LK_CAPTURE
// Shots.exe -shots FOLDER -lang ru -room: a furnished room on a computer. The furniture is photographed once, then the photo is the "camera"
// and the furniture itself is invisible and only hides the flies, exactly as the relief of a phone does. It does not show how well a phone measures.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Rift;
public partial class Arena {
    readonly List<GameObject> furniture=new List<GameObject>();
    void Thing(float x0,float y0,float z0,float x1,float y1,float z1,Color c){
        var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.layer=29;o.transform.position=new Vector3(x0+x1,y0+y1,z0+z1)*.5f;o.transform.localScale=new Vector3(x1-x0,y1-y0,z1-z0);
        o.GetComponent<MeshRenderer>().material.color=c;furniture.Add(o);
    }
    List<Surface> Furnish(){
        Color wall=new Color(.74f,.72f,.68f),wood=new Color(.55f,.38f,.24f),cloth=new Color(.36f,.45f,.52f);
        Thing(-3,-2,-3,3,-1.45f,3.4f,new Color(.50f,.44f,.38f));Thing(-3,1.15f,-3,3,1.6f,3.4f,Color.white*.86f);Thing(-3,-2,2.7f,3,1.6f,3.2f,wall);Thing(-2.6f,-2,-3,-2.2f,1.6f,3,wall*.95f);Thing(2.2f,-2,-3,2.6f,1.6f,3,wall*.92f);Thing(-3,-2,-2.4f,3,1.6f,-2,wall);
        Thing(-1.7f,-1.45f,1.8f,.1f,-1.0f,2.55f,cloth);Thing(-1.7f,-1.45f,2.45f,.1f,-.45f,2.7f,cloth*.9f);      // a sofa
        Thing(-.75f,-.62f,1.05f,.35f,-.57f,1.5f,wood);Thing(-.7f,-1.45f,1.1f,-.63f,-.62f,1.17f,wood*.8f);Thing(.22f,-1.45f,1.1f,.29f,-.62f,1.17f,wood*.8f);      // a table
        Thing(.95f,-1.45f,1.5f,1.75f,.62f,2.1f,wood*1.15f);Thing(-1.35f,-.1f,1.35f,-1.08f,.30f,1.62f,new Color(.86f,.74f,.42f));      // a cupboard, a hanging lamp
        Physics.SyncTransforms();
        Surface S(Place p,float x,float y,float z,float ax,float ay,float az,float bx,float by,float bz)=>new Surface(p,new double[]{x,y,z},new double[]{ax,ay,az},new double[]{bx,by,bz});
        return new List<Surface>{S(Place.Floor,0,-1.45f,.3f,2.2f,0,0,0,0,2.3f),S(Place.Ceiling,0,1.15f,.3f,2.2f,0,0,0,0,2.3f),S(Place.Wall,0,-.15f,2.7f,2.2f,0,0,0,1.3f,0),S(Place.Wall,-2.2f,-.15f,.3f,0,0,2.4f,0,1.3f,0),S(Place.Wall,2.2f,-.15f,.3f,0,0,2.4f,0,1.3f,0),S(Place.Table,-.2f,-.57f,1.275f,.55f,0,0,0,0,.225f)};
    }
    IEnumerator Furnished(){
        OwnAll();quest=story.quests[1];weapon=Emitter.Swatter;StartSolo(true);bare=Photo=true;levelAt=-99;yield return new WaitForSeconds(.5f);
        var planes=Furnish();ClearUnits();solo.units.Clear();page=Page.Pause;yield return null;yield return null;
        var target=new RenderTexture(Screen.width*2,Screen.height*2,24);var had=view.clearFlags;view.targetTexture=target;view.Render();view.targetTexture=null;
        var buffer=new CommandBuffer();buffer.Blit(target,BuiltinRenderTextureType.CameraTarget);view.AddCommandBuffer(CameraEvent.BeforeForwardOpaque,buffer);
        foreach(var o in furniture){var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=Covers.Nothing;r.shadowCastingMode=ShadowCastingMode.Off;}
        page=Page.Game;feed.Relief=true;mission.Refit(planes);
        // A fly every hand's breadth behind the edge of the table, of the cupboard and of the lamp; the last ones stand free.
        for(int way=0;way<3;way++){
            ClearUnits();solo.units.Clear();
            for(int k=0;k<5;k++)Hang(k%4,.72f+k*.13f,.05f+.12f*(k%2),2.3f,.4f,0,-.3f);
            for(int k=0;k<4;k++)Hang(k,-.72f+k*.26f,-.56f-.09f*k,1.75f,.4f,0,-.3f);
            Hang(0,-1.28f,.12f,1.85f,.4f,0,-.3f);Hang(3,-1.02f,.16f,1.85f,.4f,0,-.3f);Hang(1,-.6f,.25f,1.2f,.4f,0,-.3f);
            if(way==1)foreach(var o in furniture)o.GetComponent<MeshRenderer>().enabled=false;      // without anything: what build 15 shows
            if(way==2)DepthOfFurniture();
            yield return Hold(.8f);yield return Picture(new[]{"room-relief","room-nothing","room-depth"}[way]);
        }
        Shader.SetGlobalFloat("_RoomDepthOn",0);foreach(var o in furniture)o.GetComponent<MeshRenderer>().enabled=true;
        // On the lamp, the wall, the cupboard, the sofa and under the ceiling: on their feet and walking.
        ClearUnits();solo.units.Clear();
        void Sit(int kind,Vector3 from,Vector3 way,float creep){
            if(!Physics.Raycast(from,way.normalized,out var h,6,1<<29))return;
            var u=new Unit(kind,solo.rules){x=h.point.x,y=h.point.y,z=h.point.z,gx=h.point.x,gy=h.point.y,gz=h.point.z,age=300,since=100,until=99999,stage=Stage.Rest,creep=creep,stepAt=99999,offset=kind};
            var n=h.normal;var a=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right).normalized*.09f;var b=Vector3.Cross(n,a);
            u.on=new Surface(Place.Wall,new double[]{h.point.x,h.point.y,h.point.z},new double[]{a.x,a.y,a.z},new double[]{b.x,b.y,b.z}){patch=true};var go=(a*.6f+b).normalized;u.hx=go.x;u.hy=go.y;u.hz=go.z;solo.units.Add(u);
        }
        Sit(0,Vector3.zero,new Vector3(-1.2f,.1f,1.35f),.07f);Sit(1,Vector3.zero,new Vector3(1.3f,.1f,1.5f),.07f);Sit(3,Vector3.zero,new Vector3(-.2f,-.57f,1.2f),0);Sit(2,Vector3.zero,new Vector3(.5f,.25f,2.7f),.06f);Sit(1,Vector3.zero,new Vector3(-.3f,1.15f,1.9f),.05f);Sit(0,Vector3.zero,new Vector3(-.9f,-.7f,2.45f),0);
        for(int i=0;i<4;i++){yield return Hold(i==0?1.2f:.13f);yield return Picture("sit-"+i);}
        // Up close, one after another.
        var keep=view.fieldOfView;var units=solo.units.ToArray();view.fieldOfView=9;
        for(int i=0;i<units.Length;i++){transform.rotation=Quaternion.LookRotation(new Vector3((float)units[i].x,(float)units[i].y,(float)units[i].z));yield return Hold(.15f);yield return Picture("near-"+i);}
        view.fieldOfView=keep;
        // The game itself for half a minute: how often flies are inside something, what they do, what it costs.
        ClearUnits();solo.units.Clear();bare=false;buffer.Clear();QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;int inside=0,all=0,first=feed.touches,frames=0;var perch=new int[5];var kinds=new HashSet<string>();var where=new HashSet<string>();float began=Time.time,spent=0,worst=0;
        while(Time.time-began<30){
            solo.hp=100;page=Page.Game;if(solo.units.Count<14&&frames%30==0)for(int k=solo.units.Count;k<14;k++){var f=Hang(k%4,Mathf.Sin(k*1.7f)*.9f,.1f,Mathf.Cos(k*1.7f)*.9f);f.aimAt=0;f.turn=k*9;f.offset=k*.4-3;}
            var watch=System.Diagnostics.Stopwatch.StartNew();solo.Update(0.0001);watch.Stop();
            foreach(var u in solo.units){if(u.kind>3||u.age<240)continue;all++;perch[(int)u.Perch]++;if(u.stage==Stage.Rest&&u.on.patch)kinds.Add(Mathf.Abs((float)u.on.ny)<.5f?"side":u.on.ny>0?"top":"under");
                var p=new Vector3((float)u.x,(float)u.y,(float)u.z);foreach(var o in furniture){var q=o.transform.InverseTransformPoint(p);var s=o.transform.localScale;if(Mathf.Min(Mathf.Min((.5f-Mathf.Abs(q.x))*s.x,(.5f-Mathf.Abs(q.y))*s.y),(.5f-Mathf.Abs(q.z))*s.z)>.03f){inside++;if(where.Count<12)where.Add($"{u.kind} {u.stage} {u.Perch} {u.age} at {u.x:F2} {u.y:F2} {u.z:F2} in {o.transform.position}");break;}}}
            frames++;spent+=Time.unscaledDeltaTime*1000;if(frames>20)worst=Mathf.Max(worst,Time.unscaledDeltaTime*1000);      // not the saving of the last picture
            yield return null;
        }
        File.WriteAllText(Path.Combine(folder,"room.txt"),$"14 flies, 30 s in Unity on a computer: inside things {100f*inside/Mathf.Max(1,all):F2}% of the time; flying {perch[0]}, approaching {perch[1]}, landing {perch[2]}, resting {perch[3]}, taking off {perch[4]}; on the relief: {string.Join("/",kinds)}; {(feed.touches-first)/(float)frames:F1} questions a frame, {spent/frames:F2} ms a frame, worst {worst:F1}\n{string.Join("\n",where)}\n");
        feed.Relief=false;foreach(var o in furniture)Destroy(o);furniture.Clear();view.RemoveAllCommandBuffers();Photo=false;ExitGame();
    }
    // The same furniture as a picture of distances, as large as the one of a phone.
    void DepthOfFurniture(){
        const int w=256,h=192;var t=new Texture2D(w,h,TextureFormat.RFloat,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){var ray=view.ViewportPointToRay(new Vector3((x+.5f)/w,(y+.5f)/h));t.SetPixel(x,y,new Color(Physics.Raycast(ray,out var hit,9,1<<29)?view.transform.InverseTransformPoint(hit.point).z:9,0,0));}
        t.Apply();Shader.SetGlobalTexture("_RoomDepth",t);Shader.SetGlobalMatrix("_RoomView",Matrix4x4.identity);Shader.SetGlobalFloat("_RoomDepthOn",1);
    }
}
#endif
