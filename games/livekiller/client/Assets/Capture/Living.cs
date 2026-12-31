#if LK_CAPTURE
// Shots.exe -shots FOLDER -lang ru -living [-play SECONDS] [-film]: four rooms on a computer with furniture that has a space under it. Only the capture build has them.
// The furniture is drawn and is a collider of the relief, as a phone with lidar would give it. It is a test scene of Unity and no picture of a real phone.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Rift;
public partial class Arena {
    readonly Dictionary<string,Material> stuffs=new Dictionary<string,Material>();
    static Mesh soft;
    // A box with round edges, one metre large: a superellipsoid, so cushions and panels do not look like bricks.
    static Mesh Soft(){
        if(soft)return soft;const int n=28;var v=new List<Vector3>();var t=new List<int>();var uv=new List<Vector2>();
        float P(float a,float e)=>Mathf.Sign(a)*Mathf.Pow(Mathf.Abs(a),e);
        for(int i=0;i<=n;i++)for(int j=0;j<=n*2;j++){float a=(i/(float)n-.5f)*Mathf.PI,b=j/(float)n*Mathf.PI,ca=P(Mathf.Cos(a),.22f);v.Add(new Vector3(ca*P(Mathf.Cos(b),.22f),P(Mathf.Sin(a),.22f),ca*P(Mathf.Sin(b),.22f))*.5f);uv.Add(new Vector2(j/(float)n*2,i/(float)n*2));}
        for(int i=0;i<n;i++)for(int j=0;j<n*2;j++){int a=i*(n*2+1)+j,b=a+n*2+1;t.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
        soft=new Mesh();soft.SetVertices(v);soft.SetUVs(0,uv);soft.SetTriangles(t,0);soft.RecalculateNormals();soft.RecalculateBounds();return soft;
    }
    Material Stuff(string name,Color c,float gloss,Func<float,float,float> grain,float tile=1){
        if(stuffs.TryGetValue(name,out var m)&&m)return m;
        var t=new Texture2D(512,512,TextureFormat.RGB24,true){wrapMode=TextureWrapMode.Repeat,anisoLevel=8};var p=new Color[512*512];
        for(int y=0;y<512;y++)for(int x=0;x<512;x++)p[y*512+x]=c*Mathf.Clamp(grain(x/512f,y/512f),.3f,1.3f);
        t.SetPixels(p);t.Apply();var o=GameObject.CreatePrimitive(PrimitiveType.Cube);m=o.GetComponent<MeshRenderer>().material;Destroy(o);
        m.mainTexture=t;m.mainTextureScale=Vector2.one*tile;m.color=Color.white;m.SetFloat("_Glossiness",gloss);stuffs[name]=m;return m;
    }
    static float Noise(float x,float y,float f)=>Mathf.PerlinNoise(x*f+7,y*f+3);
    Material Oak=>Stuff("oak",new Color(.60f,.43f,.28f),.28f,(x,y)=>.80f+.18f*Noise(x,y*14,6)+.12f*Mathf.Sin(40*(y+.12f*Noise(x,y,3))));
    Material Dark=>Stuff("dark",new Color(.30f,.20f,.14f),.32f,(x,y)=>.82f+.20f*Noise(x,y*16,5));
    Material Cloth=>Stuff("cloth",new Color(.40f,.47f,.50f),.04f,(x,y)=>.86f+.10f*Mathf.Sin(x*800)*Mathf.Sin(y*800)+.14f*Noise(x,y,18));
    Material Pillow=>Stuff("pillow",new Color(.72f,.52f,.30f),.04f,(x,y)=>.86f+.10f*Mathf.Sin(x*700+y*700)+.12f*Noise(x,y,14));
    Material Paint=>Stuff("paint",new Color(.80f,.78f,.73f),.05f,(x,y)=>.97f+.05f*Noise(x,y,40));
    Material Boards=>Stuff("boards",new Color(.56f,.42f,.30f),.35f,(x,y)=>{float k=Mathf.Floor(x*4);return (x*4%1<.02f||(y+k*.37f)%1<.006f?.5f:.86f+.10f*Noise(k*3+x,y*1.2f,9)+.10f*Noise(x*9,y+k,5));});
    Material Rug=>Stuff("rug",new Color(.55f,.52f,.46f),.02f,(x,y)=>.75f+.25f*Noise(x,y,90)-(Mathf.Abs(Mathf.Sin(x*18))>.97f||Mathf.Abs(Mathf.Sin(y*12))>.97f?.22f:0));
    Material Ink=>Stuff("ink",new Color(.06f,.06f,.07f),.80f,(x,y)=>1);
    Material Leaf=>Stuff("leaf",new Color(.20f,.38f,.16f),.30f,(x,y)=>.75f+.35f*Noise(x,y,8));
    Material Clayey=>Stuff("clay",new Color(.70f,.44f,.32f),.10f,(x,y)=>.9f+.12f*Noise(x,y,20));
    Material Glass=>Stuff("sky",new Color(.80f,.88f,.95f),.6f,(x,y)=>1.1f+.1f*y);
    GameObject Piece(Material m,float x0,float y0,float z0,float x1,float y1,float z1,bool round=false,PrimitiveType form=PrimitiveType.Cube,bool solid=true,float turn=0){
        var o=GameObject.CreatePrimitive(form);o.layer=solid?29:0;o.transform.position=new Vector3(x0+x1,y0+y1,z0+z1)*.5f;
        o.transform.localScale=new Vector3(x1-x0,form==PrimitiveType.Cylinder?(y1-y0)*.5f:y1-y0,z1-z0);if(turn!=0)o.transform.rotation=Quaternion.Euler(0,turn,0);
        if(round)o.GetComponent<MeshFilter>().sharedMesh=Soft();if(!solid)Destroy(o.GetComponent<Collider>());
        var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.On;furniture.Add(o);return o;
    }
    void Legs(Material m,float x0,float z0,float x1,float z1,float low,float high,float thick=.045f){foreach(float x in new[]{x0,x1-thick})foreach(float z in new[]{z0,z1-thick})Piece(m,x,low,z,x+thick,high,z+thick);}
    void Chair(float x,float z,bool back){
        const float f=Lowest;Legs(Dark,x-.21f,z-.21f,x+.21f,z+.21f,f,f+.44f,.04f);Piece(Cloth,x-.22f,f+.43f,z-.22f,x+.22f,f+.49f,z+.22f,true);float b=back?z+.18f:z-.22f;
        Piece(Dark,x-.21f,f+.49f,b,x-.17f,f+.92f,b+.04f);Piece(Dark,x+.17f,f+.49f,b,x+.21f,f+.92f,b+.04f);Piece(Oak,x-.21f,f+.70f,b,x+.21f,f+.90f,b+.035f,true);
    }
    const float Lowest=-1.6f,Highest=1.2f;
    static Surface Side(Place p,float x,float y,float z,float ax,float ay,float az,float bx,float by,float bz)=>new Surface(p,new double[]{x,y,z},new double[]{ax,ay,az},new double[]{bx,by,bz});
    // The walls of a room and what the phone knows of them.
    List<Surface> Shell(float x0,float z0,float x1,float z1,bool door=false){
        const float f=Lowest,c=Highest;float mx=(x0+x1)/2,mz=(z0+z1)/2,hx=(x1-x0)/2,hz=(z1-z0)/2,my=(f+c)/2,hy=(c-f)/2;
        Piece(Boards,x0-.1f,f-.1f,z0-.1f,x1+.1f,f,z1+(door?3:.1f)).GetComponent<MeshRenderer>().material.mainTextureScale=new Vector2(2,2);Piece(Paint,x0-.1f,c,z0-.1f,x1+.1f,c+.1f,z1+(door?3:.1f)).GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
        Piece(Paint,x0-.1f,f,z0-.1f,x0,c,z1);Piece(Paint,x1,f,z0-.1f,x1+.1f,c,z1);Piece(Paint,x0-.1f,f,z0-.1f,x1+.1f,c,z0);
        var list=new List<Surface>{Side(Place.Floor,mx,f,mz,hx,0,0,0,0,hz),Side(Place.Ceiling,mx,c,mz,hx,0,0,0,0,hz),Side(Place.Wall,x0,my,mz,0,0,hz,0,hy,0),Side(Place.Wall,x1,my,mz,0,0,hz,0,hy,0),Side(Place.Wall,mx,my,z0,hx,0,0,0,hy,0)};
        if(!door){Piece(Paint,x0-.1f,f,z1,x1+.1f,c,z1+.1f);list.Add(Side(Place.Wall,mx,my,z1,hx,0,0,0,hy,0));}
        else{
            Piece(Paint,x0-.1f,f,z1,-.45f,c,z1+.1f);Piece(Paint,.45f,f,z1,x1+.1f,c,z1+.1f);Piece(Paint,-.45f,f+2.05f,z1,.45f,c,z1+.1f);Piece(Paint,x0-.1f,f,z1+2.9f,x1+.1f,c,z1+3);Piece(Paint,x0-.1f,f,z1,x0,c,z1+3);Piece(Paint,x1,f,z1,x1+.1f,c,z1+3);
            list.Add(Side(Place.Wall,(x0-.45f)/2,my,z1,(-.45f-x0)/2,0,0,0,hy,0));list.Add(Side(Place.Wall,(x1+.45f)/2,my,z1,(x1-.45f)/2,0,0,0,hy,0));list.Add(Side(Place.Wall,0,(f+2.05f+c)/2,z1,.45f,0,0,0,(c-f-2.05f)/2,0));
            Piece(Oak,.45f,f,z1+.1f,.49f,f+2.02f,z1+.95f);      // the open door
        }
        // The skirting is only drawn.
        if(!door)Piece(Oak,x0,f,z1-.015f,x1,f+.08f,z1,false,PrimitiveType.Cube,false);Piece(Oak,x0,f,z0,x0+.015f,f+.08f,z1,false,PrimitiveType.Cube,false);Piece(Oak,x1-.015f,f,z0,x1,f+.08f,z1,false,PrimitiveType.Cube,false);
        return list;
    }
    List<Surface> Room4(string name){
        const float f=Lowest;
        if(name=="empty")return Shell(-2.5f,-2,2.5f,3);
        if(name=="two"){var d=Shell(-2,-1.8f,2,1.9f,true);Piece(Dark,-1.95f,f,.6f,-1.5f,f+.85f,1.6f,true);Piece(Cloth,-.9f,f+.08f,3.9f,.9f,f+.42f,4.6f,true);d.Add(Side(Place.Table,-1.72f,f+.85f,1.1f,.2f,0,0,0,0,.45f));return d;}
        if(name=="small"){
            var r=Shell(-1.5f,-1.3f,1.5f,1.7f);
            Legs(Dark,-1.45f,.1f,-.45f,1.65f,f,f+.25f,.06f);Piece(Oak,-1.46f,f+.22f,.08f,-.44f,f+.32f,1.68f);Piece(Cloth,-1.44f,f+.32f,.10f,-.46f,f+.52f,1.62f,true);Piece(Pillow,-1.3f,f+.5f,1.2f,-.6f,f+.64f,1.6f,true);
            Legs(Dark,.55f,1.1f,1.45f,1.65f,f,f+.72f);Piece(Oak,.52f,f+.72f,1.05f,1.48f,f+.76f,1.68f);Chair(1.0f,.85f,false);Piece(Dark,1.0f,f,-1.25f,1.48f,f+2.1f,-.3f,true);Piece(Oak,-.40f,f,1.35f,-.05f,f+.45f,1.68f,true);
            r.Add(Side(Place.Table,1.0f,f+.76f,1.36f,.46f,0,0,0,0,.30f));return r;
        }
        var l=Shell(-3,-2,3,3);
        Piece(Rug,-2.0f,f,1.0f,.4f,f+.012f,2.5f,false,PrimitiveType.Cube,false);
        // The sofa on legs: there is a dark space under it.
        Legs(Dark,-2.25f,2.12f,-.15f,2.9f,f,f+.14f,.06f);Piece(Cloth,-2.3f,f+.13f,2.08f,-.1f,f+.34f,2.95f,true);Piece(Cloth,-2.06f,f+.32f,2.06f,-1.21f,f+.48f,2.72f,true);Piece(Cloth,-1.19f,f+.32f,2.06f,-.34f,f+.48f,2.72f,true);
        Piece(Cloth,-2.28f,f+.34f,2.68f,-.12f,f+.86f,2.96f,true);Piece(Cloth,-2.32f,f+.2f,2.08f,-2.06f,f+.62f,2.95f,true);Piece(Cloth,-.34f,f+.2f,2.08f,-.08f,f+.62f,2.95f,true);Piece(Pillow,-2.0f,f+.47f,2.5f,-1.6f,f+.82f,2.68f,true);
        // The low table in front of it.
        Legs(Dark,-1.68f,1.22f,-.62f,1.72f,f,f+.38f);Piece(Oak,-1.72f,f+.38f,1.18f,-.58f,f+.42f,1.76f,true);Piece(Clayey,-1.0f,f+.42f,1.38f,-.90f,f+.51f,1.48f,false,PrimitiveType.Cylinder);
        // The dining table with four chairs.
        Legs(Dark,.85f,1.0f,2.15f,1.75f,f,f+.72f,.06f);Piece(Oak,.80f,f+.72f,.95f,2.20f,f+.76f,1.80f,true);Chair(1.2f,.70f,false);Chair(1.82f,.72f,false);Chair(1.2f,2.02f,true);Chair(1.82f,2.0f,true);Piece(Clayey,1.40f,f+.76f,1.28f,1.62f,f+.86f,1.50f,false,PrimitiveType.Sphere);
        // A tall cupboard, open shelves with books, the television on its chest.
        Piece(Dark,2.42f,f,.45f,2.98f,f+2.1f,1.35f);Piece(Oak,2.40f,f+.08f,.49f,2.42f,f+2.04f,.89f);Piece(Oak,2.40f,f+.08f,.91f,2.42f,f+2.04f,1.31f);
        for(int i=0;i<5;i++)Piece(Oak,.30f,f+.10f+i*.42f,2.70f,1.0f,f+.13f+i*.42f,2.98f);Piece(Oak,.28f,f,2.70f,.31f,f+1.82f,2.98f);Piece(Oak,.99f,f,2.70f,1.02f,f+1.82f,2.98f);
        for(int i=0;i<4;i++)for(int k=0;k<5+i%2;k++){float x=.36f+k*.055f+(i%2)*.2f;var b=Piece(k%3==0?Pillow:k%3==1?Cloth:Dark,x,f+.13f+i*.42f,2.76f,x+.045f,f+.36f+i*.42f+k%3*.03f,2.95f);b.layer=29;}
        Piece(Oak,-2.98f,f+.12f,-.4f,-2.55f,f+.52f,1.2f);Legs(Dark,-2.95f,-.38f,-2.6f,1.18f,f,f+.12f);Piece(Ink,-2.90f,f+.62f,-.18f,-2.85f,f+1.22f,.98f,true);Piece(Ink,-2.92f,f+.52f,.25f,-2.75f,f+.62f,.55f);
        // An armchair and a plant.
        Piece(Pillow,-2.5f,f+.12f,-1.75f,-1.65f,f+.42f,-.95f,true);Piece(Pillow,-2.55f,f+.2f,-1.8f,-2.3f,f+.9f,-.95f,true);
        Piece(Clayey,-2.86f,f,2.42f,-2.52f,f+.32f,2.76f,false,PrimitiveType.Cylinder);for(int i=0;i<16;i++){float a=i*2.4f,h=.35f+i*.045f;var g=Piece(Leaf,0,0,0,.09f,.42f,.02f,true,PrimitiveType.Cube,false);g.transform.position=new Vector3(-2.69f+Mathf.Sin(a)*.13f,f+h+.12f,2.59f+Mathf.Cos(a)*.13f);g.transform.rotation=Quaternion.Euler(Mathf.Cos(a)*38,0,-Mathf.Sin(a)*38);}
        // The window: light and a frame, only drawn; a picture.
        Piece(Glass,-1.6f,f+.95f,2.985f,-.6f,f+2.2f,2.995f);foreach(float x in new[]{-1.64f,-1.12f,-.60f})Piece(Paint,x,f+.9f,2.96f,x+.05f,f+2.25f,2.99f,false,PrimitiveType.Cube,false);foreach(float y in new[]{.9f,2.2f})Piece(Paint,-1.64f,f+y,2.95f,-.55f,f+y+.05f,2.99f,false,PrimitiveType.Cube,false);
        l.Add(Side(Place.Table,-1.15f,f+.42f,1.47f,.55f,0,0,0,0,.28f));l.Add(Side(Place.Table,1.5f,f+.76f,1.375f,.68f,0,0,0,0,.41f));return l;
    }
    readonly List<GameObject> lamps=new List<GameObject>();
    void Lamps(){
        var sun=new GameObject("window").AddComponent<Light>();sun.type=LightType.Point;sun.transform.position=new Vector3(-1.0f,.35f,1.9f);sun.range=8;sun.intensity=.42f;sun.color=new Color(1,.96f,.90f);sun.shadows=LightShadows.Soft;sun.shadowStrength=.6f;
        var top=new GameObject("lamp").AddComponent<Light>();top.type=LightType.Point;top.transform.position=new Vector3(.6f,1.0f,.4f);top.range=7;top.intensity=.30f;top.color=new Color(1,.90f,.76f);lamps.Add(sun.gameObject);lamps.Add(top.gameObject);
    }
    void Unbuild(){foreach(var o in furniture)Destroy(o);furniture.Clear();foreach(var o in lamps)Destroy(o);lamps.Clear();feed.Relief=false;feed.stand=null;}
    void Turn(float y,float x){yaw=y;tilt=x;transform.rotation=Quaternion.Euler(x,y,0);}
    // The real game in a room. The furniture is a relief and its large faces are planes.
    IEnumerator Open(string room,string mission0,int gun,bool whole=false){
        quest=story.quests.Concat(modes.quests).First(q=>q.id==mission0);weapon=gun;StartSolo(true);while(!rig.Shows(gun))yield return null;levelAt=-99;
        var planes=Room4(room);Lamps();Physics.SyncTransforms();levelAt=-99;feed.stand=planes;feed.Relief=true;mission.Refit(planes);if(whole){page=Page.Game;yield return null;yield break;}      // the mission just as it is
        foreach(var u in solo.units.ToArray())if(u.kind==Mission.Queen)u.next=int.MaxValue;
        ClearUnits();solo.units.Clear();page=Page.Game;yield return Hold(2.4f);ClearUnits();solo.units.Clear();levelAt=-99;
    }
    // Between a point and the eye: asked from the real colliders, not from the rules.
    bool Plain(Vector3 at,float less)=>!Physics.Linecast(view.transform.position,Vector3.MoveTowards(at,view.transform.position,less),1<<29);
    IEnumerator Living(){
        OwnAll();var args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-play");float seconds=at<0?0:float.Parse(args[at+1]);bool film=Array.IndexOf(args,"-film")>=0;
        if(Array.IndexOf(args,"-sick")>=0){yield return Sick();yield break;}
        if(!film&&seconds<=0)yield return Stills();
        if(film)yield return Film();
        if(seconds>0)yield return Played(seconds);
    }
    // The camera man holds the flies where he has put them: the rules go on meanwhile.
    IEnumerator Keep(float seconds){
        var at=solo.units.Select(u=>new{u,u.x,u.y,u.z,u.vx,u.vy,u.vz}).ToArray();
        for(float t=0;t<seconds;t+=Mathf.Min(.05f,Time.deltaTime)){solo.hp=Math.Max(solo.hp,30);foreach(var o in at){o.u.x=o.x;o.u.y=o.y;o.u.z=o.z;o.u.vx=o.vx;o.u.vy=o.vy;o.u.vz=o.vz;if(!o.u.Crawls){o.u.stage=Stage.Patrol;o.u.age=200;}}DrawUnits();yield return null;}
        Time.timeScale=0;
    }
    IEnumerator Shown(string name){yield return Picture(name);Time.timeScale=1;}
    IEnumerator Stills(){
        void Empty(){ClearUnits();solo.units.Clear();solo.hp=100;hitAt=-9;}
        // An empty room, and the screen with all its buttons.
        yield return Open("empty","1-4",0);Turn(0,4);Hang(0,-.30f,.10f,1.5f,.4f,0,-.3f);Hang(2,.42f,.25f,1.9f,-.4f,0,-.3f);solo.hp=62;previousHp=hp=62;solo.rounds[0]=11;yield return Keep(1.2f);yield return Shown("01-buttons");
        solo.rounds[0]=2;Recharge();for(float t=0;t<.75f;t+=Time.deltaTime){solo.Update(Time.deltaTime);foreach(var u in solo.units)u.age=200;DrawUnits();yield return null;}yield return Picture("01-reload");
        Empty();Hang(1,.25f,.15f,1.4f,.4f,0,-.3f);Hang(3,-.5f,-.1f,2.2f,.4f,0,-.3f);yield return Keep(.6f);yield return Shown("02-empty");Unbuild();ExitGame();yield return null;
        // The living room.
        yield return Open("living","3-2",0);Turn(-10,14);Hang(0,-.35f,.05f,1.3f,.4f,0,-.3f);Hang(1,.35f,-.10f,2.1f,-.4f,0,-.3f);Hang(3,-.9f,.15f,2.3f,.4f,.1f,-.3f);yield return Keep(1);yield return Shown("03-living");
        Empty();Turn(-24,16);Hang(0,-.72f,-.42f,1.30f,.5f,.05f,-.2f);Hang(2,-1.0f,-.36f,1.75f,-.3f,.05f,-.2f);yield return Keep(1);yield return Shown("04-sofa");
        Empty();Turn(52,36);var floor=mission.room[0];var u5=Stand(Match.Scorpion,new Vector3(1.40f,Lowest,1.42f),235,floor);yield return Act(u5,.9f,true);yield return Picture("05-table");
        Empty();Turn(52,30);Hang(2,1.02f,-1.02f,1.62f,.3f,0,-.2f);Hang(0,1.72f,-.98f,2.06f,-.3f,0,-.2f);yield return Keep(.8f);yield return Shown("06-partly");
        // Out from behind the cupboard at the right wall: hidden, half of it, free.
        Empty();Turn(48,8);for(int i=0;i<3;i++){Empty();var p=new[]{new Vector3(2.88f,-.2f,1.50f),new Vector3(2.56f,-.18f,1.53f),new Vector3(1.75f,-.12f,1.62f)}[i];Hang(1,p.x,p.y,p.z,-.9f,0,.05f);yield return Keep(.3f);yield return Shown("07-cupboard-"+i);}
        // The whole attack by the rules: it warns, comes, and the shots answer.
        Empty();Turn(0,6);solo.units.Clear();var a=Hang(1,.15f,-.05f,1.3f);a.age=300;a.stage=Stage.Warn;a.since=300;a.calledAt=300;a.mood=Unit.Angry;
        float began=Time.time;bool shot=false;while(Time.time-began<4&&solo.units.Contains(a)){page=Page.Game;var way=new Vector3((float)a.x,(float)a.y,(float)a.z)-transform.position;if(way.magnitude>.3f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(way),.2f);yaw=transform.eulerAngles.y;tilt=Mathf.DeltaAngle(0,transform.eulerAngles.x);if(a.stage==Stage.Attack&&way.magnitude<.72f){Time.timeScale=0;yield return Picture("08-attack");Time.timeScale=1;shot=true;break;}yield return null;}
        if(!shot)yield return Picture("08-attack");
        // Through the sights, then the shot and what it leaves.
        Empty();Turn(-6,8);weapon=4;solo.Choose(4);while(!rig.Shows(4))yield return null;yield return Hold(.8f);var t0=Hang(2,-.16f,-.21f,1.25f,.1f,0,-.1f);t0.hp=t0.full=200;aim=true;Aimed(t0);yield return Keep(1);yield return Shown("09-aim");
        Aimed(t0);yield return Keep(.4f);Time.timeScale=1;readyAt=0;Trigger();Time.timeScale=0;yield return Shown("10-hit");
        aim=false;t0.hp=1;Aimed(t0);yield return Keep(.6f);Time.timeScale=1;readyAt=0;Trigger();yield return null;yield return null;Time.timeScale=0;yield return Shown("10-kill");Unbuild();ExitGame();yield return null;
        foreach(string r in new[]{"small","two"}){yield return Open(r,"2-2",2);Turn(r=="two"?0:-8,18);levelAt=-99;Hang(0,-.2f,-.1f,1.1f,.4f,0,-.3f);if(r=="two")Hang(2,.12f,-.25f,3.0f,.3f,0,-.3f);yield return Keep(.8f);yield return Shown("11-"+r);Unbuild();ExitGame();yield return null;}
    }
    void Aimed(Unit u){var way=new Vector3((float)u.x,(float)u.y,(float)u.z)-transform.position;transform.rotation=Quaternion.LookRotation(way);yaw=transform.eulerAngles.y;tilt=Mathf.DeltaAngle(0,transform.eulerAngles.x);}
    // One step of a player who only knows what is in the picture and what the arrows show.
    float botShot;Unit botAt;bool meek;      // meek: it turns and looks, but does not shoot, so many attacks reach it
    void Bot(float dt,float skill){
        solo.hp=Math.Max(solo.hp,45);if(page==Page.Zone)Stay(mission);if(page==Page.Pause)page=Page.Game;
        Unit best=null;double worth=-1;foreach(var u in solo.units){if(u.stage==Stage.Spawn||u.stage==Stage.Down||u.kind==Mission.Nest&&solo.units.Any(o=>o.kind<Mission.Nest&&o.shown))continue;bool danger=u.stage==Stage.Warn||u.stage==Stage.Attack;if(!u.shown&&!danger&&solo.units.Any(o=>o.shown&&o.kind<Mission.Nest))continue;double w=(danger?5:u.shown?2:.5)+1/(1+Math.Sqrt(u.x*u.x+u.y*u.y+u.z*u.z))+(u==botAt?.4:0);if(w>worth){worth=w;best=u;}}
        botAt=best;if(best==null){yaw+=40*dt;return;}
        var p=new Vector3((float)best.x,(float)best.y,(float)best.z)-transform.position;float f=1-Mathf.Exp(-skill*dt);yaw=Mathf.LerpAngle(yaw,Mathf.Atan2(p.x,p.z)*Mathf.Rad2Deg,f);tilt=Mathf.Lerp(tilt,-Mathf.Atan2(p.y,new Vector2(p.x,p.z).magnitude)*Mathf.Rad2Deg,f);
        aim=p.magnitude>1.3f&&!Melee;if(solo.Low&&solo.CanHeal)UseKit();
        if(ammo==0&&!Reloading&&!Melee)Recharge();else if(!meek&&Time.time>botShot&&Sight()!=null&&best.age>200){Trigger();botShot=Time.time+.32f;}
    }
    IEnumerator Film(){
        Directory.CreateDirectory(Path.Combine(folder,"film"));yield return Open("living","3-2",4,true);Turn(-8,10);Time.captureFramerate=30;
        for(int i=0;i<30*24;i++){Bot(1/30f,5);yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(folder,"film",i.ToString("0000")+".jpg"),image.EncodeToJPG(88));Destroy(image);yield return null;}
        Time.captureFramerate=0;Unbuild();ExitGame();
    }
    // The player itself, not the rules: every bite is checked against the picture and the colliders.
    IEnumerator Played(float seconds){
        var text=new System.Text.StringBuilder();meek=Array.IndexOf(Environment.GetCommandLineArgs(),"-meek")>=0;
        var a=Environment.GetCommandLineArgs();int only=Array.IndexOf(a,"-in");foreach(string room in only<0?new[]{"empty","living","small","two"}:a[only+1].Split(','))foreach(string id in (Array.IndexOf(a,"-id")<0?"1-4,3-2":a[Array.IndexOf(a,"-id")+1]).Split(',')){
            yield return Open(room,id,2,true);Turn(0,8);var where=new List<string>();int bites=0,unseen=0,through=0,frames=0,inside=0,all=0;float began=Time.time,spent=0,worst=0;int had=solo.bites;string first="";var seen=new Dictionary<Unit,float>();
            while(Time.time-began<seconds&&page!=Page.Result){
                Bot(Time.deltaTime,3.2f);
                foreach(var u in solo.units){
                    if(u.stage==Stage.Spawn)continue;var p=new Vector3((float)u.x,(float)u.y,(float)u.z);var s=view.WorldToViewportPoint(p);if(s.z>0&&s.x>0&&s.x<1&&s.y>0&&s.y<1&&Plain(p,(float)u.size*.5f+.05f))seen[u]=Time.time;
                    if(u.kind<4&&!u.Crawls&&u.age>300){all++;foreach(var o in furniture){if(o.layer!=29)continue;var q=o.transform.InverseTransformPoint(p);var z=o.transform.localScale;if(Mathf.Min(Mathf.Min((.5f-Mathf.Abs(q.x))*z.x,(.5f-Mathf.Abs(q.y))*z.y),(.5f-Mathf.Abs(q.z))*z.z)>.03f){inside++;string w=$"{u.kind}/{u.breed} {u.stage} in {o.GetComponent<MeshRenderer>().sharedMaterial.name}{o.transform.position}{z} at {p:F2} size {u.size:F2} known {(solo.probe==null?-1:0)}";if(!where.Contains(w)&&where.Count<12)where.Add(w);break;}}}
                }
                yield return null;
                if(solo==null)break;
                if(solo.bites>had){had=solo.bites;bites++;var u=solo.biter;if(u!=null){float ago=seen.TryGetValue(u,out var w)?Time.time-w:99;if(ago>.6f){unseen++;first+=$" [{u.kind}/{u.breed} not seen for {ago:F1} s]";}var p=new Vector3((float)u.x,(float)u.y,(float)u.z);if(!Plain(p,(float)u.size*.5f+.12f)&&ago>.3f){through++;first+=$" [{u.kind}/{u.breed} through a thing at {p}]";}}}
                frames++;spent+=Time.unscaledDeltaTime*1000;if(frames>30)worst=Mathf.Max(worst,Time.unscaledDeltaTime*1000);
            }
            string left=solo==null?"none":string.Join(" ",solo.units.Take(6).Select(u=>$"{u.kind}/{u.breed}:{u.stage}:{(u.shown?1:0)}").ToArray());text.AppendLine($"{room} {id} page {page} units [{left}]: {Time.time-began:F0} s, bites {bites}, unseen {unseen}, through things {through}, inside things {100f*inside/Mathf.Max(1,all):F2}%, shots {shots}, hits {hits}, kills {(solo==null?0:solo.kills)}, {spent/Mathf.Max(1,frames):F1} ms a frame, worst {worst:F0}{first}");foreach(var w in where)text.AppendLine("    "+w);
            File.WriteAllText(Path.Combine(folder,"played.txt"),text.ToString());if(page==Page.Result)page=Page.Game;Unbuild();if(solo!=null)ExitGame();yield return null;
        }
        text.AppendLine("done");File.WriteAllText(Path.Combine(folder,"played.txt"),text.ToString());
    }
}
#endif
