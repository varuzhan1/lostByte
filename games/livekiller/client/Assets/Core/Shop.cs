using System;
using System.Collections.Generic;

namespace Rift {
// The experience that opens a weapon. It is counted from the beginning of the profile and never spent.
[Serializable]
public class Gate { public string gun; public int xp; }
// One line of improvements: levels with a price, the same small step for each of them.
[Serializable]
public class Part {
    public string id,en,ru;
    public double step;
    public int[] cost;
}
[Serializable]
public class Skin {
    public string id,en,ru;
    public string goal;             // kills, stars, sick, hard, chapter1.., or a name of Progress.Count; empty: from the beginning
    public int rare;                // 0 common, 1 rare, 2 epic, 3 legendary: only a word on the card
    public int need;
    public float r,g,b,mix,shine,scale;   // the paint, how much of it, the gloss and the size of its pattern
}
// Resources/Shop.json: thresholds of the weapons, improvements and paints. Nothing here costs money.
[Serializable]
public class Shop {
    public Gate[] gates;
    public Part[] parts;
    public Skin[] skins;
    public int Gate(int gun){foreach(Gate g in gates)if(Story.Gun(g.gun)==gun)return g.xp;return 0;}
    // The next closed threshold; null when everything is open.
    public Gate Next(int xp){Gate best=null;foreach(Gate g in gates)if(g.xp>xp&&(best==null||g.xp<best.xp))best=g;return best;}
    public Part Find(string id){foreach(Part p in parts)if(p.id==id)return p;return null;}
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
            if(id=="recoil"){g.kick=1-p.step*2.5*n;g.cooldown=Math.Max(6,(int)Math.Round(raw.cooldown*k));}
            if(id=="power")g.power=raw.power+Math.Max(n,(int)Math.Round(raw.power*p.step*n,MidpointRounding.AwayFromZero));
            if(id=="reload")g.reload=k;
            if(id=="magazine"&&n>0)g.magazine=Math.Max(raw.magazine+n*raw.Rounds,(int)Math.Round(raw.magazine*(1+p.step*n)/raw.Rounds)*raw.Rounds);
        }
        return g;
    }
}
}
