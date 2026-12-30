using UnityEngine;
using Rift;
public partial class Arena {
    readonly Color[] colors=new Color[6];
    Color ink=>colors[0]; Color panel=>colors[1]; Color cyan=>colors[2]; Color violet=>colors[3]; Color orange=>colors[4]; Color white=>colors[5];
    GUIStyle text,field,title;
    Texture2D plate,plateHot,bar,cross,glow,health,banner,fireArt,fireOn,reloadArt,aimArt,on,pauseArt,stickArt,knob,lockArt,shackle,drops;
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
        left=PlayerPrefs.GetInt("left")==1;haptics.level=Mathf.Clamp(PlayerPrefs.GetInt("haptics",PlayerPrefs.GetInt("buzz",1)==0?0:2),0,3);
        contrast=PlayerPrefs.GetInt("contrast")==1;motion=PlayerPrefs.GetInt("motion",1)==1;
        opacity=PlayerPrefs.GetFloat("opacity",.9f);fx=PlayerPrefs.GetFloat("fx",.65f);
        inset=Mathf.Clamp(PlayerPrefs.GetFloat("inset",0),0,70);
        lift=Mathf.Clamp(PlayerPrefs.GetFloat("lift",6),0,35);
        size=Mathf.Clamp(PlayerPrefs.GetFloat("size",1.08f),.95f,1.22f);
        sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat("sensitivity",1),.4f,2.2f);
        quality=Mathf.Clamp(PlayerPrefs.GetInt("quality",3),0,3);
        Calm=PlayerPrefs.GetInt("calm",SystemCalm()?1:0)==1;
        overhead=PlayerPrefs.GetInt("overhead")==1;KnowBuild();AskVersion(true);
        clips=Recorder.Able&&PlayerPrefs.GetInt("clips",0)==1;
        grade=Mathf.Clamp(PlayerPrefs.GetInt("grade",1),0,config.balance.grades.Length-1);
        host=config.endpoint??"";
        Texture2D Art(string name)=>Resources.Load<Texture2D>("Hud/"+name);
        plate=Art("Plate");plateHot=Art("PlateHot");bar=Art("Bar");cross=Art("Cross");glow=Art("Glow");health=Art("Health");banner=Art("Title");
        fireArt=Art("Fire");fireOn=Art("FireOn");reloadArt=Art("Reload");aimArt=Art("Aim");on=Art("On");pauseArt=Art("Pause");stickArt=Art("Stick");knob=Art("Knob");lockArt=Art("Lock");shackle=Art("Shackle");drops=Art("Drops");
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
        PlayerPrefs.SetInt("overhead",overhead?1:0);PlayerPrefs.SetInt("contrast",contrast?1:0);PlayerPrefs.SetInt("quality",quality);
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
        pads=new TouchLayout(left,inset,lift,size);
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
    // Headings and numbers: a classic serif of the system.
    void Title(Rect r,string s,int size,Color c,bool center=true)=>Write(title,r,s,size,c,center);
    void Write(GUIStyle style,Rect r,string s,int size,Color c,bool center){
        style.fontSize=size;style.normal.textColor=c;
        style.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        GUI.Label(r,s,style);
    }
    // Text right over the picture of the camera needs a shadow on any background.
    void Shade(Rect r,string s,int size,Color c,bool serif=false){
        var dark=ink;dark.a=c.a*.75f;var low=r;low.x+=1.2f;low.y+=1.4f;
        Write(serif?title:text,low,s,size,dark,true);Write(serif?title:text,r,s,size,c,true);
    }
    void Pic(Rect r,Texture2D t,Color c){GUI.color=c;GUI.DrawTexture(r,t);GUI.color=Color.white;}
    // A frame of any size without stretched corners.
    void Nine(Rect r,Texture2D t,float alpha){
        const float edge=.19f;float k=Mathf.Min(15,r.height*.36f);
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
        if(!GUI.Button(r,GUIContent.none,GUIStyle.none))return false;
        Sfx(Fx.Click);return true;
    }
    bool Row(int index,string s,bool hot=false)=>Btn(new Rect(50,149+index*59,330,50),s,hot);
    void Header(string name){
        Label(new Rect(50,50,740,24),"L O S T B Y T E",13,cyan);
        Title(new Rect(48,72,750,56),name,42,white,false);
        Box(new Rect(50,127,150,2),cyan,.8f);
    }
    void Back(){if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД")))ExitGame();}
    void OnGUI(){
        if(text==null){
            text=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,wordWrap=true};
            title=new GUIStyle(text){font=Font.CreateDynamicFontFromOSFont(new[]{"Times New Roman","Georgia"},40)};
            field=new GUIStyle(GUI.skin.textField){fontSize=25,alignment=TextAnchor.MiddleCenter};
        }
        GUI.matrix=Matrix4x4.TRS(origin,Quaternion.identity,Vector3.one*scale);
        Cover();
        if(page!=Page.Game)Box(new Rect(-2000,-1000,5000,3000),ink,page==Page.Lobby||page==Page.Calibration||page==Page.Zone&&walk!=Walk.Move ? .50f:page==Page.Home||page==Page.Gear||page==Page.Paint ? .22f:page==Page.Reward?.30f:.87f);
        if(page==Page.Game){Hud();return;}
        if(duel&&Lost){
            Header(T("Connection failed","Ошибка связи"));
            Label(new Rect(50,140,800,66),T("Check the room code and network, or return to solo play.","Проверь код комнаты и сеть или вернись в одиночный режим."),22,orange);
            if(snap!=null&&net.error!="CLOSED"&&Row(1,T("Reconnect","Подключиться снова"),true)){retries=0;net.Reconnect();}
            if(snap==null&&Row(1,T("Try again","Повторить"),true))net.error=null;
            Back();return;
        }
        if(page!=Page.Intro&&page!=Page.Lobby&&page!=Page.Result&&page!=Page.Reward&&page!=Page.Workshop&&Btn(new Rect(812,40,100,42),ru?"EN":"RU")){ru=!ru;Save();}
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
        case Page.Home:
            Header(config.title);
            if(Row(0,T("Swarm Protocol","Протокол «Рой»"),true))page=Page.Story;
            if(Btn(new Rect(50,208,161,50),T("Fly swarm","Атака мух")))Calibrate(true);
            if(Btn(new Rect(219,208,161,50),T("Training","Тренировка")))Calibrate(false);
            if(Row(2,T("Modes","Режимы")))page=Page.Modes;
            {int done=0;foreach(var d in progress.duties)if(d.paid)done++;bool present=progress.CanGift(Now);
            if(Btn(new Rect(640,330,272,48),present?T("Take the present","Подарок дня"):T("Today:  ","Сегодня:  ")+done+" / "+progress.duties.Count,present))page=Page.Day;}
            if(config.duel&&Btn(new Rect(395,385,230,48),T("Duel","Дуэль")))OpenDuel();
            if(Row(3,T("Arsenal:  ","Арсенал:  ")+Called(weapon))){viewing=weapon;page=Page.Gear;}
            if(Btn(new Rect(50,385,158,48),T("Profile","Профиль")))page=Page.Profile;
            if(Btn(new Rect(215,385,165,48),T("Settings","Настройки")))page=Page.Options;
            if(Btn(new Rect(640,385,272,48),T("Difficulty:  ","Сложность:  ")+Named(Hard)))Grade((grade+1)%config.balance.grades.Length);
            Label(new Rect(480,170,430,22),NextGun(),14,white);Gauge(new Rect(480,193,300,5),NextPart(),cyan);
            Label(new Rect(480,136,430,34),T("LOADOUT    /    ","СНАРЯЖЕНИЕ    /    ")+Called(weapon),19,cyan);break;
        case Page.Story: StoryPage();break;
        case Page.Zone: ZonePage();break;
        case Page.Workshop: WorkshopPage();break;
        case Page.Paint: PaintPage();break;
        case Page.Gear: GearPage();break;
        case Page.Reward: RewardPage();break;
        case Page.Credits: Credits();break;
        case Page.Profile: ProfilePage();break;
        case Page.Modes: ModesPage();break;
        case Page.Day: DayPage();break;
        case Page.Honours: HonoursPage();break;
        case Page.Data: DataPage();break;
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
            if(Row(4,T("Save","Сохранить"),true)){Save();page=Page.Home;}break;
        case Page.Network: NetworkPage();break;
        case Page.Lobby: LobbyPage();break;
        case Page.Pause:
            Header(T("Paused","Пауза"));
            if(duel)Label(new Rect(405,140,475,90),T("The duel clock keeps running","Время дуэли продолжает идти"),20,orange);
            if(Row(0,T("Resume","Продолжить"),true)){
                if(!duel)Calibrate(solo.campaign,true);
                else {resuming=true;StartCalibrated();}
            }
            if(Row(1,T("Leave match","Выйти из матча")))ExitGame();break;
        case Page.Result:
            if(duel){DuelResult();break;}
if(mission!=null)MissionResult();else SoloResult();break;
        }
    }
    void Fact(int i,string name,string value,Color c){
        float x=50+i%3*290,y=196+i/3*78;
        Label(new Rect(x,y,280,22),name,15,cyan);Title(new Rect(x,y+22,280,40),value,30,c,false);
    }
    void SoloResult(){
        bool lost=result<0,far=solo.campaign;
        Header(far?lost?"GAME OVER":T("Victory!","Победа!"):lost?T("Time is up","Время вышло"):T("Training passed","Тренировка пройдена"));
        Label(new Rect(50,134,700,40),far?lost?T("The flies have won this time.","На этот раз победили мухи."):T("All the levels are cleared. Not a single fly is left.","Все уровни пройдены. Не осталось ни одной мухи."):T("Hits needed: ","Нужно попаданий: ")+config.balance.trainingGoal,18,white);
        if(newBest)Title(new Rect(560,134,350,40),T("New record!","Новый рекорд!"),26,orange,false);
        ClipButton();Label(new Rect(50,170,860,22),News(),15,orange);
        Fact(0,T("SCORE","ОЧКИ"),Say(score),white);
        Fact(1,T("BEST RESULT","ЛУЧШИЙ РЕЗУЛЬТАТ"),Say(record),white);
        Fact(2,T("FLIES DESTROYED","УНИЧТОЖЕНО МУХ"),Say(solo.kills),white);
        if(far)Fact(3,T("LEVEL REACHED","ДОСТИГНУТ УРОВЕНЬ"),solo.level+" / "+solo.Levels,white);
        else Fact(3,T("HITS","ПОПАДАНИЯ"),hits+" / "+shots,white);
        Fact(4,T("ACCURACY","ТОЧНОСТЬ"),100*hits/Mathf.Max(shots,1)+"%",white);
        Fact(5,T("BEST STREAK","ЛУЧШАЯ СЕРИЯ"),Say(solo.best),white);
        if(far)Label(new Rect(50,344,860,28),Paid(),16,cyan);
        if(reward>=0){if(Btn(new Rect(50,378,540,56),T("New weapon: ","Новое оружие: ")+config.weapons[reward].title,true))ShowReward();return;}
        if(Btn(new Rect(50,378,270,56),T("Play again","Играть заново"),true)){ClearUnits();Calibrate(solo.campaign);return;}
        if(Btn(new Rect(335,378,250,56),T("Main menu","Главное меню"))){ExitGame();return;}
        if(far)Offer(new Rect(600,378,310,56));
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
        Label(new Rect(50,378,680,30),T("Licence CC BY 4.0. Changed by LostByte: markings, materials, moving parts.","Лицензия CC BY 4.0. Изменено LostByte: надписи, материалы, подвижные части."),15,white);
        if(Btn(new Rect(50,412,230,42),T("Licence text","Текст лицензии")))Application.OpenURL("https://creativecommons.org/licenses/by/4.0/");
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
    // ---------- the screen of a match ----------
    // A round button: the picture has a field around the ring for leaves and dew.
    static Rect Around(TouchLayout.Pad pad){float r=pad.w*.5f*58/46;return new Rect(pad.CX-r,pad.CY-r,r*2,r*2);}
    void Round(TouchLayout.Pad pad,Texture2D art,bool lit=false,Texture2D light=null){
        var r=Around(pad);Pic(r,art,new Color(1,1,1,opacity));
        if(lit)Pic(r,light?light:on,Color.white);
    }
    void Health(string name,int value,int most){
        float part=(float)value/Mathf.Max(1,most);bool low=value*100<=most*config.balance.lowHealth;
        Pic(new Rect(8,8,250,75),health,new Color(1,1,1,Quiet));
        var c=low?orange:part<.55f?cyan:violet;
        if(low)c=Color.Lerp(orange,white,.35f+.35f*Mathf.Sin(Time.time*9));
        Label(new Rect(58,20,120,16),name,11,white);
        Title(new Rect(174,17,66,48),Say(value),value>99?25:28,low?orange:white);
        Gauge(new Rect(58,41,116,11),part,c);
    }
    void SoloHud(){
        Health(T("HEALTH","ЗДОРОВЬЕ"),hp,config.balance.health);
        Pic(new Rect(335,6,290,68),banner,new Color(1,1,1,Quiet));
        Label(new Rect(386,14,62,20),solo.campaign?mission!=null?mission.quest.Extra?mission.quest.Waves?T("WAVE","ВОЛНА"):T("BOSS","БОСС"):T("MISSION","ЗАДАНИЕ"):T("LEVEL","УРОВЕНЬ"):T("TIME","ВРЕМЯ"),10,cyan,true);
        Title(new Rect(386,30,62,30),mission!=null?mission.quest.Extra?mission.quest.Waves?Say(mission.wave):"—":mission.quest.id:solo.campaign?Say("",solo.level,"/10"):Say(Mathf.CeilToInt(seconds)),19,white);
        Title(new Rect(444,14,92,52),Say(score),score>99999?22:27,white);
        int many=solo.Multiplier;
        Label(new Rect(530,14,46,20),T("SERIES","СЕРИЯ"),10,cyan,true);
        Title(new Rect(530,30,46,30),Say("x",many),19,many>1?cyan:white);
        if(solo.campaign){AidHud();if(solo.BonusOpen&&solo.combo>1)Shade(new Rect(22,178,150,20),Say(T("To a medkit ","До аптечки "),Mathf.Min(solo.combo,solo.Streak),Of(solo.Streak)),12,white);}
        if(mission!=null)return;
        if(solo.campaign){
            Gauge(new Rect(400,79,160,6),(float)solo.cleared/solo.Now.flies,cyan);
            Shade(new Rect(380,86,200,18),Say(T("Flies ","Мухи "),solo.cleared,Of(solo.Now.flies)),13,white);
        }else Shade(new Rect(380,77,200,18),Say(T("Hits ","Попадания "),hits,Of(config.balance.trainingGoal)),13,white);
    }
    readonly System.Collections.Generic.Dictionary<int,string> ofs=new System.Collections.Generic.Dictionary<int,string>();
    string Of(int n){if(!ofs.TryGetValue(n,out var s))ofs[n]=s=" / "+n;return s;}
    // The passage between two levels: a gold line opens, the name of the level comes in, the line closes.
    void LevelBanner(){
        float length=shownLevel<0?(float)config.balance.levelPauseSeconds:1.7f,t=Time.time-levelAt;
        if(!solo.campaign||t<0||t>length)return;
        bool passed=shownLevel<0;float turn=length*.46f;bool next=!passed||t>turn;
        float local=passed?next?t-turn:t:t,left=passed&&!next?turn-t:length-t;
        float show=Mathf.SmoothStep(0,1,local*5)*Mathf.SmoothStep(0,1,left*4),wide=Mathf.SmoothStep(0,1,t*3)*Mathf.SmoothStep(0,1,(length-t)*3);
        Pic(new Rect(480-330*wide,136,660*wide,132),bar,new Color(ink.r,ink.g,ink.b,.34f*wide));
        Box(new Rect(480-250*wide,150,500*wide,1.5f),cyan,.9f*wide);Box(new Rect(480-250*wide,252,500*wide,1.5f),cyan,.9f*wide);
        int number=passed&&next?solo.level+1:solo.level;
        var c=next?white:cyan;
        Big(next?Say(T("LEVEL ","УРОВЕНЬ "),number):T("LEVEL CLEARED","УРОВЕНЬ ПРОЙДЕН"),c,(next?.74f:.60f)+.10f*(1-Mathf.SmoothStep(0,1,local*3)),show,186);
        var small=white;small.a=show;
        if(next)Shade(new Rect(280,216,400,28),Say(T("Flies: ","Мух: "),config.balance.levels[Mathf.Clamp(number-1,0,solo.Levels-1)].flies),19,small);
        else if(config.balance.levelHeal>0)Shade(new Rect(280,216,400,28),Say(T("Health +","Здоровье +"),config.balance.levelHeal),19,small);
    }
    // Bars, signs and numbers in the room: a real room has none, so they are only for those who ask for them.
    bool overhead;
    void Points(){
        if(!overhead)return;
        for(int i=0;i<pops.Length;i++){
            var p=pops[i];float t=(Time.time-p.since)/.9f;
            if(p.points==0||t<0||t>=1)continue;
            Vector3 s=view.WorldToScreenPoint(p.at);if(s.z<=0)continue;
            var v=Virtual(s);float jump=1+.55f*Mathf.Exp(-t*14),alpha=Mathf.Clamp01((1-t)*2.6f);
            var c=p.kill?cyan:white;c.a=alpha;int size=Mathf.RoundToInt((p.kill?27:20)*jump);
            Shade(new Rect(v.x-90,v.y-44-46*(1-(1-t)*(1-t)),180,34),Say("+",p.points),size,c,true);
            if(p.kill&&p.many>1){c=white;c.a=alpha;Shade(new Rect(v.x-60,v.y-20-46*(1-(1-t)*(1-t)),120,20),Say("x",p.many),14,c);}
        }
    }
    void Hud(){
        // Touches are read in ControlsInput; on a phone only the drawing pass is needed.
        var now=Event.current.type;
        if(now!=EventType.Repaint&&(Application.isMobilePlatform||now!=EventType.MouseDown&&now!=EventType.MouseUp))return;
        if(!duel&&blind){Blind();Round(pads.pause,pauseArt);if(!Application.isMobilePlatform&&Input.touchCount==0&&Tap(pads.pause))Pause();return;}
        // Bites redden the edges of the screen; weak health makes them pulse.
        float red=hitAt>Time.time?Mathf.Clamp01((hitAt-Time.time)/.35f)*.85f:0;
        if(hp>0&&hp*100<=(duel?snap.maxHp:config.balance.health)*config.balance.lowHealth)red=Mathf.Max(red,.30f+.16f*Mathf.Sin(Time.time*5));
        Drops();
        if(red>0)Pic(new Rect(-origin.x/scale,-origin.y/scale,Screen.width/scale,Screen.height/scale),glow,new Color(.80f,.07f,.04f,red*(.55f+.45f*Effects)));
        if(!duel&&overhead)foreach(var pair in actors){
            var u=pair.Key;if(u.stage==Stage.Spawn||u.hp>=u.full&&u.stage!=Stage.Warn&&u.stage!=Stage.Attack)continue;
            Vector3 p=view.WorldToScreenPoint(pair.Value.transform.position);
            if(p.z<=0)continue;
            var v=Virtual(p);float top=Mathf.Max(96,v.y-240*view.projectionMatrix.m11*(float)u.size*.5f/Mathf.Max(.3f,p.z)-12);
            if(u.hp<u.full)Gauge(new Rect(v.x-24,top,48,5),(float)u.hp/u.full,orange);
            if(u.stage==Stage.Warn||u.stage==Stage.Attack){
                // The shape of the sign tells who attacks, the bar tells when: nothing depends on colour or sound.
                Shade(new Rect(v.x-40,top-36,80,32),threat[Mathf.Clamp(u.mood,0,threat.Length-1)],28,orange,true);
                if(u.stage==Stage.Warn&&u.kind<Mission.Nest)Gauge(new Rect(v.x-22,top-6,44,4),(u.age-u.since)/(float)(solo.Warning(u)*Match.Rate),white);
            }
        }
        if(duel)DuelHud();else SoloHud();
        Round(pads.pause,pauseArt);ClipHud();
        Vector2 c=Virtual(new Vector2(Screen.width*.5f,Screen.height*.5f));
        // The reticle never tells what is under it; it only confirms a hit that has already happened.
        bool hit=Time.time<flashAt;float wide=hit?31:27;
        // Nothing lies over the reticle: during a title there is none.
        if(!Titled)Pic(new Rect(c.x-wide,c.y-wide,wide*2,wide*2),cross,hit?orange:white);
        if(duel)DuelOverlay();else {Points();BiteHud();if(mission!=null&&mission.resting)ClearedHud();else{Arrows();if(mission!=null)MissionHud();else LevelBanner();}}
        if(chargeAt>=0)Gauge(new Rect(c.x-50,c.y+38,100,7),(Time.time-chargeAt)/.65f,cyan);
        var gun=Gun;
        bool empty=ammo<=0&&!Reloading;
        if(Melee){if(Time.time-farAt<1.1f)Shade(new Rect(c.x-190,c.y+46,380,26),T("Too far: come closer","Далеко: подойди ближе"),17,cyan);}
        else if(Reloading){Shade(new Rect(c.x-150,c.y+46,300,24),T("Reloading","Перезарядка"),16,white);Gauge(new Rect(c.x-50,c.y+72,100,6),ReloadPart,cyan);}
        else if(empty)Shade(new Rect(c.x-190,c.y+46,380,26),T("Empty: press reload","Магазин пуст: перезаряди"),dryAt>Time.time?19:16,orange);
        Round(pads.fire,fireArt,held,fireOn);
        if(gun.mode==FireMode.Hold)Shade(new Rect(pads.fire.CX-50,pads.fire.CY+pads.fire.h*.27f,100,20),T("HOLD","УДЕРЖИ"),12,white);
        if(!Melee)Round(pads.aim,aimArt,aim);
        if(!Melee)Round(pads.reload,reloadArt,Reloading||empty&&Mathf.Repeat(Time.time,.7f)<.4f);
        if(!duel&&!feed.Spatial){
            Round(pads.stick,stickArt);
            float r=pads.stick.w*.5f,k=r*.52f;
            Pic(new Rect(pads.stick.CX+stick.x*r*.42f-k,pads.stick.CY+stick.y*r*.42f-k,k*2,k*2),knob,new Color(1,1,1,opacity));
        }
        Magazine(gun);
        // Editor and desktop checks use the mouse for the same pads.
        if(Application.isMobilePlatform||Input.touchCount>0)return;
        if(Tap(pads.pause)){Pause();return;}
        if(Tap(pads.aim)&&!Melee)aim=!aim;
        if(Tap(pads.swap))Next();
        if(Tap(pads.reload))Recharge();
    }
    // A large title in the middle of the screen: the beginning of a mission, a passage between two levels, a cleared room, the way back.
    const float Opening=2.4f;
    bool Titled{get{
        if(duel)return false;float t=Time.time-levelAt;
        if(mission!=null)return mission.resting||mission.Away||sign<=1&&t>=0&&t<=Opening;
        return solo.campaign&&t>=0&&t<=(shownLevel<0?(float)config.balance.levelPauseSeconds:1.7f);
    }}
    // The frames of a fight are quieter than those of the menu: the room and the flies are the picture.
    float Quiet=>opacity*.80f;
    // The name of the weapon and its cartridges; a touch takes the next weapon.
    void Magazine(Emitter gun){
        var r=BoundsOf(pads.swap);bool few=ammo*4<=gun.magazine;
        Nine(r,plate,Quiet);
        for(int i=0;i<3;i++)Box(new Rect(r.x+r.width-13,r.y+12+i*6,3,3),cyan,.8f);
        if(Melee){Label(new Rect(r.x+14,r.y,170,r.height),Called(weapon),15,white);return;}
        Label(new Rect(r.x+14,r.y,96,r.height),gun.title,15,white);
        Title(new Rect(r.x+104,r.y,44,r.height),Say(ammo),23,few?orange:cyan);
        Label(new Rect(r.x+146,r.y+2,46,r.height),Of(gun.magazine),14,white);
    }
    bool Tap(TouchLayout.Pad pad)=>GUI.Button(BoundsOf(pad),GUIContent.none,GUIStyle.none);
}
