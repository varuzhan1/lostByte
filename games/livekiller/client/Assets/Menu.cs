using System.Collections.Generic;
using UnityEngine;
using Rift;

// The first page and what the pages of the shop have in common: places, cards, buttons, coins, small pictures.
// Positions are pixels of the approved picture (1672 x 941), stretched to the safe part of the screen.
public partial class Arena {
    static class MenuArt {
        public static Texture2D Room,Flies,Coin,Spin;
        static readonly Texture2D[] guns=new Texture2D[Emitter.Swatter+1];
        static readonly Dictionary<string,Texture2D> signs=new Dictionary<string,Texture2D>();
        static Texture2D Take(ref Texture2D t,string name){if(!t)t=Resources.Load<Texture2D>("Menu/"+name);return t;}
        public static Texture2D Corridor=>Take(ref Room,"Room");
        public static Texture2D Swarm=>Take(ref Flies,"Flies");
        public static Texture2D Money=>Take(ref Coin,"Coin");
        public static Texture2D Turning=>Take(ref Spin,"CoinSpin");
        public static Texture2D Gun(int i)=>Take(ref guns[i],"Gun-"+i.ToString("00"));
        public static Texture2D Sign(string n){if(!signs.TryGetValue(n,out var t))signs[n]=t=Resources.Load<Texture2D>("Hud/"+n);return t;}
        // The pictures of the missions: the chapter on the screen, then one more in every frame while the player looks at it.
        static readonly Dictionary<int,Texture2D> missions=new Dictionary<int,Texture2D>();
        static int kept=-1;
        public static Texture2D Mission(int i){if(!missions.TryGetValue(i,out var t)||!t)missions[i]=t=Resources.Load<Texture2D>("Missions/"+(i/5+1)+"-"+(i%5+1));return t;}
        public static void Near(int first,int count,int all){
            if(kept!=first){
                kept=first;var old=new List<int>();foreach(var m in missions)if(m.Key<first-count||m.Key>=first+2*count)old.Add(m.Key);
                foreach(int i in old){var t=missions[i];Drop(ref t);missions.Remove(i);}
            }
            if(Event.current.type!=EventType.Repaint)return;
            for(int i=first+count;i<Mathf.Min(all,first+2*count);i++)if(!missions.ContainsKey(i)){Mission(i);return;}
        }
        static void Drop(ref Texture2D t){if(t)Resources.UnloadAsset(t);t=null;}
        // A fight needs the memory: the large pictures are read again when the player comes back.
        public static void Leave(){Drop(ref Room);Drop(ref Flies);Drop(ref Coin);Drop(ref Spin);for(int i=0;i<guns.Length;i++)Drop(ref guns[i]);foreach(var m in missions){var t=m.Value;Drop(ref t);}missions.Clear();kept=-1;}
    }
    static readonly Color night=new Color(11/255f,15/255f,14/255f);
    float wide=960,tall=540;              // the safe part of the screen in units
    Rect At(float x,float y,float w,float h){float a=wide/1672,b=tall/941;return new Rect(480-wide/2+x*a,240-tall/2+y*b,w*a,h*b);}
    int Pt(float px)=>Mathf.Max(8,Mathf.RoundToInt(px*tall/941));
    static Rect Middle(Rect r,float w,float h)=>new Rect(r.center.x-w/2,r.center.y-h/2,w,h);
    static Rect Inside(Rect r,float x,float y,float w,float h)=>new Rect(r.x+r.width*x,r.y+r.height*y,r.width*w,r.height*h);
    static Rect In(Rect r,float aspect){float w=Mathf.Min(r.width,r.height*aspect);return Middle(r,w,w/aspect);}
    // The letters become smaller when the words are longer than their place.
    void Say(Rect r,string s,float px,Color c,bool center=true,bool heavy=false){
        if(string.IsNullOrEmpty(s))return;
        int size=Mathf.Clamp(Mathf.FloorToInt(r.width/Breadth(s)),8,Pt(px));
        float least=size*1.3f+7;if(r.height<least)r=new Rect(r.x,r.center.y-least/2,r.width,least);      // the feet of the letters are never cut
        var style=heavy?title:text;style.wordWrap=false;Write(style,r,s,size,c,center);style.wordWrap=true;
    }
    // The width of the longest line in heights of a letter.
    static float Breadth(string s){
        float w=0,most=.5f;foreach(char c in s){if(c=='\n'){w=0;continue;}w+=c==' '||c=='.'||c==','||c==':'||c=='1'?.36f:char.IsUpper(c)?.72f:char.IsDigit(c)?.58f:.57f;if(w>most)most=w;}
        return most;
    }
    // 12 650 in Russian, 12,650 in English.
    readonly Dictionary<int,string> sums=new Dictionary<int,string>();
    bool sumsRu;
    string Sum(int n){
        if(sumsRu!=ru||sums.Count>2000){sums.Clear();sumsRu=ru;}
        if(sums.TryGetValue(n,out var s))return s;
        s=Mathf.Abs(n).ToString();for(int i=s.Length-3;i>0;i-=3)s=s.Insert(i,ru?"\u00a0":",");
        return sums[n]=n<0?"-"+s:s;
    }
    string Plus(int n)=>(n<0?"":"+")+Sum(n);
    // ---------- the finger on a page ----------
    bool grab;
    float travel,touchedAt=-9;
    Vector2 grabAt,grabLast,pull;
    class Roll { public Rect area;public float most,at,speed;public bool held; }
    readonly Roll shelfRoll=new Roll(),gunRoll=new Roll();
    float spin;
    void Finger(){
        Vector2 p;bool down;
        if(Input.touchCount>0){var t=Input.GetTouch(0);p=Virtual(t.position);down=t.phase!=TouchPhase.Ended&&t.phase!=TouchPhase.Canceled;}
        else{p=Virtual(Input.mousePosition);down=Input.GetMouseButton(0);}
        pull=Vector2.zero;
        if(!down){if(grab)Swiped(grabLast-grabAt);grab=false;}
        else if(!grab){grab=true;grabAt=grabLast=p;travel=0;}
        else{pull=p-grabLast;grabLast=p;travel=Mathf.Max(travel,(p-grabAt).magnitude);}
        float dt=Mathf.Clamp(Time.unscaledDeltaTime,.001f,.1f);
        if(page==Page.Store)Glide(shelfRoll,false,dt);
        if(page==Page.Gear)Glide(gunRoll,true,dt);
        if(page==Page.Honours)Glide(honourRoll,true,dt);
        if(page==Page.Zoo||page==Page.Found)TurnZoo(dt);
        if(page!=Page.Store&&page!=Page.Gear||order!=null){spin=0;return;}
        // The weapon follows the finger and goes on for a moment; left alone it turns slowly.
        bool on=grab&&stageAt.Contains(grabAt);
        if(on){touchedAt=Time.unscaledTime;rig.around.x-=pull.x*.42f;rig.around.y=Mathf.Clamp(rig.around.y-pull.y*.25f,-32,38);spin=Mathf.Lerp(spin,-pull.x*.42f/dt,.35f);}
        else{
            spin*=Mathf.Exp(-2.6f*dt);rig.around.x+=spin*dt;float quiet=Time.unscaledTime-touchedAt-2.5f;
            if(quiet>0&&!Calm){rig.around.x+=9*Mathf.Clamp01(quiet)*dt;rig.around.y=Mathf.Lerp(rig.around.y,6,dt*.8f);}
        }
        if(Input.touchCount==2){
            var a=Input.GetTouch(0);var b=Input.GetTouch(1);float now=(a.position-b.position).magnitude,was=(a.position-a.deltaPosition-(b.position-b.deltaPosition)).magnitude;
            if(was>1)rig.zoom=Mathf.Clamp(rig.zoom*now/was,.7f,1.5f);
        }
    }
    void Glide(Roll r,bool up,float dt){
        r.held=grab&&order==null&&r.area.Contains(grabAt);float move=up?pull.y:pull.x;
        if(r.held){r.at-=move;r.speed=Mathf.Lerp(r.speed,-move/dt,.4f);}else{r.at+=r.speed*dt;r.speed*=Mathf.Exp(-4*dt);}
        float to=Mathf.Clamp(r.at,0,Mathf.Max(0,r.most));if(to!=r.at&&!r.held){r.speed=0;r.at=Mathf.Lerp(r.at,to,1-Mathf.Exp(-14*dt));}
    }
    // Brings a chosen thing of a list into the picture.
    void Reach(Roll r,float from,float to,float size){if(from<r.at)r.at=from;else if(to>r.at+size)r.at=to-size;r.speed=0;}
    // ---------- cards and buttons ----------
    bool onQuestion;                          // the question over the page is being drawn: only its own buttons work
    bool Press(Rect r){
        if((order!=null||sheet!=Sheet.None)&&!onQuestion)return false;
        if(!GUI.Button(r,GUIContent.none,GUIStyle.none)||travel>9)return false;
        Sfx(Fx.Click);return true;
    }
    // A pressed card goes in a little. The place of the touch stays.
    Rect Deep(Rect r){
        if(!grab||travel>9||(order!=null||sheet!=Sheet.None)&&!onQuestion||!r.Contains(Event.current.mousePosition))return r;
        return Middle(r,r.width*.972f,r.height*.972f);
    }
    void Card(Rect r,bool chosen=false,float alpha=1){Nine(r,plate,alpha);if(chosen)Nine(r,MenuArt.Sign("Ring"),alpha);}
    void Sign(Rect r,string name,Color c){float s=Mathf.Min(r.width,r.height);Pic(Middle(r,s,s),MenuArt.Sign(name),c);}
    bool Tile(Rect place,string sign,Color c){var r=Deep(place);Card(r);Sign(Inside(r,.1f,.14f,.8f,.72f),sign,c);return Press(place);}
    bool Tile(Rect place,string words,float px,bool hot=false){var r=Deep(place);Nine(r,hot?plateHot:plate,1);Say(Inside(r,.05f,0,.9f,1),words,px,hot?night:white);return Press(place);}
    // Words, a coin and a number as one line in the middle of a button.
    bool Price(Rect place,string words,int price,float px,bool hot){
        var r=Deep(place);Nine(r,hot?plateHot:plate,1);Color c=hot?night:white;
        if(price<=0){Say(Inside(r,.05f,0,.9f,1),words,px,c);return Press(place);}
        string n=Sum(price);float size=Pt(px),a=words.Length==0?0:Breadth(words)*size,b=n.Length*size*.56f,k=size*1.35f,all=a+(a>0?size*.3f:0)+k+size*.2f+b,fit=Mathf.Min(1,r.width*.92f/all);
        float x=r.center.x-all*fit/2;if(a>0){Say(new Rect(x,r.y,a*fit,r.height),words,px*fit,c);x+=(a+size*.3f)*fit;}
        Pic(new Rect(x,r.center.y-k*fit/2,k*fit,k*fit),MenuArt.Sign("CoinS"),white);x+=(k+size*.2f)*fit;
        Write(text,new Rect(x,r.y,b*fit+8,r.height),n,Mathf.Max(8,Mathf.FloorToInt(size*fit)),c,false);
        return Press(place);
    }
    // One weapon with one paint: 2 x 5 pictures on a sheet, made by the game itself (Capture/Shots.cs).
    void Thumb(Rect r,int gun,int paint,Color c){
        var t=MenuArt.Gun(gun);if(!t)return;
        GUI.color=c;GUI.DrawTextureWithTexCoords(In(r,2),t,new Rect(paint%2*.5f,1-(paint/2+1)*.2f,.5f,.2f));GUI.color=Color.white;
    }
    int PaintOf(int gun){string id=progress.Skin(shop,gun);for(int i=0;i<shop.skins.Length;i++)if(shop.skins[i].id==id)return i;return 0;}
    void Flier(Rect r,float phase,bool back,Color c){
        var t=MenuArt.Swarm;if(!t)return;
        int n=Calm?3:(int)((Time.unscaledTime*15+phase*16)%16);
        GUI.color=c;GUI.DrawTextureWithTexCoords(In(r,1.2f),t,new Rect(n%4*.25f+(back?.25f:0),1-(n/4+1)*.25f,back?-.25f:.25f,.25f));GUI.color=Color.white;
    }
    void SpinCoin(Rect r,float turns,Color c){
        var t=MenuArt.Turning;if(!t)return;
        int n=(int)(Mathf.Repeat(turns,1)*24)%24;GUI.color=c;GUI.DrawTextureWithTexCoords(In(r,1),t,new Rect(n%6/6f,1-(n/6+1)*.25f,1/6f,.25f));GUI.color=Color.white;
    }
    // ---------- the coins of the player ----------
    int owed;                             // coins of the last game that have not flown to the balance yet: they already belong to the player
    float shownCoins=-1;
    void Count(){
        int to=progress.Coins-owed;
        shownCoins=shownCoins<0||Calm?to:Mathf.MoveTowards(shownCoins,to,Mathf.Max(30,Mathf.Abs(to-shownCoins)*5)*Time.unscaledDeltaTime);
    }
    bool Balance(Rect place){
        var r=Deep(place);Card(r);float s=r.height*.62f;
        Pic(new Rect(r.x+r.height*.16f,r.center.y-s/2,s,s),MenuArt.Sign("CoinS"),white);
        Say(new Rect(r.x+r.height*.82f,r.y,r.width-r.height*.94f,r.height),Sum(Mathf.RoundToInt(shownCoins)),38,white);
        return Press(place);
    }
    // ---------- the frame of a page ----------
    Page seenPage;
    float pageAt;
    // 0..1: how far the card number i has come in.
    float Come(int i)=>Calm?1:Mathf.SmoothStep(0,1,(Time.unscaledTime-pageAt-i*.045f)*4.5f);
    void Veil(Rect r,float come){if(come<1)Box(new Rect(r.x-2,r.y-2,r.width+4,r.height+4),night,1-come);}
    Rect Whole=>new Rect(-origin.x/scale-1,-origin.y/scale-1,Screen.width/scale+2,Screen.height/scale+2);
    void Mark(Rect r){var t=MenuArt.Sign("Logo");float w=Mathf.Min(r.width,r.height*7.75f),h=w/7.75f;Pic(new Rect(r.x,r.center.y-h/2,w,h),t,white);}
    // The upper line of the shop: name, coins, present, profile, settings, the way back.
    void Top(){
        Mark(At(60,50,580,100));
        if(Balance(At(790,57,270,86))){if(page==Page.Store)OpenHistory();else OpenStore(Shelf.Guns,Page.Gear);}
        if(Tile(At(1093,57,104,86),"Gift",progress.CanGift(Now)?HudTheme.Highlight:white))Leap(Page.Day);
        if(Tile(At(1227,57,104,86),"User",white))Leap(Page.Profile);
        if(Tile(At(1359,57,104,86),"Gear",white))Leap(Page.Options);
        if(Tile(At(1491,57,126,86),"Back",white))CloseShop();
    }
    void Leap(Page p){viewing=weapon;page=p;}
    // ---------- the first page ----------
    static readonly float[,] swarm={{.35f,.30f,.70f,1},{.44f,.655f,.40f,.92f},{.80f,.13f,.25f,.80f},{.63f,.20f,.15f,.55f},{.90f,.35f,.18f,.62f},{.76f,.49f,.27f,.80f},{.62f,.52f,.18f,.62f},{.86f,.67f,.22f,.72f},{.64f,.42f,.10f,.42f}};
    void HomePage(){
        Box(Whole,night);
        Mark(At(113,47,755,103));
        if(Balance(At(885,57,190,86)))OpenStore(Shelf.Guns,Page.Home);
        if(Tile(At(1093,57,104,86),"Gift",progress.CanGift(Now)?HudTheme.Highlight:white))page=Page.Day;
        if(Tile(At(1227,57,104,86),"User",white))page=Page.Profile;
        if(Tile(At(1359,57,104,86),"Gear",white))page=Page.Options;
        if(Tile(At(1491,57,126,86),ru?"EN":"RU",42)){ru=!ru;Save();}
        Campaign(At(55,193,780,675));
        var a=At(857,193,378,317);var b=At(1255,193,377,317);var c=At(860,530,377,330);var d=At(1255,530,377,330);
        var r=Deep(a);Card(r);float up=Calm?0:Mathf.Sin(Time.unscaledTime*1.1f)*.012f;
        Flier(Inside(r,.04f,-.03f+up,.98f,.80f),.4f,true,white);Say(Inside(r,.04f,.71f,.92f,.24f),T("Fly swarm","Атака мух"),42,white);Veil(a,Come(1));
        if(Press(a))Calibrate(true);
        r=Deep(b);Card(r);Sign(Inside(r,.1f,.10f,.8f,.60f),"Target",white);Say(Inside(r,.04f,.71f,.92f,.24f),T("Training","Тренировка"),42,white);Veil(b,Come(2));
        if(Press(b))Calibrate(false);
        r=Deep(c);Card(r);Sign(Inside(r,.1f,.17f,.8f,.46f),"Grid",white);Say(Inside(r,.04f,.70f,.92f,.24f),T("Modes","Режимы"),42,white);Veil(c,Come(3));
        if(Press(c))page=Page.Modes;
        r=Deep(d);Card(r);Thumb(Inside(r,.07f,.08f,.86f,.60f),weapon,PaintOf(weapon),white);Say(Inside(r,.04f,.70f,.92f,.24f),T("Arsenal","Арсенал"),42,white);Veil(d,Come(4));
        if(Press(d))OpenArsenal();
    }
    void Campaign(Rect r){
        var t=MenuArt.Corridor;float now=Calm?0:Time.unscaledTime;
        if(t){
            // The picture fills the card and drifts a little: nothing is squeezed.
            const float aspect=1.156f;float a=r.width/r.height,w=Mathf.Min(1,a/aspect)*.965f,h=Mathf.Min(1,aspect/a)*.965f;
            GUI.DrawTextureWithTexCoords(new Rect(r.x+1.5f,r.y+1.5f,r.width-3,r.height-3),t,new Rect((1-w)*(.5f+.35f*Mathf.Sin(now*.13f)),(1-h)*(.5f+.35f*Mathf.Sin(now*.17f+1)),w,h));
        }
        for(int i=swarm.GetLength(0)-1;i>=0;i--){
            float s=swarm[i,2]*Mathf.Min(r.width,r.height*1.156f),x=r.x+r.width*swarm[i,0],y=r.y+r.height*swarm[i,1],f=i*1.7f,near=swarm[i,3];
            x+=Mathf.Sin(now*(.5f+i*.07f)+f)*r.width*.010f;y+=Mathf.Sin(now*(.8f+i*.05f)+f*2)*r.height*.010f;
            Flier(new Rect(x-s/2,y-s/2.4f,s,s/1.2f),i*.31f,i==2||i==7,new Color(near,near,near,.45f+.55f*near));
        }
        // Dust in the light of the corridor.
        if(!Calm)for(int i=0;i<9;i++){
            float p=Mathf.Repeat(now*(.022f+i*.003f)+i*.137f,1),x=Mathf.Repeat(i*.381f+.03f*Mathf.Sin(now*.4f+i),1),s=1.6f+i%3;
            Pic(new Rect(r.x+r.width*(.05f+.9f*x),r.y+r.height*(.80f-.74f*p),s,s),HudTheme.Knob,new Color(.55f,.95f,.5f,.42f*Mathf.Sin(p*Mathf.PI)));
        }
        Nine(r,MenuArt.Sign("Frame"),1);
        int won=progress.Count("missions"),all=story.quests.Length;
        var line=Inside(r,.045f,.700f,.91f,.05f);Shade(line,T("Missions  ","Задания  ")+won+" / "+all+T("       Stars  ","       Звёзды  ")+progress.AllStars+" / "+3*all,Pt(25),white);
        var place=At(88,715,714,122);var b=Deep(place);Nine(b,plateHot,1);
        float k=b.height*.62f;Pic(new Rect(b.x+b.width*.10f,b.center.y-k/2,k,k),MenuArt.Sign("Play"),night);
        Say(new Rect(b.x+b.width*.23f,b.y,b.width*.72f,b.height),T("Swarm Protocol","Протокол «Рой»"),60,night,false);
        Veil(r,Come(0));
        if(Press(place)||Press(r))page=Page.Story;
    }
}
