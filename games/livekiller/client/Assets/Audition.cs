using UnityEngine;
using Cue=EquipmentSound.Cue;

// Sound settings for everyone, and a page for listening to every sound of every model. The second one exists only with diagnostics.
public partial class Arena {
    HapticFeedbackController haptics=new HapticFeedbackController();
    int tried,compared=-1,burst;
    float burstAt,orbit=-1,compareAt=-1;
    void Feel(Haptic kind)=>haptics.Play(kind);
    string Strength=>haptics.level==0?T("Off","Выкл."):haptics.level==1?T("Low","Слабая"):haptics.level==2?T("Medium","Средняя"):T("High","Сильная");
    static readonly string[,] rooms={{"Neutral","Нейтрально"},{"Small room","Малая комната"},{"Large room","Большой зал"},{"Open space","Открытое место"}};
    string Room=>rooms[(int)SoundSettings.space,ru?1:0];
    void NextRoom()=>SoundSettings.space=(Chamber)(((int)SoundSettings.space+1)%4);
    static readonly string[,] buses={{"Master","Общая громкость"},{"My weapon","Моё оружие"},{"Rival's weapon","Оружие соперника"},{"Hall","Фон зала"},{"Menu","Меню"},{"Flies","Мухи"},{"Signals","Сигналы"},{"Victory","Победа"},{"Defeat","Поражение"}};
    void SoundPage(){
        Header(T("Sound and haptics","Звук и вибрация"));
        for(int i=0;i<SoundSettings.Buses;i++){
            float x=i<5?50:505,y=140+(i<5?i:i-5)*44;
            Label(new Rect(x,y,190,38),buses[i,ru?1:0],16,white);
            SoundSettings.Set((Bus)i,GUI.HorizontalSlider(new Rect(x+195,y+12,205,26),SoundSettings.Get((Bus)i),0,1));
        }
        if(Btn(new Rect(505,322,405,44),T("Vibration:  ","Вибрация:  ")+Strength)){haptics.level=(haptics.level+1)%4;Feel(Haptic.Heavy);}
        if(Btn(new Rect(50,366,405,44),T("Room:  ","Помещение:  ")+Room))NextRoom();
        if(Btn(new Rect(50,418,405,38),T("Heartbeat at low health:  ","Сердцебиение при ранении:  ")+(heart?T("On","Вкл."):T("Off","Выкл.")))){heart=!heart;PlayerPrefs.SetInt("heart",heart?1:0);if(heart)Sfx(Fx.Beat);}
        if(Btn(new Rect(505,374,225,44),SoundSettings.mute?T("Sound is off","Звук выключен"):T("Mute","Без звука"),SoundSettings.mute))SoundSettings.mute=!SoundSettings.mute;
        if(Btn(new Rect(505,418,225,38),T("Try a bite","Проверить укус")))Feel(Haptic.Bite);
        int motor=HapticFeedbackController.State;
        Label(new Rect(745,370,190,44),haptics.level==0?T("Vibration is off","Вибрация выключена"):motor==0?T("No vibration motor","Мотора вибрации нет"):motor==4?T("Simple buzz","Простой сигнал"):motor==1?"":T("Motor is ready","Мотор готов"),14,cyan);
        if(Btn(new Rect(745,418,167,38),T("Save","Сохранить"),true)){Save();page=Page.Options;}
    }
    void AuditionPage(){
        Header(T("Audio preview","Прослушивание"));
        for(int i=0;i<config.weapons.Length;i++)
            if(Btn(new Rect(50+i%2*142,136+i/2*36,136,32),Called(i),i==tried)){if(i!=tried)compared=tried;tried=i;sound.Prepare(i);}
        Label(new Rect(50,350,290,24),(tried==Rift.Emitter.Swatter?T("Made by the game","Создано игрой"):sound.Recorded(tried)?T("Recorded shots","Записанные выстрелы"):T("Loading…","Загрузка…"))+"    "+sound.Voices+"/"+AudioSourcePool.Size,14,cyan);
        const float a=350,w=135,h=37;
        for(int k=0;k<3;k++)if(Btn(new Rect(a+k*142,136,w,h),T("Shot ","Выстрел ")+(k+1)))sound.Take(tried,k);
        if(Btn(new Rect(a+3*142,136,w,h),T("Series","Серия"))){burst=6;burstAt=0;}
        var cues=new[]{Cue.Reload,Cue.Complete,Cue.Empty,Cue.Equip,Cue.Unequip,Cue.Switch,Cue.Inspect,Cue.Mechanical,Cue.Material};
        for(int k=0;k<cues.Length;k++)if(Btn(new Rect(a+k%4*142,178+k/4*42,w,h),CueName(cues[k]))){if(cues[k]==Cue.Reload)sound.player.Reload(tried);else sound.player.Play(tried,cues[k]);}
        if(Btn(new Rect(a,308,277,h),T("Room:  ","Помещение:  ")+Room))NextRoom();
        if(Btn(new Rect(a+284,308,277,h),T("Rival walks around","Соперник вокруг тебя"),orbit>=0))orbit=orbit>=0?-1:0;
        if(compared>=0&&Btn(new Rect(a,350,561,h),T("Compare:  ","Сравнить:  ")+Called(compared)+"  /  "+Called(tried))){sound.Take(compared,0);compareAt=Time.unscaledTime+1.5f;}
        if(Btn(new Rect(745,406,167,42),T("BACK","НАЗАД"))){orbit=-1;burst=0;page=Page.Profile;}
    }
    string CueName(Cue c)=>c==Cue.Reload?T("Reload","Перезарядка"):c==Cue.Complete?T("Loaded","Готово"):c==Cue.Empty?T("Empty","Пусто"):c==Cue.Equip?T("Equip","Достать"):c==Cue.Unequip?T("Unequip","Убрать"):c==Cue.Switch?T("Switch","Смена"):c==Cue.Inspect?T("Inspect","Осмотр"):c==Cue.Mechanical?T("Action","Механизм"):T("Material","Материал");
    void Audition(){
        if(page!=Page.Audition)return;
        float now=Time.unscaledTime;
        if(burst>0&&now>=burstAt){burst--;burstAt=now+Mathf.Max(.09f,config.weapons[tried].cooldown/120f);sound.player.Fire(tried);}
        if(compareAt>0&&now>=compareAt){compareAt=-1;sound.Take(tried,0);}
        if(orbit>=0&&now>=orbit){
            orbit=now+.55f;float angle=now*1.1f;
            sound.opponent.Fire(tried,new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*6,Mathf.Cos(angle)<-.4f);
        }
    }
}
