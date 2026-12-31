using System.Collections.Generic;
using UnityEngine;
using Rift;

// Between the missions: the biological warning before a chapter, and the page of a species that has just been opened.
public partial class Arena {
    int alert;                             // which warning, from 0; the last one belongs to the end of the campaign
    System.Action afterAlert;
    float alertAt,foundAt;
    readonly List<Card> fresh=new List<Card>();      // species that wait for their page
    Bestiary Zoology(){if(zoo==null)zoo=JsonUtility.FromJson<Bestiary>(Resources.Load<TextAsset>("Bestiary").text);return zoo;}
    void Warn(int n,System.Action then){alert=n;afterAlert=then;alertAt=Time.unscaledTime;page=Page.Alert;Sfx(Fx.Warn);Feel(Haptic.Stage);}
    // Once before the first game of a chapter.
    bool Warns(Quest q){
        if(q.Extra||q.number!=1||progress.Stars(q.id)>0||progress.Count("told:"+q.chapter)>0||story.alertsRu==null||q.chapter>=story.alertsRu.Length)return false;
        progress.Told(q.chapter);Keep();Warn(q.chapter-1,()=>Calibrate(true));return true;
    }
    // After a victory: new species first, the end of the story, then the result.
    void Aftermath(){
        fresh.Clear();if(duel||mission==null||income==null||result<=0)return;
        foreach(string id in income.opened)foreach(var c in Zoology().cards)if(c.id==id)fresh.Add(c);
        if(quest.last&&income.first>0)Warn(story.chaptersRu.Length,Reveal);else Reveal();
    }
    void Reveal(){
        if(fresh.Count==0){page=Page.Result;shownAt=0;return;}
        var c=fresh[0];fresh.RemoveAt(0);var r=At(55,150,800,660);cageAt=r;Uncage();page=Page.Found;Choose(c);foundAt=Time.unscaledTime;Sfx(Fx.Unlock);Feel(Haptic.Event);
    }
    const float ShapeSeconds=1.1f;         // first only its dark shape is seen
    bool Shape=>!Calm&&Time.unscaledTime-foundAt<ShapeSeconds;
    // Lines from the upper edge: a text that is still being written does not move.
    void Tell(Rect r,string s,int size,Color c){text.fontSize=size;text.normal.textColor=c;text.alignment=TextAnchor.UpperLeft;GUI.Label(r,s,text);}
    void AlertPage(){
        float t=Calm?99:Time.unscaledTime-alertAt;bool end=alert>=story.chaptersRu.Length;int chapter=Mathf.Min(alert,story.chaptersRu.Length-1);
        Box(Whole,night);var art=At(1010,0,662,941);art=new Rect(art.x,Whole.y,Whole.x+Whole.width-art.x,Whole.height);Fill(art,MenuArt.Mission(end?story.quests.Length-1:chapter*5),new Color(.62f,.66f,.62f,Ease(t*1.4f)));
        float Px(float x)=>Mathf.Round(x*scale)/scale;for(int i=0;i<28;i++){float from=Px(art.x+i*art.width*.016f),to=Px(art.x+(i+1)*art.width*.016f);Box(new Rect(from,art.y,to-from,art.height),night,1-i/28f);}
        var red=end?HudTheme.Highlight:HudTheme.Critical;float blink=Calm||end?1:.72f+.28f*Mathf.Sin(t*5);var c=red;c.a=blink;
        Box(At(60,92,8,96),red,blink);Sign(At(92,96,88,88),"Bio",c);
        Say(At(200,84,900,60),end?T("THE THREAT IS OVER","УГРОЗА УСТРАНЕНА"):T("BIOLOGICAL WARNING","БИОЛОГИЧЕСКАЯ УГРОЗА"),50,red,false,true);
        Say(At(200,142,900,44),end?T("Swarm Protocol closed","Протокол «Рой» закрыт"):T("Emergency message. Threat level ","Экстренное сообщение. Уровень опасности ")+(alert+1)+" / "+story.chaptersRu.Length,27,HudTheme.Second,false);
        if(!end){Say(At(60,248,920,46),T("CHAPTER ","ГЛАВА ")+(alert+1),34,HudTheme.Highlight,false);Say(At(60,290,940,96),ChapterName(alert+1).ToUpperInvariant(),76,white,false,true);}
        else Say(At(60,270,940,96),T("THE ROOM IS CLEAN","КОМНАТА ЧИСТА"),70,white,false,true);
        // The words come one after another; a tap shows all of them.
        string all=(ru?story.alertsRu:story.alertsEn)[alert];int n=Mathf.Clamp(Mathf.FloorToInt((t-.35f)*62),0,all.Length);
        Tell(At(60,424,920,300),all.Substring(0,n),Pt(35),white);
        if(!end)for(int i=0;i<story.chaptersRu.Length;i++)Box(At(60+i*76,742,64,8),i<=alert?red:panel,1);
        if(Tile(At(60,790,520,108),end?T("Continue","Продолжить"):T("Accept","Принять"),46,true)){var go=afterAlert;afterAlert=null;if(go!=null)go();return;}
        if(n<all.Length&&GUI.Button(Whole,GUIContent.none,GUIStyle.none))alertAt=Time.unscaledTime-60;
    }
    void FoundPage(){
        var c=zoo.cards[card];float t=Calm?99:Time.unscaledTime-foundAt,show=Ease((t-ShapeSeconds)*2.4f);fights=t>4.2f&&Mathf.Repeat(t-4.2f,9)<5.4f;
        Box(Whole,night);
        Say(At(60,46,1100,70),T("NEW SPECIES","НОВЫЙ ВИД"),54,HudTheme.Highlight,false,true);int open=0;foreach(var o in zoo.cards)if(progress.Opened(o.id))open++;
        Say(At(1180,54,437,56),T("Opened  ","Открыто  ")+open+" / "+zoo.cards.Length,32,HudTheme.Second);
        Nine(new Rect(cageAt.x-3,cageAt.y-3,cageAt.width+6,cageAt.height+6),plate,1);
#if UNITY_5_3_OR_NEWER
        if(cage&&beastShown)GUI.DrawTexture(cageAt,cage,ScaleMode.StretchToFill,false);
#endif
        // The light goes over the shape when it turns into the creature.
        if(!Calm&&t>ShapeSeconds-.12f&&t<ShapeSeconds+.5f)Box(cageAt,HudTheme.Highlight,.55f*(1-Mathf.Clamp01((t-ShapeSeconds+.12f)/.6f)));
        float x=900,w=717;var on=white;on.a=show;var soft=HudTheme.Second;soft.a=show;var green=HudTheme.Highlight;green.a=show;
        Say(At(x,150,w,84),T(c.en,c.ru).ToUpperInvariant(),62,on,false,true);
        Say(At(x,240,210,40),T("Danger","Опасность"),28,soft,false);for(int i=0;i<5;i++)Box(At(x+220+i*62,254,50,12),i<c.danger?i>2?HudTheme.Critical:HudTheme.Highlight:panel,show);
        float y=306;void Part(string head,string s,float at){float a=Ease((t-ShapeSeconds-at)*2.6f);var h=HudTheme.Highlight;h.a=a;var p=white;p.a=a;Say(At(x,y,w,38),head,27,h,false);Tell(At(x,y+42,w,118),s,Pt(28),p);y+=164;}
        Part(T("Behaviour","Поведение"),T(c.wayEn,c.wayRu),.15f);Part(T("Attack","Атака"),T(c.biteEn,c.biteRu),.35f);Part(T("Weak place","Слабое место"),T(c.weakEn,c.weakRu),.55f);
        if(Tile(At(x,810,w,96),T("Continue","Продолжить"),44,true)){fights=false;Uncage();Reveal();return;}
    }
}
