using System;
using UnityEngine;
using Rift;

// The bestiary: a card for every species with its real model. Only the model that is looked at is in the memory.
public partial class Arena {
    Bestiary zoo;
    int card;                                 // the chosen one
    readonly Roll zooRoll=new Roll(),honourRoll=new Roll(),tellRoll=new Roll();
    Rect cageAt=new Rect(292,138,300,254);
    bool fights;                              // the attack is shown, otherwise the way it moves
    Vector2 zooTurn=new Vector2(150,14),zooSpin;
    float zooZoom=1,zooTouched=-9;
    Page zooBack=Page.Profile;
    void OpenZoo(Page back){
        Zoology();cageAt=new Rect(292,138,300,254);
        if(back!=Page.Zoo)zooBack=back;page=Page.Zoo;Choose(zoo.cards[card]);
    }
    void Choose(Card c){card=Array.IndexOf(zoo.cards,c);fights=false;zooTurn=new Vector2(150,14);zooSpin=Vector2.zero;zooZoom=1;tellRoll.at=tellRoll.speed=0;Encage();}
    string Named(Card c)=>progress.Studied(c)>0?T(c.en,c.ru):T("Unknown","Неизвестный вид");
    void ZooPage(){
        int met=0;foreach(var c in zoo.cards)if(progress.Opened(c.id))met++;
        Header(T("Bestiary   ","Бестиарий   ")+T("opened ","открыто ")+met+" / "+zoo.cards.Length);
        // The list.
        var r=new Rect(50,138,232,309);const float h=43,gap=5;int hit=-1;
        zooRoll.area=r;zooRoll.most=zoo.cards.Length*(h+gap)-gap-r.height;r=Even(r);GUI.BeginGroup(r);grouped=true;
        for(int i=0;i<zoo.cards.Length;i++){
            var p=new Rect(0,i*(h+gap)-zooRoll.at,r.width,h);if(p.y>r.height||p.y+h<0)continue;var c=zoo.cards[i];int s=progress.Studied(c);
            var q=Deep(p);Card(q,i==card);
            Label(new Rect(q.x+10,q.y,28,q.height),(i+1).ToString("00"),13,s>0?cyan:HudTheme.Second);
            Say(new Rect(q.x+38,q.y+2,q.width-48,24),Named(c),28,s>0?white:HudTheme.Second,false);
            if(s==0)Pic(new Rect(q.xMax-30,q.y+10,20,20),MenuArt.Sign("Locked"),HudTheme.Second);
            for(int k=0;k<3;k++)Box(new Rect(q.x+38+k*22,q.y+30,18,3),k<s?cyan:panel,k<s?1:.9f);
            if(Press(p))hit=i;
        }
        GUI.EndGroup();grouped=false;if(hit>=0&&hit!=card)Choose(zoo.cards[hit]);
        var now=zoo.cards[card];int known=progress.Studied(now);
        // The model.
        Nine(new Rect(cageAt.x-3,cageAt.y-3,cageAt.width+6,cageAt.height+6),plate,1);
#if UNITY_5_3_OR_NEWER
        if(cage&&beastShown)GUI.DrawTexture(cageAt,cage,ScaleMode.StretchToFill,false);
        else
#endif
            Label(cageAt,"…",30,HudTheme.Second,true);
        if(known==0)Shade(new Rect(cageAt.x,cageAt.yMax-34,cageAt.width,24),T("Closed species","Закрытый вид"),13,white);
        else{
            if(Btn(new Rect(292,400,146,47),T("Movement","Движение"),!fights))fights=false;
            if(Btn(new Rect(446,400,146,47),T("Attack","Атака"),fights)){fights=true;fightAt=0;}
        }
        // What is known.
        const float x=606,w=306;
        Say(new Rect(x,136,w,30),Named(now),44,white,false,true);
        Label(new Rect(x,166,92,18),T("Danger","Опасность"),13,HudTheme.Second);
        for(int i=0;i<5;i++)Box(new Rect(x+94+i*18,173,14,5),i<now.danger&&known>0?i>2?orange:cyan:panel,1);
        int kills=progress.Count("foe:"+now.id);
        Label(new Rect(x+190,166,w-190,18),T("Destroyed  ","Уничтожено  ")+kills,13,white);
        Label(new Rect(x,183,w,22),known==0?T("Not opened yet","Ещё не открыт"):known==1?T("Met. The attack opens after ","Встречен. Атака откроется после ")+now.learn[0]:known==2?T("Studied. The tactics open after ","Изучен. Тактика откроется после ")+now.learn[1]:T("Studied completely","Изучен полностью"),13,cyan);
        string tale="";void Add(string head,string t){tale+=(tale==""?"":"\n\n")+head+"  "+t;}
        if(known>0)Add(T("Behaviour.","Поведение."),T(now.wayEn,now.wayRu));
        if(known>1){Add(T("Attack.","Атака."),T(now.biteEn,now.biteRu));Add(T("Weak place.","Слабое место."),T(now.weakEn,now.weakRu));}
        if(known>2)Add(T("Tactics.","Тактика."),T(now.tipEn,now.tipRu));
        if(known>0&&now.kind==0){
            string seen="";var all=config.balance.plague.twists;foreach(var t in all){int n=progress.Count("mut:"+now.id+":"+t.id);if(n>0)seen+=(seen==""?"":", ")+T(t.en,t.ru)+" "+n;}
            Add(T("Mutations.","Мутации."),seen==""?T("None found yet","Пока не найдены"):seen);
        }
        if(known==0)Terms(now,x,w);
        var box=Even(new Rect(x,206,w,186));text.fontSize=13;text.alignment=TextAnchor.UpperLeft;float tall=tale==""?0:text.CalcHeight(new GUIContent(tale),w-4);
        tellRoll.area=box;tellRoll.most=tall-box.height;GUI.BeginGroup(box);text.normal.textColor=white;GUI.Label(new Rect(0,-tellRoll.at,w-4,tall+8),tale,text);GUI.EndGroup();
        if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД"))){Uncage();page=zooBack;}
    }
    // What opens a closed species, and how far the player is.
    void Terms(Card c,float x,float w){
        var q=progress.Debut(c.id);if(q==null)return;int done=progress.Toward(q,out int all),rank=0;foreach(var o in story.quests)if(o.chapter<=q.chapter)rank=Mathf.Max(rank,o.rank);
        Pic(new Rect(x,212,30,30),MenuArt.Sign("Locked"),cyan);Label(new Rect(x+40,206,w-40,44),T("Win the mission «","Пройди задание «")+Name(q)+"»",16,white);
        Label(new Rect(x,254,w,22),T("Chapter ","Глава ")+q.chapter+". "+ChapterName(q.chapter),14,HudTheme.Second);
        Label(new Rect(x,284,w,22),T("Missions won  ","Пройдено заданий  ")+done+" / "+all,14,white);Gauge(new Rect(x,308,w,5),(float)done/all,cyan);
        if(rank>0){Label(new Rect(x,322,w,22),T("Account level  ","Уровень аккаунта  ")+progress.Rank+" / "+rank,14,progress.Rank>=rank?cyan:orange);Gauge(new Rect(x,346,w,5),Mathf.Min(1,progress.Rank/(float)rank),progress.Rank>=rank?cyan:orange);}
    }
    // The finger turns the model; two fingers bring it nearer.
    void TurnZoo(float dt){
        Glide(zooRoll,true,dt);Glide(tellRoll,true,dt);
        if(grab&&cageAt.Contains(grabAt)){zooTouched=Time.unscaledTime;var by=new Vector2(pull.x*.5f,pull.y*.3f);zooTurn.x+=by.x;zooTurn.y=Mathf.Clamp(zooTurn.y+by.y,-25,60);zooSpin=Vector2.Lerp(zooSpin,by/dt,.35f);}
        else{zooSpin*=Mathf.Exp(-2.6f*dt);zooTurn.x+=zooSpin.x*dt;if(!Calm)zooTurn.x+=10*Mathf.Clamp01(Time.unscaledTime-zooTouched-2.5f)*dt;}
        if(Input.touchCount==2){
            var a=Input.GetTouch(0);var b=Input.GetTouch(1);float now=(a.position-b.position).magnitude,was=(a.position-a.deltaPosition-(b.position-b.deltaPosition)).magnitude;
            if(was>1)zooZoom=Mathf.Clamp(zooZoom*now/was,.7f,2.2f);
        }
#if !UNITY_IOS||UNITY_EDITOR
        zooZoom=Mathf.Clamp(zooZoom*(1+Input.mouseScrollDelta.y*.08f),.7f,2.2f);
#endif
    }
    float fightAt;
#if UNITY_5_3_OR_NEWER
    // ---------- the cage ----------
    static readonly Vector3 Den=new Vector3(0,-400,0);      // far below every room: no other camera sees it
    RenderTexture cage;Camera keeper;GameObject beastShown,lab;Unit pose;Material scenery;Shader shadow;
    float poseClock,encaged;int skinShown=-1;
    void Encage(){
        if(beastShown){Destroy(beastShown);beastShown=null;}Free();
        var c=zoo.cards[card];if(c.breed>0)Forge.Warm(c.breed);encaged=Time.unscaledTime;poseClock=0;
    }
    // The model of the last card leaves the memory, unless a game still keeps some of them.
    void Free(){if(skinShown>=Forge.First&&pool[skinShown].Count==0)Forge.Drop(skinShown);skinShown=-1;}
    void Uncage(){
        if(beastShown)Destroy(beastShown);beastShown=null;Free();
        if(keeper)Destroy(keeper.gameObject);keeper=null;if(cage){cage.Release();Destroy(cage);cage=null;}
        if(scenery){var t=scenery.mainTexture;Destroy(scenery);scenery=null;if(t)Resources.UnloadAsset(t);}Resources.UnloadUnusedAssets();
    }
    void Pose(Card c){
        var b=config.balance;int kind=c.id=="queen"||c.id=="titan"||c.id=="mutant"?Mission.Queen:c.kind;pose=new Unit(kind,b){age=300,stage=Stage.Patrol,offset=.6};
        if(c.breed>0){pose.breed=c.breed;pose.kin=b.breeds[c.breed-1];pose.skin=9+c.breed;pose.size=pose.kin.size;}
        else if(kind==Mission.Queen)pose.skin=c.id=="queen"?Mission.Queen:Array.Find(story.quests,q=>q.id==(c.id=="titan"?"2-5":"3-5")).bossSkin;
        if(kind==Mission.Queen&&pose.skin<=0)pose.skin=Mission.Queen;
        pose.uy=1;pose.hz=1;pose.y=Den.y;pose.lx=0;pose.ly=Den.y+pose.size*.12;pose.lz=pose.size*.5;pose.vz=.3;pose.creep=pose.breed>0?pose.kin.speed:0;pose.air=Unit.Feet;
        if(pose.breed>0&&pose.kin.chain)pose.trail=new Trail();
        beastShown=Forge.Insect(pose.skin);skinShown=pose.skin;var f=beastShown.GetComponent<Fly>();f.length=(float)pose.size;f.Wake(1);f.Dress(c.id=="mutant"?Fly.Mutant:0);
        beastShown.transform.position=Den;beastShown.transform.localScale=Vector3.one*(float)pose.size;
    }
    void ShowZoo(){
        if(page!=Page.Zoo&&page!=Page.Found){if(keeper)Uncage();return;}
        var c=zoo.cards[card];float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
        if(!beastShown){if(c.breed>0&&!Forge.Warmed&&Time.unscaledTime-encaged<4)return;Pose(c);}
        if(!keeper){
            keeper=new GameObject("Keeper").AddComponent<Camera>();keeper.enabled=false;keeper.fieldOfView=26;keeper.nearClipPlane=.01f;keeper.farClipPlane=12;keeper.clearFlags=CameraClearFlags.SolidColor;keeper.allowHDR=false;
            int px=Mathf.Clamp(Mathf.RoundToInt(cageAt.width*scale),256,1100);cage=new RenderTexture(px,Mathf.RoundToInt(px*cageAt.height/cageAt.width),24,RenderTextureFormat.ARGB32){antiAliasing=4};keeper.targetTexture=cage;
            lab=GameObject.CreatePrimitive(PrimitiveType.Quad);Destroy(lab.GetComponent<Collider>());lab.transform.SetParent(keeper.transform,false);
            scenery=lab.GetComponent<MeshRenderer>().sharedMaterial=new Material(Resources.Load<Shader>("OrbitStage"));scenery.mainTexture=Resources.Load<Texture2D>("Menu/Lab");scenery.color=new Color(.62f,.62f,.62f);
            float high=2*8*Mathf.Tan(13*Mathf.Deg2Rad);lab.transform.localPosition=new Vector3(0,high*.05f,8);lab.transform.localScale=new Vector3(high*1.35f*16/9,high*1.35f,1);
        }
        bool known=page==Page.Found?!Shape:progress.Studied(c)>0;Live(pose,dt,known&&fights);
        var tr=beastShown.transform;var fly=beastShown.GetComponent<Fly>();var ahead=Den+Vector3.forward*2;
        var mid=Den;
        if(fly.beast){tr.position=Den;fly.beast.Show(pose,ahead,pose.kin==null?1:(float)pose.kin.attack.warn,dt);if(pose.trail!=null)mid=Den-Vector3.forward*(float)pose.size*(pose.breed==Match.Snake?.30f:.42f);}
        else{fly.angry=pose.stage!=Stage.Patrol;fly.open=pose.stage==Stage.Attack;fly.speed=Vector3.forward*.3f;tr.rotation=Quaternion.identity;tr.position=Den+Vector3.up*(.03f*Mathf.Sin(poseClock*2)*(float)pose.size)+Vector3.forward*(fly.angry?.18f*(float)pose.size:0);}
        // The whole body fits, whatever its length.
        float size=(float)pose.size*(pose.trail!=null?pose.breed==Match.Snake?.60f:.92f:c.breed==Match.Spider||c.breed==Match.Mother||c.breed==Match.Parasite||c.breed==Match.Moth?1.5f:1.25f),far=size*.62f/Mathf.Tan(13*Mathf.Deg2Rad)/zooZoom;
        keeper.nearClipPlane=far*.1f;keeper.farClipPlane=far+10;
        var look=Quaternion.Euler(zooTurn.y,zooTurn.x,0);keeper.transform.SetPositionAndRotation(mid-look*Vector3.forward*far,look);
        lab.SetActive(known);keeper.backgroundColor=new Color(.13f,.17f,.15f);
        Shader.SetGlobalColor(Lamp,Color.white);
        if(known)keeper.Render();else{if(!shadow)shadow=Resources.Load<Shader>("OrbitShadow");keeper.RenderWithShader(shadow,"");}
    }
    // The same motions as in a game: a warning, the blow, a pause.
    void Live(Unit u,float dt,bool attacks){
        poseClock+=dt;u.age=300+Mathf.RoundToInt(poseClock*120);
        float warn=u.kin==null?.9f:(float)u.kin.attack.warn;
        if(attacks){
            fightAt+=dt;float t=Mathf.Repeat(fightAt,warn+2.2f);var stage=t<.25f?Stage.Patrol:t<.25f+warn?Stage.Warn:t<.25f+warn+.7f?Stage.Attack:Stage.Retreat;
            if(stage!=u.stage){u.stage=stage;u.since=u.age;u.open=stage==Stage.Attack;}
        }else if(u.stage!=Stage.Patrol){u.stage=Stage.Patrol;u.since=u.age;u.open=false;}
        bool runs=u.stage==Stage.Patrol;u.creep=runs&&u.breed>0?u.kin.speed:0;
        if(u.breed>0){if(runs)u.gait+=u.kin.speed*.62*dt/Math.Max(.01,u.kin.stride*(u.kin.chain?1:u.size));u.lift+=((u.stage==Stage.Warn||u.stage==Stage.Attack?1:0)-u.lift)*(1-Math.Exp(-5*dt));u.stab+=((u.stage==Stage.Attack?1:0)-u.stab)*(1-Math.Exp(-16*dt));}
        if(u.trail==null)return;
        float len=(float)u.size,wave=u.breed==Match.Snake?11:5,wide=len*(u.breed==Match.Snake?.075f:.05f),run=runs?poseClock*(float)u.kin.speed*.62f:0;runAt=runs?run:runAt;
        u.trail.Lay(len*1.02,u.x,u.y,u.z,0,0,1,0,1,0);float X(float s)=>Mathf.Sin((s+(runs?run:runAt))/len*wave)*wide*Mathf.Clamp01(s/len*4);
        for(int i=240;i>=0;i--){float s=i/240f*1.25f*len;u.trail.Go(u.x+X(s),u.y,u.z-s,0,1,0);}
    }
    float runAt;
#else
    void Encage(){}
    void Uncage(){}
    void ShowZoo(){}
#endif
}
