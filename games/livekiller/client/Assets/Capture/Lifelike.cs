#if LK_CAPTURE
// Creatures on the floor of a room, near the camera: Shots.exe -shots FOLDER -lang ru -lifelike [-only 4,8]. Each one twice: in the usual light of the shaders
// and in the light of this room, whose picture is taken here as ARKit takes it on a phone.
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using Rift;
public partial class Arena {
    // The same creatures over one still picture of a real floor, without and with the camera of the phone on them; the third time in a quick turn.
    // -lens FILE [-only 4,9] [-points 499 (of the video along the screen)]
    IEnumerator Lensed(string file){
        var args=Environment.GetCommandLineArgs();int o=Array.IndexOf(args,"-only"),w=Array.IndexOf(args,"-points");var only=o>=0?args[o+1].Split(',').Select(int.Parse).ToArray():new[]{0,4,9};
        var t=new Texture2D(2,2);t.LoadImage(System.IO.File.ReadAllBytes(file));
        OwnAll();quest=modes.quests.First(q=>q.id=="infection");weapon=Emitter.Swatter;StartSolo(true);yield return new WaitForSeconds(2.6f);
        solo=new Mission(quest,tuned,config.balance,null,7,Hard,0);ClearUnits();var floor=new Surface(Place.Floor,new[]{0,-1.35,0},new[]{6.0,0,0},new[]{0,0,6.0});feed.stand=new System.Collections.Generic.List<Surface>{floor};mission.Refit(feed.stand);
        var buffer=new UnityEngine.Rendering.CommandBuffer();buffer.Blit(t,UnityEngine.Rendering.BuiltinRenderTextureType.CameraTarget);view.AddCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque,buffer);
        transform.position=Vector3.zero;Empty();bare=Photo=true;levelAt=-99;dim=.5f;rig.gameObject.SetActive(false);
        typeof(Feed).GetProperty("VideoWide").SetValue(feed,w>=0?float.Parse(args[w+1]):t.width);
        foreach(int b in only)for(int k=0;k<3;k++){
            Empty();filmed=k>0;var at=new Vector3(-.12f,-1.35f,1.75f);Unit u;
            if(b==0){u=new Unit(0,solo.rules){age=300,stage=Stage.Rest,on=floor,x=at.x,y=at.y+.03,z=at.z,hz=1};solo.units.Add(u);}else u=Stand(b,at,215,floor);
            view.fieldOfView=34;for(float s=0;s<1.6f;s+=Time.deltaTime){if(effective<2)ApplyQuality(2);Aim(37,k==2?-2+s*70-112:-2);Lit();DrawUnits();DrawBeasts();if(b>0)u.age++;yield return null;if(k==2&&s>1.58f)break;}
            enabled=false;rig.gameObject.SetActive(false);yield return Picture("n"+b.ToString("00")+new[]{"-before","-after","-turn"}[k]);enabled=true;
        }
        Debug.Log("LENS shown "+RoomLens.Shown);filmed=false;Empty();view.RemoveCommandBuffer(UnityEngine.Rendering.CameraEvent.BeforeForwardOpaque,buffer);bare=Photo=false;rig.gameObject.SetActive(true);ExitGame();
    }
    IEnumerator Lifelike(){
        var args=Environment.GetCommandLineArgs();int o=Array.IndexOf(args,"-only");var only=o>=0?args[o+1].Split(',').Select(int.Parse).ToArray():new[]{0,2,4,6,8,9,11,12};
        OwnAll();quest=modes.quests.First(q=>q.id=="infection");weapon=Emitter.Swatter;StartSolo(true);yield return new WaitForSeconds(2.6f);
        solo=new Mission(quest,tuned,config.balance,null,7,Hard,0);ClearUnits();var planes=Room4("living");Lamps();Physics.SyncTransforms();levelAt=-99;feed.stand=planes;feed.Relief=true;mission.Refit(planes);
        foreach(var l in lamps)l.GetComponent<Light>().intensity*=.62f;Paint.color=new Color(.74f,.75f,.74f);
        transform.position=new Vector3(.9f,.12f,-.9f);mission.Stand(.9,.12,-.9,0);mission.Update(1/60.0);Empty();yield return null;
        var floor=planes[0];float low=(float)floor.y;bare=true;var at=new Vector3(.45f,low,.85f);
        var cube=new RenderTexture(128,128,16,RenderTextureFormat.ARGBHalf){dimension=UnityEngine.Rendering.TextureDimension.Cube,useMipMap=true,autoGenerateMips=true};
        var c=new GameObject("Around").AddComponent<Camera>();c.enabled=false;c.transform.position=at+Vector3.up*.35f;c.nearClipPlane=.02f;rig.gameObject.SetActive(false);c.RenderToCubemap(cube);Destroy(c.gameObject);
        for(int k=0;k<2;k++){
            feed.Around=k==1?cube:null;for(float t=0;t<(k==0?.3f:4.5f);t+=Time.deltaTime){if(effective==0)ApplyQuality(2);Lit();yield return null;}
            Debug.Log("LIGHT shown "+RoomLight.Shown+" way "+RoomLight.Key.ToString("F2")+" sure "+RoomLight.Sure);
            foreach(int b in only){
                Empty();float size=b==0?.13f:(float)config.balance.breeds[b-1].size;bool air=b==11||b==12;float back=b==8?.34f:size*1.9f;
                Unit u;
                if(b==0){u=new Unit(0,solo.rules){age=300,stage=Stage.Rest,on=floor,x=at.x,y=at.y+.03,z=at.z,hz=1};solo.units.Add(u);}else u=Stand(b,at+(air?Vector3.up*.35f:Vector3.zero),205,floor);
                var from=at+new Vector3(.42f*back,(b==12?.75f:.72f)*back,-back);transform.position=from;var look=at+Vector3.up*(air?.33f:size*.08f)-from;
                Aim(-Mathf.Atan2(look.y,new Vector2(look.x,look.z).magnitude)*Mathf.Rad2Deg,Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg);
                for(float t=0;t<1.2f;t+=Time.deltaTime){if(effective==0)ApplyQuality(2);Lit();DrawUnits();DrawBeasts();if(b>0)u.age++;yield return null;}
                enabled=false;rig.gameObject.SetActive(false);yield return Picture("l"+b.ToString("00")+(k==0?"-usual":"-room"));enabled=true;
            }
        }
        feed.Around=null;Empty();bare=false;Unbuild();rig.gameObject.SetActive(true);ExitGame();transform.position=Vector3.zero;
    }
}
#endif
