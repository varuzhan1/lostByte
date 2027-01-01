using UnityEngine;
using Rift;
public partial class Arena {
    readonly Color[] colors=new Color[6];
    Color ink=>colors[0]; Color panel=>colors[1]; Color cyan=>colors[2]; Color violet=>colors[3]; Color orange=>colors[4]; Color white=>colors[5];
    GUIStyle text,field,title;
    Texture2D plate,plateHot,bar,cross,glow,lockArt,shackle,drops,dropsSick;
    float scale,opacity,fx,inset;
    Vector2 origin;
    bool ru,left,motion,contrast,Calm;
    int quality;
    string host="",code="";
    int policyPage;
    bool policyRU;
    readonly System.Collections.Generic.List<string> policyPages=new System.Collections.Generic.List<string>();
    string T(string en,string other)=>ru?other:en;
    void LoadOptions(){
        ru=PlayerPrefs.GetInt("ru",Application.systemLanguage==SystemLanguage.Russian?1:0)==1;
        left=PlayerPrefs.GetInt("left")==1;heart=PlayerPrefs.GetInt("heart",1)==1;haptics.level=Mathf.Clamp(PlayerPrefs.GetInt("haptics",PlayerPrefs.GetInt("buzz",1)==0?0:2),0,3);
        contrast=PlayerPrefs.GetInt("contrast")==1;motion=PlayerPrefs.GetInt("motion",1)==1;
        opacity=PlayerPrefs.GetFloat("opacity",.9f);fx=PlayerPrefs.GetFloat("fx",.65f);
        inset=Mathf.Clamp(PlayerPrefs.GetFloat("inset",0),0,70);
        lift=Mathf.Clamp(PlayerPrefs.GetFloat("lift",6),0,35);
        size=Mathf.Clamp(PlayerPrefs.GetFloat("size",1.08f),.95f,1.22f);
        sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat("sensitivity",1),.4f,2.2f);
        quality=Mathf.Clamp(PlayerPrefs.GetInt("quality",3),0,3);
        Calm=PlayerPrefs.GetInt("calm",SystemCalm()?1:0)==1;
        overhead=PlayerPrefs.GetInt("overhead")==1;footing=PlayerPrefs.GetInt("foot",1)==1;KnowBuild();AskVersion(true);
        clips=Recorder.Able&&PlayerPrefs.GetInt("clips",0)==1;
        grade=Mathf.Clamp(PlayerPrefs.GetInt("grade",1),0,config.balance.grades.Length-1);
        host=config.endpoint??"";
        Texture2D Art(string name)=>Resources.Load<Texture2D>("Hud/"+name);
        plate=Art("Plate");plateHot=Art("PlateHot");bar=Art("Bar");cross=Art("Cross");glow=Art("Glow");
        HudTheme.Load();lockArt=Art("Lock");shackle=Art("Shackle");drops=Art("Drops");dropsSick=Art("DropsSick");
        Apply();
    }
    void Apply(){
        for(int i=0;i<6;i++)ColorUtility.TryParseHtmlString("#"+config.palette[i],out colors[i]);
        if(contrast){colors[2]=Color.yellow;colors[4]=new Color(1,.35f,.25f);}
        ApplyQuality(thermal>=2||Time.unscaledTime<relaxAt?0:quality==3?1:quality);
    }
    void Save(){
        PlayerPrefs.SetInt("ru",ru?1:0);PlayerPrefs.SetInt("left",left?1:0);
        PlayerPrefs.SetInt("haptics",haptics.level);PlayerPrefs.SetInt("motion",motion?1:0);
        PlayerPrefs.SetInt("overhead",overhead?1:0);PlayerPrefs.SetInt("foot",footing?1:0);PlayerPrefs.SetInt("contrast",contrast?1:0);PlayerPrefs.SetInt("quality",quality);
        SoundSettings.Save();
        PlayerPrefs.SetFloat("opacity",opacity);PlayerPrefs.SetFloat("fx",fx);
        PlayerPrefs.SetFloat("lift",lift);PlayerPrefs.SetFloat("size",size);
        PlayerPrefs.SetFloat("sensitivity",sensitivity);PlayerPrefs.SetInt("calm",Calm?1:0);
        PlayerPrefs.SetFloat("inset",inset);PlayerPrefs.Save();Apply();
    }
    void Layout(){
#if LK_CAPTURE
        Rect safe=SafeArea;
#else
        Rect safe=Screen.safeArea;
#endif
        scale=TouchLayout.Scale(safe.width,safe.height);
        origin=new Vector2(safe.center.x,Screen.height-safe.center.y)-new Vector2(480,240)*scale;
        wide=safe.width/scale;tall=safe.height/scale;
        pads=new TouchLayout(left,inset,lift,size,safe.width/scale,safe.height/scale,Tilted);
    }
    Vector2 Virtual(Vector2 p)=> (new Vector2(p.x,Screen.height-p.y)-origin)/scale;
    Rect BoundsOf(TouchLayout.Pad pad)=>new Rect(pad.x,pad.y,pad.w,pad.h);
    // Numbers on the screen of a fight: every text is made once, not in every frame.
    readonly System.Collections.Generic.Dictionary<(string,int,string),string> said=new System.Collections.Generic.Dictionary<(string,int,string),string>();
    string Say(int n,string after="")=>Say("",n,after);
    string Say(string before,int n,string after=""){
        var key=(before,n,after);
        if(said.TryGetValue(key,out var s))return s;
        if(said.Count>4000)said.Clear();
        return said[key]=before+n+after;
    }
    void Box(Rect r,Color c,float alpha=1){
        GUI.color=new Color(c.r,c.g,c.b,alpha);GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
    }
    void Label(Rect r,string s,int size,Color c,bool center=false)=>Write(text,r,s,size,c,center);
    // Headings and numbers: the leaning heavy cut of the same family.
    void Title(Rect r,string s,int size,Color c,bool center=true)=>Write(title,r,s,size,c,center);
    void Write(GUIStyle style,Rect r,string s,int size,Color c,bool center){
        style.fontSize=size;style.normal.textColor=c;
        style.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        GUI.Label(r,s,style);
    }
    // Text right over the picture of the camera needs a shadow on any background.
    void Shade(Rect r,string s,int size,Color c,bool heavy=false){
        var dark=ink;dark.a=c.a*.75f;var low=r;low.x+=1.2f;low.y+=1.4f;
        Write(heavy?title:text,low,s,size,dark,true);Write(heavy?title:text,r,s,size,c,true);
    }
    void Pic(Rect r,Texture2D t,Color c){GUI.color=c;GUI.DrawTexture(r,t);GUI.color=Color.white;}
    bool grouped;                         // inside a cut out window places are counted from its corner, which is a whole pixel
    Rect Even(Rect r){
        float ox=grouped?0:origin.x,oy=grouped?0:origin.y;float X(float v)=>(Mathf.Round(ox+v*scale)-ox)/scale;float Y(float v)=>(Mathf.Round(oy+v*scale)-oy)/scale;
        return Rect.MinMaxRect(X(r.x),Y(r.y),X(r.x+r.width),Y(r.y+r.height));
    }
    // A frame of any size without stretched corners.
    void Nine(Rect r,Texture2D t,float alpha){
        // The nine pieces meet on whole pixels: otherwise a thin line shows between them.
        r=Even(r);const float edge=.19f;float k=Mathf.Round(Mathf.Min(15,r.height*.36f)*scale)/scale;
        GUI.color=new Color(1,1,1,alpha);
        for(int i=0;i<3;i++)for(int j=0;j<3;j++){
            float x=i==0?0:i==1?k:r.width-k,w=i==1?r.width-2*k:k,y=j==0?0:j==1?k:r.height-k,h=j==1?r.height-2*k:k;
            float u=i==0?0:i==1?edge:1-edge,du=i==1?1-2*edge:edge,v=j==0?1-edge:j==1?edge:0,dv=j==1?1-2*edge:edge;
            GUI.DrawTextureWithTexCoords(new Rect(r.x+x,r.y+y,w,h),t,new Rect(u,v,du,dv));
        }
        GUI.color=Color.white;
    }
    // A rounded bar: the coloured part is cut, not squeezed.
    void Gauge(Rect r,float part,Color c){
        part=Mathf.Clamp01(part);
        Pic(r,bar,new Color(0,0,0,.55f));
        if(part<=0)return;
        GUI.color=c;GUI.DrawTextureWithTexCoords(new Rect(r.x,r.y,r.width*part,r.height),bar,new Rect(0,0,part,1));GUI.color=Color.white;
    }
    bool Btn(Rect r,string s,bool hot=false){
        bool hover=r.Contains(Event.current.mousePosition);
        Nine(r,hot?plateHot:plate,hover?1:opacity);
        Label(r,s,18,hot?ink:white,true);
        if(page==Page.Game&&(Application.isMobilePlatform||Input.touchCount>0))return false;
        if(!GUI.Button(r,GUIContent.none,GUIStyle.none)||order!=null)return false;
        Sfx(Fx.Click);return true;
    }
    bool Row(int index,string s,bool hot=false)=>Btn(new Rect(50,149+index*59,330,50),s,hot);
    void Header(string name){
        Mark(new Rect(50,46,190,24));
        Title(new Rect(48,72,750,56),name,42,white,false);
        Box(new Rect(50,127,150,2),cyan,.8f);
    }
    void Back(){if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД"))&&Time.unscaledTime-playedAt>.45f)ExitGame();}      // the second tap of a quick finger on PLAY falls here
    void OnGUI(){
        if(text==null){
            text=new GUIStyle(GUI.skin.label){font=HudTheme.Plain,fontStyle=FontStyle.Normal,wordWrap=true};
            title=new GUIStyle(text){font=HudTheme.Heavy,fontStyle=FontStyle.Normal};
            field=new GUIStyle(GUI.skin.textField){fontSize=25,alignment=TextAnchor.MiddleCenter};
        }
        GUI.matrix=Matrix4x4.TRS(origin,Quaternion.identity,Vector3.one*scale);
        Cover();
        if(page!=seenPage){seenPage=page;pageAt=Time.unscaledTime;order=null;sheet=Sheet.None;}
        if(page!=Page.Game&&page!=Page.Gear&&page!=Page.Store)Box(new Rect(-2000,-1000,5000,3000),ink,page==Page.Lobby||page==Page.Calibration||page==Page.Zone&&walk!=Walk.Move ? .50f:page==Page.Gloves ? .22f:page==Page.Reward?.30f:.93f);
        if(page==Page.Game){Hud();return;}
        if((duel||hunting&&snap!=null)&&Lost){
            Header(T("Connection failed","Ошибка связи"));
            Label(new Rect(50,140,800,66),T("Check the room code and network, or return to solo play.","Проверь код комнаты и сеть или вернись в одиночный режим."),22,orange);
            if(snap!=null&&net.error!="CLOSED"&&net.error!="HTTP 401"&&Row(1,T("Reconnect","Подключиться снова"),true)){retries=0;net.Reconnect();}
            if(snap==null&&Row(1,T("Try again","Повторить"),true))net.error=null;
            Back();return;
        }
        if(page!=Page.Intro&&page!=Page.Lobby&&page!=Page.Result&&page!=Page.Reward&&page!=Page.Home&&page!=Page.Gear&&page!=Page.Store&&page!=Page.Story&&page!=Page.Alert&&page!=Page.Found&&Btn(new Rect(812,40,100,42),ru?"EN":"RU")){ru=!ru;Save();}
        switch(page){
        case Page.Intro:
            if(launchIcon)GUI.DrawTexture(new Rect(411,55,138,138),launchIcon);
            Label(new Rect(0,193,960,51),"L O S T B Y T E",18+Mathf.RoundToInt(5*Mathf.SmoothStep(0,1,(Time.unscaledTime-boot)*2)),cyan,true);
            Title(new Rect(0,236,960,90),config.title,60,white);
            Box(new Rect(310,351,340*Mathf.Clamp01((Time.unscaledTime-boot)/1.25f),4),cyan);break;
        case Page.Safety:
            Header(T("Clear your play area","Подготовь площадку"));
            Label(new Rect(50,135,850,160),T("Play in a clear private space away from roads and stairs. Turn around freely: the flies are on every side. Watch what is around you and do not walk backwards. Never point the camera at bystanders. Pause if anyone enters or if you feel dizzy.","Выбери свободное место в помещении, вдали от дорог и лестниц. Убедитесь, что вокруг достаточно свободного места. Следите за окружающей обстановкой и не пятьтесь назад. Не направляй камеру на людей. Сделай паузу, если кто-то вошёл или у тебя закружилась голова.")+(config.duel?T(" Use tags on stands with a consenting partner."," Используй метки на подставках с согласия напарника."):""),22,white);
            if(Row(3,T("Area checked","Площадка проверена"),true))page=PlayerPrefs.GetInt("asked")==1?Page.Home:Page.Permissions;break;
        case Page.Permissions:
            Header(T("Camera access","Доступ к камере"));
            Label(new Rect(50,147,840,120),T("The flies live in your real room, so the game needs the camera. The picture and the map of the room stay on this phone: nothing is sent, and a video is made only if you switch it on. iOS will ask for the permission before the first game.","Мухи живут в твоей настоящей комнате, поэтому игре нужна камера. Картинка и карта комнаты остаются на телефоне: ничего не отправляется, а видео пишется, только если его включить. Перед первой игрой iOS спросит разрешение."),22,white);
            if(Row(3,T("Clear","Понятно"),true)){PlayerPrefs.SetInt("asked",1);PlayerPrefs.Save();page=Page.Home;}break;
        case Page.Calibration: Ready();break;
        case Page.CameraIssue:
            Header(T("Camera unavailable","Камера недоступна"));
            Label(new Rect(50,126,855,75),feed.Denied?T("The game has no permission for the camera. Open the settings of iOS, switch Camera on and come back.","У игры нет разрешения на камеру. Открой настройки iOS, включи «Камера» и вернись."):
                feed.Failed?T("Augmented reality has not started on this phone. Close other programs that use the camera and try again.","Дополненная реальность не запустилась на этом телефоне. Закрой другие программы с камерой и повтори."):
                T("The camera gives no picture. Close other programs that use it and try again.","Камера не передаёт изображение. Закрой другие программы с камерой и повтори."),20,white);
            if(resuming)Label(new Rect(50,350,855,30),T("The game waits: nothing is lost.","Игра ждёт: ничего не потеряно."),17,cyan);
            if(Row(1,T("Try again","Повторить"),!feed.Denied))Calibrate(waveChoice,resuming);
#if UNITY_IOS && !UNITY_EDITOR
            if(Row(2,T("Open Settings","Настройки iOS"),feed.Denied)){settingsPending=true;feed.OpenSettings();}
#endif
            Back();break;
        case Page.Home: HomePage();break;
        case Page.Story: StoryPage();break;
        case Page.Zone: ZonePage();break;
        case Page.Store: StorePage();Question();break;
        case Page.History: HistoryPage();break;
        case Page.Gloves: GlovePage();Question();break;
        case Page.Gear: GearPage();Question();break;
        case Page.Reward: RewardPage();break;
        case Page.Credits: Credits();break;
        case Page.Profile: ProfilePage();break;
        case Page.Modes: ModesPage();break;
        case Page.Day: DayPage();break;
        case Page.Honours: HonoursPage();break;
        case Page.Zoo: ZooPage();break;
        case Page.Alert: AlertPage();break;
        case Page.Found: FoundPage();break;
        case Page.Data: DataPage();break;
        case Page.Foot: FootPage();break;
        case Page.Renewal: RenewalPage();break;
        case Page.Diagnostics:
            Header(T("Session diagnostics","Диагностика сессии"));
            Label(new Rect(50,139,840,70),Application.version+" ("+config.build+")   /   "+SystemInfo.deviceModel+"\n"+SystemInfo.operatingSystem,21,white);
            Label(new Rect(50,212,840,150),stats,21,cyan);
            if(Btn(new Rect(50,398,250,49),T("Refresh now","Обновить")))CaptureStats();
            if(Btn(new Rect(310,398,330,49),T("Audio preview","Прослушивание"))){tried=weapon;sound.Prepare(tried);page=Page.Audition;}
            Back();break;
        case Page.Options: Options();break;
        case Page.Sound: SoundPage();break;
        case Page.Audition: AuditionPage();break;
        case Page.Privacy:
            Header(T("Privacy policy","Конфиденциальность"));
            if(policyPages.Count==0||ru!=policyRU)LoadPolicy();
            Label(new Rect(49,135,856,240),policyPages[policyPage],18,white);
            if(policyPage>0&&Btn(new Rect(50,398,150,49),T("Previous","Назад")))policyPage--;
            Label(new Rect(213,398,90,49),(policyPage+1)+" / "+policyPages.Count,18,cyan,true);
            if(policyPage+1<policyPages.Count&&Btn(new Rect(316,398,150,49),T("Next","Далее")))policyPage++;
            if(Btn(new Rect(745,398,167,49),T("Close","Закрыть")))page=Page.Options;
            break;
        case Page.Controls:
            Header(T("Controls","Управление"));
            if(Row(0,T("Left-handed","Левая рука")+(left?"  +":"  -")))left=!left;
            Label(new Rect(50,208,330,50),T("The view turns with the phone","Обзор поворачивается вместе с телефоном"),16,white);
            if(Row(2,T("Vibration:  ","Вибрация:  ")+Strength)){haptics.level=(haptics.level+1)%4;Feel(Haptic.Heavy);}
            if(Row(3,T("Signs over flies:  ","Знаки над мухами:  ")+(overhead?T("on","вкл."):T("off","выкл."))))overhead=!overhead;
            size=Slide(T("Button size","Размер кнопок"),size,0,.95f,1.22f);
            inset=Slide(T("Side margin","Отступ по бокам"),inset,1,0,70);
            lift=Slide(T("Raise buttons","Высота кнопок"),lift,2,0,35);
            opacity=Slide(T("Opacity","Непрозрачность"),opacity,3,.5f);
            if(Btn(new Rect(456,385,456,50),T("Kick with your foot:  ","Удар ногой:  ")+(footing?T("on","вкл."):T("off","выкл.")))){Save();page=Page.Foot;}
            if(Row(4,T("Save","Сохранить"),true)){Save();page=Page.Home;}break;
        case Page.Network: if(hunting)HuntPage();else NetworkPage();break;
        case Page.Lobby: if(hunting)HuntLobby();else LobbyPage();break;
        case Page.Pause:
            Header(T("Paused","Пауза"));
            if(duel||hunting)Label(new Rect(405,140,475,90),T("The duel clock keeps running","Время дуэли продолжает идти"),20,orange);
            if(Row(0,T("Resume","Продолжить"),true)){
                if(!duel)Calibrate(solo.campaign,true);
                else {resuming=true;StartCalibrated();}
            }
            if(Row(1,T("Leave match","Выйти из матча"))){ExitGame();break;}
            if(!duel&&!hunting){PauseStock();Question();}break;
        case Page.Result:
            if(duel){DuelResult();break;}
            if(hunting){HuntResult();break;}
ResultPage();break;
        }
    }
    string Handling(Emitter gun)=>gun.mode==FireMode.Swing?T("Let the fly come within an arm and strike","Подпусти муху на расстояние руки и бей"):
        gun.mode==FireMode.Auto?T("Automatic: hold to fire","Автоматический огонь: удерживай"):
        gun.mode==FireMode.Burst?T("Burst: three rounds per tap","Серия: три выстрела по нажатию"):
        gun.mode==FireMode.Hold?T("Precise: hold for 0.7 s, then release","Точный выстрел: удержи 0,7 с и отпусти"):
        T("Single: one shot per tap","Одиночный: выстрел по нажатию");
    // Required by the licence of the models (CC BY 4.0): author, source, licence and a note about changes. The same list is in LICENSES.md.
    static readonly string[,] authors={
        {"MarkkuK","g17-pistol-374ba78efdef4151acd626fb82f81369"},{"HYQQM","gameready-colt-python-revolver-3def6e3980e64dfa832f298004ce1b94"},
        {"Daniel Zamary","hk-mp5-smg-fad0226e1dcf4af180f707a5509d3a4e"},{"Rotuma","p90-82d8b9f1e02b48f9b012698dcfa3352b"},
        {"suspensy","akmn-8a32337fe2eb4d528f82021d44e13bc8"},{"8sianDude","colt-m4a1-carbine-fa4a73faf4234e5db4066335074a7655"},
        {"notcplkerry","low-poly-fn-scar-h-12bea6cc5949427590725eee7990c2cc"},{"Dmitriev Evgeny","steyr-aug-a3-62ca412c88a64c0287774496b7f351fc"},
        {"Urpo","remington-870-shotgun-05a6a02909ee4fcfa5cde3d76cb067f0"},{"ErhanMatur","awm-bacc05ad5c074c9daa3aa7ca02766a6c"}};
    void Credits(){
        Header(T("3D model authors","Авторы 3D-моделей"));
        for(int i=0;i<authors.GetLength(0);i++)
            if(Btn(new Rect(50+i%2*434,138+i/2*47,426,41),config.weapons[i].title+"   /   "+authors[i,0]))Application.OpenURL("https://sketchfab.com/3d-models/"+authors[i,1]);
        Label(new Rect(50,374,860,20),T("Licence CC BY 4.0. Changed by LostByte: markings, materials, moving parts.","Лицензия CC BY 4.0. Изменено LostByte: надписи, материалы, подвижные части."),14,white);
        Label(new Rect(50,392,680,20),T("Hands: Human Base Meshes, Blender Studio, CC0. Changed by LostByte.","Руки: Human Base Meshes, Blender Studio, CC0. Изменено LostByte."),14,white);
        if(Btn(new Rect(50,416,230,40),T("Licence text","Текст лицензии")))Application.OpenURL("https://creativecommons.org/licenses/by/4.0/");
        if(Btn(new Rect(745,412,167,42),T("Close","Закрыть")))page=Page.Options;
    }
    void LoadPolicy(){
        policyPage=0;policyRU=ru;policyPages.Clear();
        var policy=Resources.Load<TextAsset>(ru?"PolicyRU":"PolicyEN");
        string content=policy?policy.text.Trim():T("Camera frames remain on your device.","Кадры камеры остаются на устройстве.");
        text.fontSize=18;
        while(content.Length>0){
            int split=content.Length;
            while(split>1&&text.CalcHeight(new GUIContent(content.Substring(0,split)),850)>230){
                int pos=content.LastIndexOf(' ',split-1);
                split=pos>0?pos:split/2;
            }
            policyPages.Add(content.Substring(0,split));
            content=content.Substring(split).TrimStart();
        }
        if(policyPages.Count==0)policyPages.Add(config.title);
    }
    float Slide(string label,float value,int row,float min=0,float max=1){
        Label(new Rect(455,134+row*48,265,39),label,16,white);
        return GUI.HorizontalSlider(new Rect(704,147+row*48,196,27),value,min,max);
    }
    void Options(){
        Header(T("Settings","Настройки"));
        if(Row(0,T("Controls","Управление"))){Save();page=Page.Controls;}
        if(Row(1,T("Contrast","Контраст")+(contrast?"  +":"  -")))contrast=!contrast;
        if(Row(2,quality==0?T("Performance","Скорость"):quality==1?T("Balanced","Баланс"):quality==2?T("Quality","Качество"):T("Automatic","Автоматически")))quality=(quality+1)%4;
        if(Row(3,T("Privacy policy","Конфиденциальность")))page=Page.Privacy;
        if(Row(4,T("3D model authors","Авторы 3D-моделей")))page=Page.Credits;
        SoundSettings.Set(Bus.Master,Slide(T("Sound","Звук"),SoundSettings.Get(Bus.Master),0));
        fx=Slide(T("Flashes and blood","Вспышки и кровь"),fx,1);
        if(Btn(new Rect(456,327,456,50),Calm?T("Less motion:  on","Меньше движения:  вкл."):T("Less motion:  off","Меньше движения:  выкл.")))Calm=!Calm;
        if(Btn(new Rect(456,267,456,50),T("Sound and haptics","Звук и вибрация"))){Save();page=Page.Sound;}
        if(Btn(new Rect(456,398,240,49),T("Data and video","Данные и видео"))){Save();page=Page.Data;}
        if(Btn(new Rect(745,398,167,49),T("Save","Сохранить"),true)){Save();page=Page.Home;}
    }
}
