using System;
using System.Collections.Generic;

namespace Rift {
// The experience that opened a weapon until version 4 of the save. Only for the rights of old players.
[Serializable]
public class Gate { public string gun; public int xp; }
// One line of improvements: levels with a price, the same small step for each of them.
[Serializable]
public class Part {
    public string id,en,ru;
    public double step;
    public int[] cost;
    public int[] hand;      // the price for the swatter, when it is another one
}
[Serializable]
public class Skin {
    public string id,en,ru;
    public string goal;             // kills, stars, sick, hard, chapter1.., or a name of Progress.Count; empty: from the beginning
    public int rare;                // 0 common, 1 rare, 2 epic, 3 legendary: only a word on the card
    public int need;                // the deed; until version 4 it was the only price of a paint
    public int price;               // coins, for one weapon; 0: from the beginning
    public bool deed;               // the deed is asked for together with the price
    public float r,g,b,mix,shine,scale;   // the paint, how much of it, the gloss and the size of its pattern
}
// The gloves of the player: only a look. A price in coins, or a goal as for a paint, or neither: from the beginning.
[Serializable]
public class Glove { public string id,en,ru,goal; public int cost,need; }
// Resources/Shop.json: the catalogue of everything for coins. Nothing here costs money.
[Serializable]
public class Shop {
    public Economy economy;
    public Ware[] guns;
    public Gate[] gates;        // the old rule
    public Part[] parts;
    public Skin[] skins;
    public Glove[] gloves;      // in the order of Art/Hands.cs
    public Ware Of(int weapon){string id=Story.Id(weapon);foreach(Ware w in guns)if(w.gun==id)return w;return null;}
    public int Price(int weapon){Ware w=Of(weapon);return w==null?0:w.price;}
    // The price of an improvement after this level; -1: there is none.
    public int Cost(int weapon,string part,int level){
        Part p=Find(part);if(p==null)return -1;bool own=weapon==Emitter.Swatter&&p.hand!=null&&p.hand.Length>0;int[] c=own?p.hand:p.cost;if(level<0||level>=c.Length)return -1;
        Ware w=Of(weapon);return own||w==null||w.factor<=0?c[level]:Economy.Round(c[level]*w.factor);
    }
    public int FullPrice(Emitter raw,int weapon){int n=0;foreach(string part in Lines(raw))for(int i=0,c;(c=Cost(weapon,part,i))>0;i++)n+=c;return n;}
    // Everything that would break the economy. The checks of the project run it, so that a wrong number never reaches a player.
    public List<string> Faults(Story story,Life life,Emitter[] arsenal,Balance rules){
        var bad=new List<string>();Action<bool,string> no=(wrong,what)=>{if(wrong)bad.Add(what);};
        no(economy==null||economy.version<1,"no economy");if(economy==null)return bad;var e=economy;
        var ids=new HashSet<string>();foreach(Ware w in guns){no(!ids.Add("g"+w.gun)||Story.Gun(w.gun)<0,"weapon "+w.gun);no(w.price<0||w.factor<=0||w.factor>5||w.price==0&&w.gun!=story.first,"price of "+w.gun);}
        for(int i=0;i<arsenal.Length;i++)no(Of(i)==null,"no price of the weapon "+i);
        foreach(Part p in parts){no(!ids.Add("p"+p.id),"part "+p.id);foreach(int[] c in new[]{p.cost,p.hand??new int[0]})for(int i=0;i<c.Length;i++)no(c[i]<=0||i>0&&c[i]<=c[i-1],"price of "+p.id);no(p.step<=0||p.step*p.cost.Length>=.6,"step of "+p.id);}
        foreach(Skin s in skins){no(!ids.Add("s"+s.id),"paint "+s.id);no(s.price<0||s.deed&&s.need<=0,"price of "+s.id);}no(skins[0].price!=0,"the plain paint costs");
        foreach(Glove g in gloves)no(!ids.Add("h"+g.id)||g.cost<0,"gloves "+g.id);
        foreach(string m in Economy.Moods)no(e.Coins(m)<=0,"coins of "+m);foreach(string m in new[]{"nest","boss","final"})no(e.Coins(m)<=0,"coins of "+m);
        foreach(Foe f in e.foes)no(!ids.Add("f"+f.id),"enemy "+f.id);no(Array.Find(story.quests,q=>q.id==e.finalBoss)==null,"the last boss");
        no(e.grades.Length!=rules.grades.Length,"grades");foreach(double g in e.grades)no(g<=0||g>3,"a grade");
        foreach(int n in new[]{e.flyMost,e.nestMost,e.waveFirst,e.waveStep,e.waveLast,e.waveMost,e.first,e.again,e.clean,e.sharp,e.stars,e.chapter,e.campaign,e.dayMost,e.duelWin,e.duelDraw,e.duelLoss,e.duelDay,e.allDuties,e.adMost,e.kick,e.kit})no(n<=0,"a reward below one");
        no(e.first<=e.again||e.sharpPercent<1||e.sharpPercent>99||e.dayLess<=0||e.dayLess>1||e.waveMore<0,"rewards of a mission");
        int most=0;foreach(AdKind a in e.ads){no(!ids.Add("a"+a.id)||a.most<=0||a.coins<0,"video "+a.id);most+=a.coins*a.most;}no(most!=e.adMost,"videos give "+most);
        if(life!=null){foreach(Errand d in life.duties)no(!ids.Add("d"+d.id)||d.need<=0||d.coins<=0||!string.IsNullOrEmpty(d.after)&&Array.Find(story.quests,q=>q.id==d.after)==null,"task "+d.id);if(life.trials!=null)foreach(Errand d in life.trials)no(!ids.Add("d"+d.id)||d.need<=0||d.coins<=0||!string.IsNullOrEmpty(d.after)&&Array.Find(story.quests,q=>q.id==d.after)==null,"trial "+d.id);foreach(Present p in life.week)no(p.coins<0||p.kits<0,"present");foreach(Honour h in life.honours)no(!ids.Add("o"+h.id)||h.coins<0,"honour "+h.id);}
        return bad;
    }
    public Part Find(string id){foreach(Part p in parts)if(p.id==id)return p;return null;}
    public Glove Hand(string id){if(gloves!=null)foreach(Glove g in gloves)if(g.id==id)return g;return null;}
    public Skin Paint(string id){foreach(Skin s in skins)if(s.id==id)return s;return null;}
    static readonly string[] hand={"swing","power"},gun={"power","recoil","reload","magazine"};
    public static string[] Lines(Emitter g){return g.mode==FireMode.Swing?hand:gun;}
    // The numbers of a weapon with its improvements. The original is never changed.
    public Emitter Tune(Emitter raw,Func<string,int> level){
        var g=raw.Copy();
        foreach(string id in Lines(raw)){
            Part p=Find(id);if(p==null)continue;
            int n=Math.Max(0,Math.Min(p.cost.Length,level(id)));double k=1-p.step*n;
            if(id=="swing"){g.recover=k;g.cooldown=(int)Math.Ceiling((Match.SwingBack+Match.SwingHit+(Match.SwingEnd-Match.SwingBack-Match.SwingHit)*k)*Match.Rate)+4;}
            if(id=="recoil")g.kick=k;      // only the kick: the pace of the shots is the same
            if(id=="power")g.power=raw.power+Math.Max(n,(int)Math.Round(raw.power*p.step*n,MidpointRounding.AwayFromZero));
            if(id=="reload")g.reload=k;
            if(id=="magazine"&&n>0)g.magazine=Math.Max(raw.magazine+n*raw.Rounds,(int)Math.Round(raw.magazine*(1+p.step*n)/raw.Rounds)*raw.Rounds);
        }
        return g;
    }
}
}
