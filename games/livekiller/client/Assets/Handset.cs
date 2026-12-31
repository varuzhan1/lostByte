using UnityEngine;
using Rift;

public partial class Arena {
    float sensitivity,size,lift,calibrationStart,lastLive,sampleAt,adaptAt,relaxAt;
    bool waveChoice,resuming,settingsPending;
    int lookFinger=-1,fireFinger=-1,stickFinger=-1,aimFinger=-1,effective=-1,thermal,slow;
    ScreenOrientation orientation;
    TouchLayout pads;
    string stats;
    bool Local=>config.environment=="local";
    float Effects=>effective==0?fx*.6f:fx;
    void Calibrate(bool waves,bool resume=false){
        if(Stale&&!resume){page=Page.Renewal;return;}
        waveChoice=waves;resuming=resume;settingsPending=false;
        page=Page.Calibration;calibrationStart=Time.unscaledTime;scan.Unsee();steadyAt=-1;AudioListener.pause=false;
        feed.AllowSpatial=!duel;
        feed.StartFeed();
        if(motion&&!duel&&SystemInfo.supportsGyroscope&&!feed.Spatial)Input.gyro.enabled=true;
        if(!resume&&!hunting)ClipStart();      // before the battle: the question of iOS does not interrupt it
    }
    void StartCalibrated(){
        HapticFeedbackController.Prepare();
        lastLive=Time.unscaledTime;
        if(resuming){
            resuming=false;Center();learnAt=0;page=Page.Game;blind=false;lostAt=seenAt=-1;if(!duel)solo.Settle();Screen.sleepTimeout=SleepTimeout.NeverSleep;
        }else if(duel)page=Page.Network;
        else if(hunting){net.Send("calibrate",weapon,0,nick);page=Page.Lobby;}
        else StartSolo(waveChoice);
    }
    void CameraProblem(){
        feed.StopFeed();Rest();page=Page.CameraIssue;
    }
    void Rest(){
        if(SystemInfo.supportsGyroscope)Input.gyro.enabled=false;
        Screen.sleepTimeout=SleepTimeout.SystemSetting;
        gyro=false;held=false;chargeAt=-1;fireFinger=lookFinger=stickFinger=aimFinger=-1;stick=Vector2.zero;CancelInvoke(nameof(Echo));
        if(solo!=null)solo.charge=-1;
    }
    void OnDestroy(){
        Time.timeScale=1;AudioListener.pause=false;
        Application.lowMemory-=LowMemory;if(rig)rig.ReleaseView();buzz.Release();
        Rest();
    }
    void CaptureStats(){
        if(!config.diagnostics)return;
        stats=string.Format("{0:F1} FPS     {1:F1} ms     {2} MB (managed)\nCamera   {3}     AR   {4}\nCV   {5}     Backend   {6}     Thermal   {7}/3",
            1f/Mathf.Max(.0001f,average),average*1000,System.GC.GetTotalMemory(false)/1048576,
            feed.Live?"ON":"OFF",feed.Spatial?(feed.Tracking?"TRACKING":"LIMITED"):"OFF",
            feed.Opponent==0?"OFF":feed.Visible?"TAG":"SCAN",net.Online?"ONLINE":"OFFLINE",thermal)+"\n"+T("Voices   ","Голоса   ")+sound.Voices+"/"+AudioSourcePool.Size;
    }
    void LowMemory(){
        relaxAt=Time.unscaledTime+60;
        ApplyQuality(0);
        foreach(var stack in pool)if(stack!=null)while(stack.Count>0)Destroy(stack.Pop());
        Forge.Cool();
        if(page!=Page.Game)Resources.UnloadUnusedAssets();
    }
    void ApplyQuality(int level){
        if(effective==level)return;
        effective=level;
        Application.targetFrameRate=level==0?30:60;
        QualitySettings.vSyncCount=0;QualitySettings.antiAliasing=level==2?4:level==1?2:0;
        // The quality preset of iPhone showed the plainest models from 1.3 m on. Now the detail is the same as on a computer and drops only with heat or slow frames.
        QualitySettings.lodBias=level==2?1.3f:level==1?1:.45f;
        feed.ease=level==0;
        feed.scanRate=level==0?6:level==1?9:12;
    }
    void Adapt(){
        if(page==Page.Game&&orientation!=Screen.orientation){orientation=Screen.orientation;if(!feed.Spatial)Center();}
        if(Time.unscaledTime<adaptAt)return;
        adaptAt=Time.unscaledTime+2;thermal=feed.Thermal;
        if(thermal>=2){relaxAt=Time.unscaledTime+20;ApplyQuality(0);return;}
        if(Time.unscaledTime<relaxAt)return;
        if(quality!=3){ApplyQuality(quality);return;}
        if(page!=Page.Game)return;
        if(SystemInfo.batteryLevel>=0&&SystemInfo.batteryLevel<.15f&&SystemInfo.batteryStatus==BatteryStatus.Discharging){
            ApplyQuality(0);return;
        }
        if(effective==0){ApplyQuality(1);slow=0;return;}
        slow=average>.024f?slow+1:0;
        if(slow>=2){ApplyQuality(0);relaxAt=Time.unscaledTime+25;slow=0;}
        else if(thermal==1&&effective>1)ApplyQuality(1);
    }
    void Swipe(Vector2 delta){
        yaw+=delta.x*.12f*sensitivity;
        tilt=Mathf.Clamp(tilt-delta.y*.12f*sensitivity,-62,62);
    }
    void Recharge(){if(Melee)return;if(Early)return;if(duel?DuelReload():solo.Reload()){sound.player.Reload(weapon);Tell("reload");}}
    // A short touch of the aim switches it, a long one keeps it only while the thumb is there.
    float aimAt;bool aimHeld;
    float stickTap;
    // Without ARKit a stick turns the view. Then the lower corner belongs to it and the buttons keep their older places.
#if LK_CAPTURE
    bool thumbs=true;      // pictures show the screen of an iPhone, which has ARKit
    bool Tilted=>!duel&&!feed.Spatial&&!thumbs;
#else
    bool Tilted=>!duel&&!feed.Spatial;
#endif
    void Push(Vector2 p){
        var d=new Vector2(p.x-pads.stick.CX,p.y-pads.stick.CY)/(pads.stick.look*.5f);float far=d.magnitude;
        stick=far<.10f?Vector2.zero:d/far*Mathf.Min(1,(far-.10f)/.72f);      // y grows downwards, as the tilt of the camera
    }
    bool ControlsInput(){
        bool fire=false;
        for(int i=0;i<Input.touchCount;i++){
            Touch t=Input.GetTouch(i);
            Vector2 p=Virtual(t.position);
            int id=t.fingerId;
            if(t.phase==TouchPhase.Canceled||t.phase==TouchPhase.Ended){
                if(id==lookFinger)lookFinger=-1;
                if(id==stickFinger){stickFinger=-1;stick=Vector2.zero;}
                if(id==aimFinger){aimFinger=-1;if(aim&&aimHeld&&Time.unscaledTime-aimAt>.35f)aim=false;}
                if(id==fireFinger){
                    fireFinger=-1;
                    if(t.phase==TouchPhase.Canceled){held=false;chargeAt=-1;}
                }
                continue;
            }
            if(t.phase==TouchPhase.Began){
                if(pads.pause.Hit(p.x,p.y)){Push(Key.Pause);Pause();return false;}
                if(Pressed(p)){if(page!=Page.Game)return false;continue;}
                if(blind)continue;
                if(pads.fire.Hit(p.x,p.y)){if(fireFinger<0)fireFinger=id;}
                else if(pads.aim.Hit(p.x,p.y)){if(!Melee&&aimFinger<0){Push(Key.Aim);aim=!aim;aimHeld=aim;aimAt=Time.unscaledTime;aimFinger=id;}}
                else if(Tilted&&pads.stick.Hit(p.x,p.y)){
                    // Two quick taps bring the view back to the middle.
                    if(stickFinger<0){if(Time.unscaledTime-stickTap<.3f){int pressed=fireFinger;Center();fireFinger=pressed;}stickTap=Time.unscaledTime;stickFinger=id;}
                }
                else if(pads.swap.Hit(p.x,p.y)){Push(Key.Ammo);Next();}
                else if(pads.change.Hit(p.x,p.y)){Push(Key.Change);Next();}
                else if(pads.reload.Hit(p.x,p.y)){Push(Key.Reload);Recharge();}
                else if(!duel&&lookFinger<0)lookFinger=id;
            }
            if(id==fireFinger)fire=true;
            if(id==stickFinger)Push(p);
            if(id==lookFinger&&!gyro&&!feed.Spatial)Swipe(t.deltaPosition/scale);
        }
        if(Input.touchCount==0)aimFinger=-1;
        if(Input.touchCount==0&&stickFinger>=0){stickFinger=-1;stick=Vector2.zero;}
        if(Input.touchCount==0&&fireFinger>=0){fireFinger=-1;held=false;chargeAt=-1;}
        if(Application.isMobilePlatform||Input.touchCount>0)return fire;
        Vector2 mouse=Virtual(Input.mousePosition);
        if(!duel&&Input.GetMouseButton(0)&&pads.stick.Hit(mouse.x,mouse.y))Push(mouse);else stick=Vector2.zero;
        return Input.GetKey(KeyCode.Space)||Input.GetMouseButton(0)&&pads.fire.Hit(mouse.x,mouse.y);
    }
}
