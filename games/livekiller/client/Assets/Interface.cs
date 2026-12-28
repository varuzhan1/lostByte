using UnityEngine;
using Rift;
public partial class Arena {
    readonly Color[] colors=new Color[6];
    Color ink=>colors[0]; Color panel=>colors[1]; Color cyan=>colors[2]; Color violet=>colors[3]; Color orange=>colors[4]; Color white=>colors[5];
    GUIStyle text,field;
    float scale,volume,uiVolume,opacity,fx,inset;
    Vector2 origin;
    bool ru,left,haptic,motion,contrast;
    int quality;
    string host="",code="";
    int policyPage;
    bool policyRU;
    readonly System.Collections.Generic.List<string> policyPages=new System.Collections.Generic.List<string>();
    string T(string en,string other)=>ru?other:en;
    void LoadOptions(){
        ru=PlayerPrefs.GetInt("ru",Application.systemLanguage==SystemLanguage.Russian?1:0)==1;
        left=PlayerPrefs.GetInt("left")==1;haptic=PlayerPrefs.GetInt("buzz",1)==1;
        contrast=PlayerPrefs.GetInt("contrast")==1;motion=PlayerPrefs.GetInt("motion",1)==1;
        volume=PlayerPrefs.GetFloat("sound",.7f);uiVolume=PlayerPrefs.GetFloat("ui",.5f);
        opacity=PlayerPrefs.GetFloat("opacity",.9f);fx=PlayerPrefs.GetFloat("fx",.65f);
        inset=Mathf.Clamp(PlayerPrefs.GetFloat("inset",0),0,70);
        lift=Mathf.Clamp(PlayerPrefs.GetFloat("lift",6),0,35);
        size=Mathf.Clamp(PlayerPrefs.GetFloat("size",1.08f),.95f,1.22f);
        sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat("sensitivity",1),.4f,2.2f);
        quality=Mathf.Clamp(PlayerPrefs.GetInt("quality",3),0,3);
        weapon=Mathf.Clamp(PlayerPrefs.GetInt("gun"),0,config.weapons.Length-1);
        consent=PlayerPrefs.GetInt("camera")==1;
        host=config.endpoint??"";
        Apply();
    }
    void Apply(){
        for(int i=0;i<6;i++)ColorUtility.TryParseHtmlString("#"+config.palette[i],out colors[i]);
        if(contrast){colors[2]=Color.yellow;colors[4]=Color.white;}
        ApplyQuality(thermal>=2||Time.unscaledTime<relaxAt?0:quality==3?1:quality);
    }
    void Save(){
        PlayerPrefs.SetInt("ru",ru?1:0);PlayerPrefs.SetInt("left",left?1:0);
        PlayerPrefs.SetInt("buzz",haptic?1:0);PlayerPrefs.SetInt("motion",motion?1:0);
        PlayerPrefs.SetInt("contrast",contrast?1:0);PlayerPrefs.SetInt("quality",quality);
        PlayerPrefs.SetFloat("sound",volume);PlayerPrefs.SetFloat("ui",uiVolume);
        PlayerPrefs.SetFloat("opacity",opacity);PlayerPrefs.SetFloat("fx",fx);
        PlayerPrefs.SetFloat("lift",lift);PlayerPrefs.SetFloat("size",size);
        PlayerPrefs.SetFloat("sensitivity",sensitivity);PlayerPrefs.SetInt("gun",weapon);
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
    void Box(Rect r,Color c,float alpha=1){
        GUI.color=new Color(c.r,c.g,c.b,alpha);GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
    }
    void Label(Rect r,string s,int size,Color c,bool center=false){
        text.fontSize=size;text.normal.textColor=c;
        text.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        GUI.Label(r,s,text);
    }
    bool Btn(Rect r,string s,bool hot=false){
        bool hover=r.Contains(Event.current.mousePosition);
        Box(r,hot?cyan:panel,hover?1:opacity);
        Box(new Rect(r.x,r.y,4,r.height),hot?white:cyan);
        Label(r,s,18,hot?ink:white,true);
        if(page==Page.Game&&(Application.isMobilePlatform||Input.touchCount>0))return false;
        if(!GUI.Button(r,GUIContent.none,GUIStyle.none))return false;
        Sfx(0);return true;
    }
    bool Row(int index,string s,bool hot=false)=>Btn(new Rect(50,149+index*59,330,50),s,hot);
    void Header(string title){
        Box(new Rect(50,44,38,5),cyan);Box(new Rect(91,44,13,5),violet);
        Label(new Rect(50,54,790,30),"LOSTBYTE    /    ARENA     01",15,cyan);
        Label(new Rect(47,80,870,56),title,42,white);
    }
    void Back(){if(Btn(new Rect(745,398,167,49),T("BACK","НАЗАД")))ExitGame();}
    void OnGUI(){
        if(text==null){
            text=new GUIStyle(GUI.skin.label){fontStyle=FontStyle.Bold,wordWrap=true};
            field=new GUIStyle(GUI.skin.textField){fontSize=25,alignment=TextAnchor.MiddleCenter};
        }
        GUI.matrix=Matrix4x4.TRS(origin,Quaternion.identity,Vector3.one*scale);
        if(page!=Page.Game)Box(new Rect(-2000,-1000,5000,3000),ink,page==Page.Lobby||page==Page.Calibration ? .43f:page==Page.Home||page==Page.Gear ? .22f:.87f);
        if(page==Page.Game){Hud();return;}
        if(duel&&net.error!=null){
            Header(T("Connection failed","Ошибка связи"));
            Label(new Rect(50,140,800,66),T("Check the room code and network, or return to solo play.","Проверь код комнаты и сеть или вернись в одиночный режим."),22,orange);
            if(snap!=null&&Row(1,T("Reconnect","Подключиться снова"),true))net.Reconnect();
            if(snap==null&&Row(1,T("Try again","Повторить"),true))net.error=null;
            Back();return;
        }
        if(page!=Page.Intro&&page!=Page.Lobby&&page!=Page.Result&&Btn(new Rect(812,40,100,42),ru?"EN":"RU")){ru=!ru;Save();}
        switch(page){
        case Page.Intro:
            if(launchIcon)GUI.DrawTexture(new Rect(411,55,138,138),launchIcon);
            Label(new Rect(0,193,960,51),"L O S T B Y T E",18+Mathf.RoundToInt(5*Mathf.SmoothStep(0,1,(Time.unscaledTime-boot)*2)),cyan,true);
            Label(new Rect(0,236,960,90),config.title,60,white,true);
            Box(new Rect(310,351,340*Mathf.Clamp01((Time.unscaledTime-boot)/1.25f),4),cyan);break;
        case Page.Safety:
            Header(T("Clear your play area","Подготовь площадку"));
            Label(new Rect(50,135,850,160),T("Play in a clear private space away from roads and stairs. Stay in one spot. Never point the camera at bystanders. Pause if anyone enters or if you feel dizzy.","Выбери свободное место в помещении, вдали от дорог и лестниц. Оставайся на месте. Не направляй камеру на людей. Сделай паузу, если кто-то вошёл или у тебя закружилась голова.")+(config.duel?T(" Use tags on stands with a consenting partner."," Используй метки на подставках с согласия напарника."):""),22,white);
            if(Row(3,T("Area checked","Площадка проверена"),true))page=PlayerPrefs.HasKey("camera")?Page.Home:Page.Permissions;break;
        case Page.Permissions:
            Header(T("Camera access","Доступ к камере"));
            Label(new Rect(50,147,840,120),T("Camera frames stay on this device. During setup for each round you can see your surroundings behind the targets. You can also play without the camera.","Кадры остаются на устройстве. С камерой ты увидишь мишени на фоне реального пространства. Также можно играть без камеры."),22,white);
            if(Row(3,T("Enable for matches","Включать в матчах"),true))CameraChoice(true);
            if(Row(4,T("Play without camera","Играть без камеры")))CameraChoice(false);break;
        case Page.Calibration:
            Header(T("Center your view","Настрой обзор"));
            Label(new Rect(50,135,850,136),!consent||feed.Live?
                T("Hold the phone level. Keep your position and use the center reticle. Switch to swipe controls in Settings.","Держи телефон ровно. Оставайся на месте и используй прицел в центре. В настройках можно включить управление свайпом."):
                T("Waiting for camera access…","Ожидание доступа к камере…"),22,white);
            if((!consent||feed.Live)&&Row(3,T("Ready","Готов"),true))StartCalibrated();
            Back();break;
        case Page.CameraIssue:
            Header(T("Camera unavailable","Камера недоступна"));
            Label(new Rect(50,126,855,75),T("Allow camera access in Settings and retry. Solo modes also work without it.","Разреши доступ к камере в настройках и повтори попытку. В одиночных режимах камера необязательна."),20,white);
            if(Row(1,T("Try again","Повторить"),true))Calibrate(waveChoice,resuming);
            if(!duel&&Row(2,T("Continue without camera","Продолжить без камеры"))){consent=false;StartCalibrated();}
#if UNITY_IOS && !UNITY_EDITOR
            if(Row(3,T("Open Settings","Настройки iOS"))){settingsPending=true;feed.OpenSettings();}
#endif
            Back();break;
        case Page.Home:
            Header(config.title);
            if(Row(0,T("01     Training","01     Тренировка"),true))Calibrate(false);
            if(Row(1,T("02     Drone survival","02     Атака дронов")))Calibrate(true);
            if(config.duel){
                if(Row(2,T("03     Duel","03     Дуэль"))){if(!consent)page=Page.Permissions;else{duel=true;Calibrate(false);}}
            }else if(Row(2,T("Controls","Управление")))page=Page.Controls;
            if(Row(3,config.weapons[weapon].title))page=Page.Gear;
            if(Btn(new Rect(50,385,158,48),T("Profile","Профиль")))page=Page.Profile;
            if(Btn(new Rect(215,385,165,48),T("Settings","Настройки")))page=Page.Options;
            Label(new Rect(480,145,430,38),T("LOADOUT    /    ","СНАРЯЖЕНИЕ    /    ")+config.weapons[weapon].title,19,cyan);break;
        case Page.Gear:
            Header(T("Loadout","Снаряжение"));
            for(int i=0;i<config.weapons.Length;i++)if(Btn(new Rect(50+i%2*168,142+i/2*50,162,44),config.weapons[i].title,i==weapon)){weapon=i;Save();}
            Label(new Rect(50,398,660,49),Handling(config.weapons[weapon]),18,white);Back();break;
        case Page.Credits: Credits();break;
        case Page.Profile:
            Header(T("Guest   /   Local stats","Гость   /   Статистика"));
            Label(new Rect(50,140,650,190),T("Matches   ","Матчи   ")+PlayerPrefs.GetInt("matches")+T("\nScore   ","\nОчки   ")+PlayerPrefs.GetInt("points")+T("\nAccuracy   ","\nТочность   ")+100*PlayerPrefs.GetInt("hits")/Mathf.Max(1,PlayerPrefs.GetInt("shots"))+"%"+T("\nBest training   ","\nРекорд тренировки   ")+PlayerPrefs.GetInt("best0")+T("\nBest survival   ","\nРекорд выживания   ")+PlayerPrefs.GetInt("best1"),26,white);
            if(config.diagnostics&&Row(3,T("Diagnostics","Диагностика"))){if(stats==null)CaptureStats();page=Page.Diagnostics;}
            Back();break;
        case Page.Diagnostics:
            Header(T("Session diagnostics","Диагностика сессии"));
            Label(new Rect(50,139,840,70),Application.version+" ("+config.build+")   /   "+SystemInfo.deviceModel+"\n"+SystemInfo.operatingSystem,21,white);
            Label(new Rect(50,220,840,120),stats,21,cyan);
            if(Row(4,T("Refresh now","Обновить сейчас")))CaptureStats();
            Back();break;
        case Page.Options: Options();break;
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
            if(Row(1,motion?T("Motion","Поворот телефона"):T("Swipe","Свайп")))motion=!motion;
            if(Row(2,T("Haptics","Вибрация")+(haptic?"  +":"  -")))haptic=!haptic;
            sensitivity=Slide(T("Swipe sensitivity","Чувствительность"),sensitivity,0,.4f,2.2f);
            size=Slide(T("Button size","Размер кнопок"),size,1,.95f,1.22f);
            inset=Slide(T("Side margin","Отступ по бокам"),inset,2,0,70);
            lift=Slide(T("Raise buttons","Высота кнопок"),lift,3,0,35);
            opacity=Slide(T("Opacity","Непрозрачность"),opacity,4,.5f);
            if(Row(4,T("Save","Сохранить"),true)){Save();page=Page.Home;}break;
        case Page.Network:
            Header(T("Duel","Дуэль"));
            if(Local){
                Label(new Rect(50,143,400,30),T("Server IPv4","IPv4 сервера"),18,cyan);
                host=GUI.TextField(new Rect(50,177,330,51),host,15,field);
            }
            code=GUI.TextField(new Rect(50,239,330,51),code,6,field);
            Label(new Rect(395,232,488,65),T("6 digits to join • blank to create","6 цифр для входа • пусто для создания"),18,white);
            if(feed.Live&&!net.busy){
                if(Row(3,code==""?T("Create room","Создать комнату"):T("Join room","Войти"),true))net.Join(host.Trim(),code);
            }else Label(new Rect(50,317,600,60),feed.Denied?T("Camera unavailable","Камера недоступна"):net.busy?"LAN ...":T("Waiting for camera","Ожидание камеры"),21,orange);
            Label(new Rect(50,390,650,52),T("Use tags 1 and 2 on stands.","Используй метки 1 и 2 на подставках."),17,white);Back();break;
        case Page.Lobby:
            Header(T("Room   ","Комната   ")+snap.code+"     "+snap.players+"/2");
            Label(new Rect(50,144,850,70),T("Your tag  ","Твоя метка  ")+snap.me+T("    /    Frame the other tag  ","    /    Покажи камере метку  ")+feed.Opponent,23,white);
            Label(new Rect(50,212,840,60),(feed.Calibrated?"OK":"...")+"    /    P"+feed.Opponent+(snap.enemyReady?"  READY":snap.enemyOnline?"  ONLINE":"  ..."),21,cyan);
            if(snap.phase=="COUNTDOWN")Label(new Rect(0,240,960,130),Mathf.CeilToInt(snap.ms*.001f).ToString(),75,white,true);
            else if(net.Online&&feed.Live&&feed.Calibrated&&snap.players==2&&!snap.ready&&Row(3,T("Ready","Готов"),true))net.Send("ready");
            Back();break;
        case Page.Pause:
            Header(T("Paused","Пауза"));
            if(duel)Label(new Rect(405,140,475,90),T("The duel clock keeps running","Время дуэли продолжает идти"),20,orange);
            if(Row(0,T("Resume","Продолжить"),true)){
                if(!duel)Calibrate(solo.survival,true);
                else {resuming=true;StartCalibrated();}
            }
            if(Row(1,T("Leave match","Выйти из матча")))ExitGame();break;
        case Page.Result:
            Header(result>0?T("Victory","Победа"):result<0?T("Defeat","Поражение"):T("Draw","Ничья"));
            if(newBest)Label(new Rect(560,150,350,40),T("New record!","Новый рекорд!"),26,orange);
            Label(new Rect(50,150,680,142),T("Score   ","Очки   ")+score+T("\nHits   ","\nПопадания   ")+hits+" / "+shots+"    "+(100*hits/Mathf.Max(shots,1))+"%"+(duel?T("\nRival   ","\nСоперник   ")+snap.enemyScore:T("\nBest streak   ","\nЛучшая серия   ")+solo.best),26,white);
            if(Row(3,duel&&snap.ready?T("Waiting","Ожидание"):T("Rematch","Ещё раз"),true)){
                if(!duel){ClearUnits();Calibrate(solo.survival);}else if(!snap.ready)net.Send("ready");
            }
            if(Row(4,T("Main menu","Главное меню")))ExitGame();break;
        }
    }
    string Handling(Emitter gun)=>gun.mode==FireMode.Auto?T("Automatic: hold to fire","Автоматический огонь: удерживай"):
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
    void CameraChoice(bool enabledForMatches){
        consent=enabledForMatches;PlayerPrefs.SetInt("camera",consent?1:0);PlayerPrefs.Save();page=Page.Home;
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
        volume=Slide(T("Sound","Звук"),volume,0);uiVolume=Slide(T("Menu","Меню"),uiVolume,1);
        fx=Slide(T("Flashes","Вспышки"),fx,2);
        if(Btn(new Rect(456,398,192,49),T("Camera","Камера"))){Save();page=Page.Permissions;}
        if(Btn(new Rect(745,398,167,49),T("Save","Сохранить"),true)){Save();page=Page.Home;}
    }
    // In a match the pads stay readable but let the scene show through.
    void Pad(TouchLayout.Pad pad,string label,Color c,bool on=false,float ready=1){
        Rect r=BoundsOf(pad);
        Box(r,on?c:ink,on?opacity:opacity*.5f);
        Box(new Rect(r.x,r.y+r.height-4,r.width*Mathf.Clamp01(ready),4),c);
        Label(r,label,17,on?ink:white,true);
    }
    void Meter(float y,string name,int value,float part,Color c){
        Label(new Rect(33,y,150,24),name,15,white);
        Label(new Rect(214,y,64,24),value.ToString(),17,white);
        Box(new Rect(33,y+24,238,5),white,.18f);Box(new Rect(33,y+24,238*Mathf.Clamp01(part),5),c);
    }
    void Hud(){
        // Touches are read in ControlsInput; on a phone only the drawing pass is needed.
        if(Application.isMobilePlatform&&Event.current.type!=EventType.Repaint)return;
        if(hitAt>Time.time)Box(new Rect(-2000,-1000,5000,3000),orange,.16f*Effects);
        if(!duel&&solo.barrier>0){
            float glow=.4f+.4f*Mathf.Clamp01(solo.barrier/50f);
            Box(new Rect(6,0,5,480),cyan,glow);Box(new Rect(949,0,5,480),cyan,glow);
        }
        if(!duel)foreach(var pair in actors){
            var u=pair.Key;if(u.kind==4||u.stage==Stage.Spawn)continue;
            Vector3 p=view.WorldToScreenPoint(pair.Value.transform.position);
            if(p.z<=0)continue;
            var v=Virtual(p);float top=v.y-60*(float)u.size*5.5f/Mathf.Max(3,p.z)-14;
            if(solo.survival){Box(new Rect(v.x-26,top+8,52,5),ink,.7f);Box(new Rect(v.x-26,top+8,52f*u.hp/u.full,5),u.stage==Stage.Shield?violet:cyan);}
            if(u.stage==Stage.Shield)Label(new Rect(v.x-66,top-20,132,24),T("SHIELD","ЩИТ"),15,white,true);
            else if(u.stage==Stage.Warn){Box(new Rect(v.x-14,top-22,28,26),orange);Label(new Rect(v.x-14,top-22,28,26),"!",20,ink,true);}
        }
        Box(new Rect(20,15,264,72),ink,.72f);
        Meter(18,T("HEALTH","ЗДОРОВЬЕ"),hp,hp/100f,hp<=30?orange:cyan);
        Meter(51,T("ENERGY","ЭНЕРГИЯ"),(int)energy,energy/100f,violet);
        Box(new Rect(330,15,300,54),ink,.72f);
        Label(new Rect(330,15,100,54),duel||!solo.survival?Mathf.CeilToInt(seconds)+T(" s"," с"):T("Wave ","Волна ")+solo.wave+"/"+Match.Waves,duel||!solo.survival?24:18,white,true);
        Label(new Rect(430,15,100,54),score+(duel?" : "+snap.enemyScore:""),24,cyan,true);
        Label(new Rect(530,15,100,54),duel?hits+"/"+shots:solo.survival?"x"+Mathf.Clamp(solo.combo,1,5):hits+"/10",20,white,true);
        if(!duel)foreach(var u in solo.units)if(u.kind==4){
            Label(new Rect(330,72,300,22),u.stage==Stage.Shield?T("BOSS   /   SHIELD","БОСС   /   ЩИТ"):u.stage==Stage.Warn?T("BOSS   /   ATTACK!","БОСС   /   АТАКА!"):T("BOSS","БОСС"),15,u.stage==Stage.Warn?orange:white,true);
            Box(new Rect(330,95,300,7),ink,.8f);Box(new Rect(330,95,300f*u.hp/u.full,7),orange);
        }
        Label(new Rect(651,18,201,50),duel?(!net.Online?T("OFFLINE","НЕТ СВЯЗИ"):!feed.Live?T("NO CAMERA","НЕТ КАМЕРЫ"):!feed.Calibrated?T("FIND TAG ","НАЙДИ МЕТКУ ")+feed.Opponent:feed.Visible?T("TAG OK","МЕТКА ЕСТЬ"):"..."):gyro||motion&&feed.Spatial&&feed.Tracking?T("TURN PHONE TO AIM","ЦЕЛЬСЯ ПОВОРОТОМ"):T("SWIPE TO AIM","ЦЕЛЬСЯ СВАЙПОМ"),14,white,true);
        if(Btn(BoundsOf(pads.pause),"II")){Pause();return;}
        Vector2 c=Virtual(new Vector2(Screen.width*.5f,Screen.height*.5f));
        Color ret=Time.time<flashAt?orange:(duel?feed.Locked:Sight()!=null)?cyan:white;
        for(int i=-1;i<=1;i+=2){
            Box(new Rect(c.x+i*15-6,c.y-2,12,4),ink,.6f);Box(new Rect(c.x-2,c.y+i*15-6,4,12),ink,.6f);
            Box(new Rect(c.x+i*15-5,c.y-1,10,2),ret);Box(new Rect(c.x-1,c.y+i*15-5,2,10),ret);
        }
        Box(new Rect(c.x-2,c.y-2,4,4),ret);
        if(chargeAt>=0)Box(new Rect(c.x-50,c.y+36,100*Mathf.Clamp01((Time.time-chargeAt)/.65f),6),cyan);
        if(!duel&&solo.recharge>0)Label(new Rect(c.x-150,c.y+46,300,26),T("Reloading","Перезарядка"),17,cyan,true);
        else if(dryAt>Time.time)Label(new Rect(c.x-150,c.y+46,300,26),T("Not enough energy","Не хватает энергии"),17,orange,true);
        else if(healAt>Time.time)Label(new Rect(c.x-150,c.y+46,300,26),T("Wave cleared: +","Волна пройдена: +")+Match.Heal,17,cyan,true);
        Rect fire=BoundsOf(pads.fire);Box(fire,cyan,held?opacity:opacity*.62f);Box(new Rect(fire.x,fire.y,fire.width,4),white,.8f);
        Label(fire,config.weapons[weapon].mode==FireMode.Hold?T("HOLD","УДЕРЖИ"):T("FIRE","ОГОНЬ"),21,ink,true);
        Pad(pads.aim,T("Aim","Прицел"),cyan,aim);
        Pad(pads.swap,config.weapons[weapon].title,violet);
        if(!duel){
            Pad(pads.center,T("Center","Центр"),cyan);
            Pad(pads.reload,T("Reload","Перезарядка"),violet,false,solo.recharge>0?1-solo.recharge/140f:1);
            if(solo.survival)Pad(pads.shield,T("Shield","Щит"),cyan,solo.barrier>0,solo.barrier>0?solo.barrier/165f:energy/25f);
        }
        // Editor and desktop checks use the mouse for the same pads.
        if(Application.isMobilePlatform||Input.touchCount>0)return;
        if(Tap(pads.aim))aim=!aim;
        if(Tap(pads.swap))Next();
        if(!duel){if(Tap(pads.center))Center();if(Tap(pads.reload))Recharge();if(solo.survival&&Tap(pads.shield))Shield();}
    }
    bool Tap(TouchLayout.Pad pad)=>GUI.Button(BoundsOf(pad),GUIContent.none,GUIStyle.none);
}
