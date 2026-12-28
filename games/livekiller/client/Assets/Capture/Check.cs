#if LK_PREVIEW
// Checks in the real engine, only in the preview: LiveKillerPreview.exe -check FOLDER SECONDS
// Pictures of every action of every model, the edge of the hands on different backgrounds, frame times and memory.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using Rift;
public partial class Arena {
    IEnumerator Check(string folder,float seconds){
        Directory.CreateDirectory(folder);SoundSettings.mute=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=60;
        yield return new WaitForSeconds(2);
        Texture2D shot=null;
        // Hidden desktop windows can have an entirely black swap chain. Render both real
        // camera passes to a shared target. No IMGUI or store screenshots in this test.
        IEnumerator Grab(string name){
            yield return new WaitForEndOfFrame();
            if(!shot)shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            var arms=rig.GetComponentInParent<Camera>();
            var prior=RenderTexture.active;
            var target=RenderTexture.GetTemporary(shot.width,shot.height,24);
            try{
                view.targetTexture=target;
                arms.targetTexture=target;
                view.Render();
                if(arms.enabled)arms.Render();
                RenderTexture.active=target;
                shot.ReadPixels(new Rect(0,0,shot.width,shot.height),0,0);
                shot.Apply();
            }finally{
                view.targetTexture=null;arms.targetTexture=null;
                RenderTexture.active=prior;RenderTexture.ReleaseTemporary(target);
            }
            if(name!=null)File.WriteAllBytes(Path.Combine(folder,name+".png"),shot.EncodeToPNG());
        }
        var grounds=new[]{new Color(.93f,.93f,.90f),new Color(.03f,.03f,.04f),new Color(.20f,.62f,.28f)};
        foreach(var q in story.quests)if(!progress.Has(story,Story.Gun(q.unlock)))progress.medals.Add(new Medal{id=q.id,stars=1});      // in memory only
        weapon=0;StartSolo(false);
        for(int i=0;i<config.weapons.Length;i++){
            StartSolo(false);if(i>0)Next();      // a fresh minute for every model
            yield return new WaitForSeconds(.1f);if(i>0)yield return Grab($"W{i+1:00}-1switch");
            while(!rig.Shows(i)||rig.Inspecting)yield return null;
            yield return new WaitForSeconds(.7f);
            // The hands must cut out exactly the same shape on any background: no black box, no dark edge.
            ClearUnits();enabled=false;hall.gameObject.SetActive(false);Color32[] first=null;Color32 firstGround=default;int wrong=0,open=0;
            Time.timeScale=0;
            foreach(var g in grounds){
                view.backgroundColor=g;yield return null;yield return Grab(null);var p=shot.GetPixels32();Color32 c=p[p.Length-1-shot.width/2];
                if(first==null){first=p;firstGround=c;}
                else for(int k=0;k<p.Length;k++){bool a=Same(first[k],firstGround),b=Same(p[k],c);if(a)open++;if(a!=b)wrong++;}
                if(i==5)File.WriteAllBytes(Path.Combine(folder,"ground"+Array.IndexOf(grounds,g)+".png"),shot.EncodeToPNG());
            }
            if(open==first.Length*2||open==0)throw new Exception("Missing silhouette "+i);
            if(i==6){
                yield return Grab("Dune");
                var fly=Forge.Insect(0);
                fly.transform.position=view.transform.TransformPoint(new Vector3(0,0,4));
                fly.transform.rotation=view.transform.rotation;
                fly.GetComponent<Fly>().Wake(0);
                foreach(var bg in new[]{Color.white,Color.black,new Color(.8f,.93f,1),new Color(.11f,.07f,.04f),Color.gray}){
                    view.backgroundColor=bg;
                    yield return Grab("fly-"+ColorUtility.ToHtmlStringRGB(bg));
                }
                Destroy(fly);
            }
            // Exercise AR-like asymmetric projection and motion with the pose frozen.
            var pose=view.transform;
            var savedPos=pose.position;var savedRot=pose.rotation;
            var savedProjection=view.projectionMatrix;
            var pass=rig.GetComponentInParent<Camera>();
            if(pass==view||pass.clearFlags!=CameraClearFlags.Depth||(pass.cullingMask&view.cullingMask)!=0)
                throw new Exception("First person pass");
            foreach(var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(skin.quality!=SkinQuality.Bone4||(pass.cullingMask&(1<<skin.gameObject.layer))==0)
                    throw new Exception("Skin settings "+skin.name);
            var anchor=pass.WorldToViewportPoint(rig.muzzle.position);
            for(int step=0;step<=12;step++){
                pose.SetPositionAndRotation(Vector3.right*step,Quaternion.Euler(step*30,step*60,step*90));
                var lens=savedProjection;lens.m02=.21f;lens.m12=-.13f;view.projectionMatrix=lens;
                if((pass.WorldToViewportPoint(rig.muzzle.position)-anchor).sqrMagnitude>1e-8f ||
                   (view.WorldToViewportPoint(rig.ShotOrigin(view))-anchor).sqrMagnitude>1e-6f)
                    throw new Exception("Viewmodel drift "+i);
            }
            pose.SetPositionAndRotation(savedPos,savedRot);view.ResetProjectionMatrix();
            Time.timeScale=1;enabled=true;hall.gameObject.SetActive(true);
            Debug.Log($"CHECK W{i+1:00} background: {wrong} of {open} open pixels differ");
            readyAt=0;Trigger();yield return new WaitForSeconds(.05f);yield return Grab($"W{i+1:00}-2fire");yield return new WaitForSeconds(.9f);
            rig.Dry();yield return new WaitForSeconds(.1f);yield return Grab($"W{i+1:00}-3empty");yield return new WaitForSeconds(.5f);
            solo.rounds[i]=0;Recharge();yield return new WaitForSeconds(.35f);yield return Grab($"W{i+1:00}-4reload");yield return new WaitForSeconds(.35f);yield return Grab($"W{i+1:00}-5reload");yield return new WaitForSeconds(.9f);
            rig.Inspect();yield return new WaitForSeconds(1.2f);yield return Grab($"W{i+1:00}-6inspect");
            aim=true;yield return new WaitForSeconds(.6f);yield return Grab($"W{i+1:00}-7aim");aim=false;yield return new WaitForSeconds(.4f);
        }
        if(shot)Destroy(shot);shot=null;
        // A long game without a limit of frames: shots, reloads and switches all the time.
        var garbage=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame");var used=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Total Used Memory");
        for(int pass=0;pass<2;pass++){
            Application.targetFrameRate=pass==0?-1:60;float length=pass==0?Mathf.Min(30,seconds):seconds,began=Time.realtimeSinceStartup,next=began,change=began;var times=new List<float>(200000);double alloc=0;long start=0;
            StartSolo(true);yield return new WaitForSeconds(2);GC.Collect();yield return null;start=used.LastValue;began=Time.realtimeSinceStartup;
            while(Time.realtimeSinceStartup-began<length){
                yield return null;times.Add(Time.unscaledDeltaTime);alloc+=garbage.LastValue;
                if(page==Page.Result||page==Page.Pause)StartSolo(true);
                var target=solo.units.FirstOrDefault(u=>u.stage!=Stage.Down&&u.stage!=Stage.Spawn);
                if(target!=null){yaw=Mathf.Atan2((float)target.x,(float)target.z)*Mathf.Rad2Deg;tilt=-Mathf.Atan2((float)target.y,new Vector2((float)target.x,(float)target.z).magnitude)*Mathf.Rad2Deg;}
                if(ammo==0)Recharge();else if(Time.realtimeSinceStartup>next){next=Time.realtimeSinceStartup+.12f;Trigger();}
                if(Time.realtimeSinceStartup-change>6){change=Time.realtimeSinceStartup;Next();}
            }
            GC.Collect();yield return null;yield return null;times.Sort();
            Debug.Log($"CHECK pass {(pass==0?"unlimited":"60 FPS")}: {length:F0} s, average {times.Count/times.Sum():F0} FPS, median {times[times.Count/2]*1000:F1} ms, 99% {times[times.Count*99/100]*1000:F1} ms, worst {times[times.Count-1]*1000:F0} ms, garbage {alloc/times.Count:F0} B per frame, memory {start/1048576.0:F0} -> {used.LastValue/1048576.0:F0} MB, voices up to {AudioSourcePool.Size}");
        }
        garbage.Dispose();used.Dispose();Debug.Log("CHECK DONE");Application.Quit();
    }
    static bool Same(Color32 a,Color32 b)=>Math.Abs(a.r-b.r)<3&&Math.Abs(a.g-b.g)<3&&Math.Abs(a.b-b.b)<3;
}
#endif
