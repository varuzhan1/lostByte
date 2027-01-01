using System;
using System.Collections.Generic;

namespace Rift {
// A weapon in the catalogue: its price, and how much dearer its improvements are.
[Serializable]
public class Ware { public string gun; public int price; public double factor; }
[Serializable]
public class Foe { public string id; public int coins; }
// One kind of a voluntary video.
[Serializable]
public class AdKind { public string id; public int coins,most; }      // coins: exactly or at most that many; most: times a day
// Every number of the economy, a part of Resources/Shop.json. The game code has none of them.
[Serializable]
public class Economy {
    public int version;
    public Foe[] foes;                           // by the mood of a fly, by the name of a creature, then nest, boss, final
    public string finalBoss;                     // the mission with the last boss
    public int flyMost,nestMost;                 // the most coins of one game for flies and for nests
    public int waveFirst,waveStep,waveMore,waveLast,waveMost;      // endless modes: coins of a wave, every waveStep waves waveMore of them more, up to waveLast; the most of one game
    public int first,again,clean,sharp,stars,chapter,campaign;
    public int cure,fast,fastSeconds,found,twistMost;   // a room without infection; quicker than so many seconds; an infected species met for the first time; the most coins of one game for mutations
    public int sharpPercent;
    public double[] grades;                      // easy, medium, hard
    public int dayMost;                          // ordinary coins of a day at the full price; after it dayLess of them, after twice as many dayLess of that, and so on
    public double dayLess;
    public int duelWin,duelDraw,duelLoss,duelDay;
    public bool duelPaid;                        // off until the server confirms the results
    public int allDuties;
    public int kick,kit;                         // coins for one kick and for one medkit
    public int Supply(string kind){return kind=="kick"?kick:kind=="kit"?kit:0;}
    public AdKind[] ads;
    public int adMost;                           // the most coins of a day for videos
    public int Coins(string foe){foreach(Foe f in foes)if(f.id==foe)return f.coins;return 0;}
    public AdKind Ad(string id){foreach(AdKind a in ads)if(a.id==id)return a;return null;}
    public static readonly string[] Moods={"calm","fast","infected","gold","armour","medic","ghost","diver"};
    // Half a coin is a coin. The sum is rounded, never its parts.
    public static int Round(double n){return (int)Math.Floor(n+.5+1e-9);}
}
// The coins of one game, line by line. Ordinary lines are multiplied together, the others are fixed.
public class Bill {
    public int flies,nests,bosses,waves,again,clean,sharp,twists,cure,fast;  // before the factor
    public int first,stars,chapter,campaign;                               // fixed, once in a life
    public List<string> found=new List<string>();public int finds;          // new species, once in a life each
    public double factor=1,part=1;                                         // difficulty with the day of the calendar; less after a long day
    public int Raw { get { return flies+nests+bosses+waves+again+clean+sharp+twists+cure+fast; } }
    public int Usual { get { return Economy.Round(Raw*factor*part); } }
    public int Fixed { get { return first+stars+chapter+campaign+finds; } }
    public int Scaled(int n){return Economy.Round(n*factor*part);}           // one ordinary line alone
    public int Total { get { return Usual+Fixed; } }
    public int Extra { get { return Usual-Raw; } }                         // what the factor has added or taken
    // The parts for the history of the wallet; together they are exactly the total.
    public int Enemy { get { return Economy.Round((flies+nests+waves+twists)*factor*part); } }
    public int Boss { get { return Economy.Round((flies+nests+waves+twists+bosses)*factor*part)-Enemy; } }
    public int Goal { get { return Total-Enemy-Boss; } }

    // Looks at a finished game and at what the player has already been paid for. Changes nothing.
    public static Bill Of(Match m,Progress p,Economy e,Quest[] campaign,double fest){
        var b=new Bill();if(m==null||!m.campaign)return b;
        var q=m as Mission;
        for(int i=0;i<m.byMood.Length&&i<Economy.Moods.Length;i++)b.flies+=m.byMood[i]*e.Coins(Economy.Moods[i]);
        for(int i=1;i<m.byBreed.Length;i++){var k=m.Kin(i);if(k!=null&&k.danger>0&&m.byBreed[i]>0)b.flies+=m.byBreed[i]*e.Coins(k.id);}      // the two bosses are paid as bosses, they have no price of their own
        b.flies=Math.Min(e.flyMost,b.flies);b.nests=Math.Min(e.nestMost,m.nestKills*e.Coins("nest"));
        b.twists=Math.Min(e.twistMost,m.twistCoins);b.found=p.News(m);b.finds=b.found.Count*e.found;
        b.bosses=m.bossKills*e.Coins(q!=null&&q.quest.id==e.finalBoss?"final":"boss");
        if(q!=null&&q.Endless){
            for(int w=1;w<q.wave;w++)b.waves+=Math.Min(e.waveLast,e.waveFirst+(w-1)/Math.Max(1,e.waveStep)*e.waveMore);
            b.bosses=Math.Min(e.waveMost,b.bosses);b.waves=Math.Min(e.waveMost-b.bosses,b.waves);
        }
        int g=Array.IndexOf(m.rules.grades,m.grade);b.factor=(g>=0&&g<e.grades.Length?e.grades[g]:1)*(fest>0?fest:1);
        if(m.outcome!=1)return b;
        string id=q!=null?q.quest.id:"swarm";
        if(!p.Paid("first",id))b.first=e.first;else b.again=e.again;
        if(m.bites==0)b.clean=e.clean;
        if(m.shots>=10&&m.hits*100>e.sharpPercent*m.shots)b.sharp=e.sharp;
        if(q!=null&&q.Outbreak){b.cure=e.cure;if(m.tick<e.fastSeconds*Match.Rate)b.fast=e.fast;}
        if(q==null||q.quest.Extra)return b;
        if(q.Stars==3&&!p.Paid("stars",id))b.stars=e.stars;
        b.Close(q.quest,p,e,campaign);return b;
    }
    // Does this victory finish the chapter or the whole campaign?
    void Close(Quest q,Progress p,Economy e,Quest[] all){
        if(all==null)return;
        int left=0,rest=0;foreach(Quest o in all)if(o.id!=q.id&&p.Stars(o.id)==0){rest++;if(o.chapter==q.chapter)left++;}
        if(left==0&&!p.Paid("chapter",q.chapter.ToString()))chapter=e.chapter;
        if(rest==0&&!p.Paid("campaign","1"))campaign=e.campaign;
    }
    // What a victory in this mission gives for certain, before the game: nothing is promised for flies, accuracy or stars.
    public static Bill Promise(Quest q,Progress p,Economy e,Quest[] campaign,double factor,DateTime now){
        var b=new Bill();b.factor=factor;b.part=p.PartOf(e,now);
        if(!p.Paid("first",q.id))b.first=e.first;else b.again=e.again;
        if(q.goal=="infection")b.cure=e.cure;      // a won room of this kind is always a clean one
        b.Close(q,p,e,campaign);return b;
    }
}
// What videos have given today. The day is that of the player, it never goes back.
[Serializable]
public class AdDay { public int day,coins; public List<string> seen=new List<string>(); }
}
