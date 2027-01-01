using System;
using System.Collections.Generic;

namespace Rift {
// One operation with coins. The last ones are kept to be read, all the purchases stay.
[Serializable]
public class Entry {
    public string id,kind,source,item,link;      // link: the game or the reward it belongs to
    public string at;                            // UTC, yyyy-MM-ddTHH:mm:ssZ
    public int n,before,after,economy;           // n is negative for a purchase
    public bool Purchase { get { return kind.EndsWith("_PURCHASE"); } }
    public bool Passing { get { return !Purchase||kind==Wallet.Supply; } }      // medkits and kicks are bought again and again: only the last ones are kept
}
// What one phone has ever put in and taken out. Only that phone changes it, so two saves are joined without a guess.
[Serializable]
public class Purse { public string phone; public int earned,spent; }
// Something that happens once in the life of a player: a price that has been paid, a first victory, the moving of the old points.
[Serializable]
public class Once { public string key,phone; public int n; }

// The coins. They come and go only through Move, and nothing is ever counted from the experience or from the score.
[Serializable]
public class Wallet {
    public const string Initial="INITIAL_BALANCE",Migration="MIGRATION",Enemy="ENEMY_REWARD",Goal="MISSION_REWARD",Boss="BOSS_REWARD",Task="DAILY_TASK",
        Gift="DAILY_GIFT",Honour="ACHIEVEMENT",Ad="REWARDED_AD",Duel="DUEL_REWARD",Weapon="WEAPON_PURCHASE",Skin="SKIN_PURCHASE",Upgrade="UPGRADE_PURCHASE",Glove="GLOVE_PURCHASE",Supply="SUPPLY_PURCHASE";
    public const int Kept=80;                    // ordinary operations in the history
    public string phone;
    public List<Purse> purses=new List<Purse>();
    public List<Once> once=new List<Once>();
    public List<Entry> log=new List<Entry>();
    public int serial;
    [NonSerialized] int known=-1;               // the sum is asked for in every frame
    // Two phones may have paid for the same thing or have been given the same first victory before their saves met: it counts once.
    public int Coins { get { if(known<0)known=Sum();return known; } }
    int Sum(){
        long sum=0;foreach(Purse p in purses)sum+=(long)p.earned-p.spent;
        var most=new Dictionary<string,int>();
        foreach(Once o in once){int n;if(!most.TryGetValue(o.key,out n))most[o.key]=o.n;else{int keep=Math.Abs((long)o.n)>Math.Abs((long)n)?o.n:n;sum-=(long)o.n+n-keep;most[o.key]=keep;}}
        return (int)Math.Max(0,Math.Min(int.MaxValue,sum));
    }
    Purse Mine { get {
        if(string.IsNullOrEmpty(phone))phone=Guid.NewGuid().ToString("N").Substring(0,12);
        foreach(Purse p in purses)if(p.phone==phone)return p;
        var n=new Purse{phone=phone};purses.Add(n);return n;
    } }
    public bool Done(string key){foreach(Once o in once)if(o.key==key)return true;return false;}
    // The only door. single: the operation may happen once in the life of the player. Returns false and changes nothing when it is not possible.
    public bool Move(string kind,int n,string source,string item,string link,bool single,DateTime now,int economy){
        string key=single?kind+":"+(item??"")+":"+(link??""):null;
        if(single&&Done(key))return false;
        int before=Coins;if(n<0&&before+(long)n<0||n>0&&before+(long)n>int.MaxValue)return false;
        Purse p=Mine;if(n>=0)p.earned+=n;else p.spent-=n;known=-1;
        if(single)once.Add(new Once{key=key,phone=phone,n=n});
        serial++;
        log.Add(new Entry{id=phone+"-"+serial,kind=kind,source=source,item=item,link=link,at=(now==DateTime.MinValue?DateTime.UtcNow:now.ToUniversalTime()).ToString("yyyy-MM-ddTHH:mm:ssZ",System.Globalization.CultureInfo.InvariantCulture),n=n,before=before,after=Coins,economy=economy});
        Trim();return true;
    }
    // Something that was paid before there was a wallet: it is only remembered.
    public void Mark(string kind,string item,string link){Purse p=Mine;string key=kind+":"+item+":"+link;if(!Done(key))once.Add(new Once{key=key,phone=p.phone});}
    void Trim(){
        int n=0;foreach(Entry e in log)if(e.Passing)n++;
        for(int i=0;i<log.Count&&n>Kept;)if(log[i].Passing&&log[i].kind!=Migration){log.RemoveAt(i);n--;}else i++;
    }
    public List<Entry> Purchases(){var l=new List<Entry>();foreach(Entry e in log)if(e.Purchase)l.Add(e);l.Reverse();return l;}
    public bool Sound { get {
        known=-1;if(purses==null)purses=new List<Purse>();if(once==null)once=new List<Once>();if(log==null)log=new List<Entry>();
        foreach(Purse p in purses)if(p==null||string.IsNullOrEmpty(p.phone)||p.earned<0||p.spent<0)return false;
        once.RemoveAll(o=>o==null||string.IsNullOrEmpty(o.key));log.RemoveAll(e=>e==null||string.IsNullOrEmpty(e.id)||string.IsNullOrEmpty(e.kind));
        return serial>=0;
    } }
    // Joined in any order and any number of times the result is the same.
    public void Join(Wallet o){
        foreach(Purse p in o.purses){
            Purse mine=null;foreach(Purse q in purses)if(q.phone==p.phone)mine=q;
            if(mine==null)purses.Add(new Purse{phone=p.phone,earned=p.earned,spent=p.spent});
            else{mine.earned=Math.Max(mine.earned,p.earned);mine.spent=Math.Max(mine.spent,p.spent);}
        }
        foreach(Once x in o.once){bool have=false;foreach(Once y in once)if(y.key==x.key&&y.phone==x.phone)have=true;if(!have)once.Add(new Once{key=x.key,phone=x.phone,n=x.n});}
        foreach(Entry e in o.log){bool have=false;foreach(Entry y in log)if(y.id==e.id)have=true;if(!have)log.Add(e);}
        log.Sort((a,b)=>{int c=string.CompareOrdinal(a.at,b.at);return c!=0?c:string.CompareOrdinal(a.id,b.id);});
        serial=Math.Max(serial,o.serial);known=-1;Trim();
    }
}
}
