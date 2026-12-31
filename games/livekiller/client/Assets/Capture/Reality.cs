#if LK_CAPTURE
// The pages of the campaign of six chapters and the button of the second weapon: Shots.exe -shots FOLDER -lang ru -reality
using System;
using System.Collections;
using UnityEngine;
using Rift;
public partial class Arena {
    IEnumerator Reality(){
        clock=new DateTime(2026,12,31,12,0,0);Calm=false;contrast=false;
        void Player(int won,int xp){progress=new Progress{version=Progress.Version,frozen=true,xp=xp};progress.guns.Add("LK-W04");for(int i=0;i<won;i++)progress.medals.Add(new Medal{id=story.quests[i].id,stars=i%5==1?2:3,best=8200+i*730});progress.Settle(story,shop,life);progress.Hold(story,3);shownCoins=-1;}
        IEnumerator On(string name,float wait=.8f){yield return new WaitForSeconds(wait);yield return Picture(name);}
        Player(15,9000);weapon=viewing=3;page=Page.Story;Choose(15);yield return On("r0-chapter4",1.5f);
        Player(30,30000);Choose(21);yield return On("r1-chapter5",1.4f);Choose(29);yield return On("r2-chapter6",1.4f);sheet=Sheet.Mission;yield return On("r2-about",.4f);sheet=Sheet.None;
        Player(15,2500);Choose(14);yield return On("r3-needs-level",1.2f);
        foreach(int n in new[]{0,3,6}){Warn(n,()=>{});yield return On("r4-alert"+n+"-early",1.2f);yield return On("r4-alert"+n,5);}
        // The shape first, then the creature itself, then its attack.
        Player(30,30000);result=1;
        foreach(string id in new[]{"spider","snake","scorpion","parasite","titan"}){
            fresh.Clear();foreach(var c in Zoology().cards)if(c.id==id)fresh.Add(c);Reveal();yield return On("r5-"+id+"-a",.7f);yield return On("r5-"+id+"-b",2.2f);if(id=="snake")yield return On("r5-"+id+"-c",2.4f);Uncage();
        }
        Player(17,9000);OpenZoo(Page.Story);yield return On("r6-zoo",1.5f);Choose(Array.Find(zoo.cards,c=>c.id=="snake"));yield return On("r6-closed",1.6f);Choose(Array.Find(zoo.cards,c=>c.id=="spider"));yield return On("r6-open",1.6f);Uncage();
        // Two weapons in one battle.
        quest=story.quests[0];weapon=3;StartSolo(true);yield return new WaitForSeconds(3);bare=true;levelAt=namedAt=-99;
        yield return On("r7-gun",.3f);Next();yield return new WaitForSeconds(.08f);yield return Picture("r7-turn");yield return On("r7-swatter",1);
        left=true;Layout();yield return On("r7-left",.6f);left=false;Layout();ExitGame();
        OpenStore(Shelf.Guns,Page.Story);yield return On("r8-shop",1.2f);page=Page.Home;
    }
}
#endif
