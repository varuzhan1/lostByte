using System;
using System.IO;
using System.Collections.Generic;

namespace Rift {
[Serializable]
public class Medal { public string id; public int stars,best,plays; }
[Serializable]
public class Tune { public string gun,part; public int level; }
[Serializable]
public class Look { public string gun,skin; }
// What a game has given, line by line, for the page of the result.
public class Income { public int kills,rooms,bonus,goal,first,tasks,total; public bool record,fresh; public List<int> guns=new List<int>();
    public int coins; public List<Duty> duties=new List<Duty>(); public List<Honour> honours=new List<Honour>(); public int title=-1; }
// What the player has reached. It stays on the device and holds no pictures, maps or places of the flat.
[Serializable]
public class Progress {
    // 1: missions and experience; 2: the chosen weapon; 3: rights, improvements, paints; 4: coins, days, honours, records. An older file is read and moved over.
    public const int Version=4;
    public int version;
    public int xp;                                      // all of it, never spent
    public int spent;                                   // points of the workshop: earned as experience, spent apart from it
    public List<Medal> medals=new List<Medal>();
    public string gun;                                  // the chosen weapon, LK-W00..10
    public List<string> guns=new List<string>();        // weapons that belong to the player for ever
    public List<string> firsts=new List<string>();      // missions whose bonus of the first victory has been given
    public List<string> runs=new List<string>();        // the last games that have been paid
    public List<Tune> tunes=new List<Tune>();
    public List<Look> looks=new List<Look>();
    public int kills,sick,hard;                         // for the paints: flies, infected ones, victories at the hard grade
    public int bonus;                                   // coins that did not come with the experience: tasks, presents, honours
    public int pack,tickets;                            // medkits for the next games; free improvements
    public List<Tally> tally=new List<Tally>();         // sums and best values of a whole career, see Facts
    public List<string> honours=new List<string>();     // honours that have been paid
    public List<Mark> marks=new List<Mark>();           // records of the modes
    public int today;                                   // the day of the tasks below
    public List<Duty> duties=new List<Duty>();
    public int giftDay,giftStep;                        // the last day of a present, how many have been taken
    public int title;                                   // the highest title that has been announced
    public List<string> grants=new List<string>();      // rewards of a video that have been given, by their tokens
    public List<Deal> deals=new List<Deal>();           // purchases by the number of the store
    [NonSerialized] public Life life;                   // set by Settle; without it only the old rules work
    [NonSerialized] public bool frozen;                 // the file was written by a newer version: it is read but never overwritten
    [NonSerialized] bool spare;                         // the main file was broken: it must not replace the good copy
    public int Points { get { return Math.Max(0,xp+bonus-spent); } }

    public bool Has(Story story,int weapon){return weapon==Story.Gun(story.first)||weapon>=0&&guns.Contains(Story.Id(weapon));}
    public int Arsenal(Story story,int weapons){int n=0;for(int i=0;i<weapons;i++)if(Has(story,i))n++;return n;}
    // Opens everything the experience has reached. Nothing is ever closed. Returns the new ones, the cheapest first.
    public List<int> Reach(Shop shop){
        var list=new List<Gate>(shop.gates);list.Sort((a,b)=>a.xp.CompareTo(b.xp));var fresh=new List<int>();
        foreach(Gate g in list)if(xp>=g.xp&&Story.Gun(g.gun)>=0&&!guns.Contains(g.gun)){guns.Add(g.gun);fresh.Add(Story.Gun(g.gun));}
        return fresh;
    }
    // Once after loading: the weapons of the old rule first (a won mission gave its weapon), then the thresholds.
    public void Settle(Story story,Shop shop,Life days=null){
        life=days;
        if(version<3){
            foreach(Quest q in story.quests)if(Stars(q.id)>0){
                if(Story.Gun(q.unlock)>=0&&!guns.Contains(q.unlock))guns.Add(q.unlock);
                if(!firsts.Contains(q.id))firsts.Add(q.id);
            }
        }
        version=Version;Reach(shop);
        if(life!=null){Honours();title=Math.Max(title,Career());}
    }
    // The next weapon of the player after this one, in the order of the numbers.
    public int After(Story story,int weapon,int weapons){
        for(int i=1;i<weapons;i++)if(Has(story,(weapon+i)%weapons))return (weapon+i)%weapons;
        return weapon;
    }
    // The saved choice, or the first weapon when it is still closed.
    public int Chosen(Story story){int w=Story.Gun(gun);return w>=0&&Has(story,w)?w:Story.Gun(story.first);}
    public Medal Of(string id){
        foreach(Medal m in medals)if(m.id==id)return m;
        return null;
    }
    public int Stars(string id){Medal m=Of(id);return m==null?0:m.stars;}
    public int AllStars { get { int n=0;foreach(Medal m in medals)n+=m.stars;return n; } }
    // The first mission is open; every next one after a victory in the one before it.
    public bool Open(Quest[] quests,int i){return i==0||Stars(quests[i-1].id)>0||Stars(quests[i].id)>0;}
    // Each rank asks for 60 points more than the one before: 120, 180, 240...
    public int Rank { get { int rank=1,left=xp;while(left>=60+60*rank){left-=60+60*rank;rank++;}return rank; } }
    public double RankPart { get { int rank=1,left=xp;while(left>=60+60*rank){left-=60+60*rank;rank++;}return left/(double)(60+60*rank); } }

    // ---------- the reward of a game ----------
    // The same game is paid once, whatever calls this again. A defeat keeps what was earned on the way.
    public Income Add(Match m,Shop shop){return Add(m,shop,DateTime.MinValue);}
    public Income Add(Match m,Shop shop,DateTime now){
        var got=new Income();if(m==null||!m.campaign||runs.Contains(m.run))return got;
        runs.Add(m.run);while(runs.Count>12)runs.RemoveAt(0);
        got.fresh=true;got.kills=m.KillXp;got.bonus=m.BonusXp;kills+=m.kills;sick+=m.sickKills;
        var q=m as Mission;
        if(q!=null&&q.quest.Extra){
            Mark r=Of(q.quest.mode,true);r.plays++;got.record=q.score>r.score;r.score=Math.Max(r.score,q.score);r.seconds=Math.Max(r.seconds,q.tick/Match.Rate);r.waves=Math.Max(r.waves,q.wave);
            got.rooms=q.RoomXp;got.goal=q.GoalXp;
        }else if(q!=null){
            Medal d=Of(q.quest.id);if(d==null){d=new Medal{id=q.quest.id};medals.Add(d);}
            d.plays++;got.record=q.score>d.best;d.best=Math.Max(d.best,q.score);d.stars=Math.Max(d.stars,q.Stars);
            got.rooms=q.RoomXp;got.goal=q.GoalXp;
            if(q.outcome==1){
                if(!firsts.Contains(q.quest.id)){firsts.Add(q.quest.id);got.first=q.FirstXp;}
                if(q.grade==q.rules.grades[q.rules.grades.Length-1])hard++;
            }
        }
        got.total=got.kills+got.bonus+got.rooms+got.goal+got.first;xp+=got.total;
        foreach(var f in Facts(m))Record(f.Key,f.Value,Best(f.Key));
        if(life!=null){
            Fest f=life.Today(now);if(f!=null&&f.coins>1){got.coins=(int)Math.Round(got.total*(f.coins-1));bonus+=got.coins;}
            if(now!=DateTime.MinValue){Dawn(now);Work(m,got);}
        }
        got.guns=Reach(shop);if(life!=null){got.honours=Honours();int t=Career();if(t>title){title=t;got.title=t;}}
        return got;
    }
    // ---------- the career ----------
    public Mark Of(string mode,bool make){foreach(Mark m in marks)if(m.id==mode)return m;if(!make)return null;var n=new Mark{id=mode};marks.Add(n);return n;}
    static bool Best(string stat){return stat=="streak"||stat=="survive"||stat=="accuracy";}
    void Record(string id,int n,bool most){
        if(n<=0)return;foreach(Tally t in tally)if(t.id==id){t.n=most?Math.Max(t.n,n):t.n+n;return;}
        tally.Add(new Tally{id=id,n=n});
    }
    // One finished game in numbers. The names are used by the tasks, the honours and the paints.
    public static Dictionary<string,int> Facts(Match m){
        var f=new Dictionary<string,int>();var q=m as Mission;bool won=m.outcome==1;
        f["games"]=1;f["swarm"]=m.kills;f["gold"]=m.goldKills;f["infected"]=m.sickKills;f["rare"]=m.rareKills;f["bosses"]=m.bossKills;f["streak"]=m.best;f["seconds"]=m.tick/Match.Rate;
        f["wins"]=won?1:0;f["clean"]=won&&m.bites==0?1:0;f["handwins"]=won&&m.onlyHand?1:0;f["accuracy"]=m.shots>=10?m.hits*100/m.shots:0;f["sharp"]=won&&m.shots>=10&&m.hits*100>=80*m.shots?1:0;
        f["rooms"]=q!=null?q.emptied:0;f["quick"]=q!=null?q.quickRooms:0;f["survive"]=q!=null&&q.Endless?m.tick/Match.Rate:0;
        f["shots"]=m.shots;f["hits"]=m.hits;
        return f;
    }
    public int Count(string stat){
        if(stat=="kills")return kills;if(stat=="xp")return xp;if(stat=="guns")return guns.Count+1;if(stat=="missions"){int n=0;foreach(Medal m in medals)if(m.stars>0)n++;return n;}
        if(stat=="weeks")return life==null?0:giftStep/life.week.Length;
        foreach(Tally t in tally)if(t.id==stat)return t.n;return 0;
    }
    // Every honour is paid once.
    List<Honour> Honours(){
        var got=new List<Honour>();foreach(Honour h in life.honours)if(!honours.Contains(h.id)&&Count(h.stat)>=h.need){honours.Add(h.id);bonus+=h.coins;got.Add(h);}
        return got;
    }
    public bool Holds(Title t){return xp>=t.xp&&kills>=t.kills&&Count("bosses")>=t.bosses;}
    public int Career(){int n=0;while(n+1<life.titles.Length&&Holds(life.titles[n+1]))n++;return n;}
    // ---------- a day ----------
    // Three tasks that this player can do today. The same day gives the same ones; a clock that was put back gives nothing new.
    public bool Dawn(DateTime now){
        int day=Life.Day(now);if(day<=today&&duties.Count>0||day<today)return false;
        var random=new Random(day*7919+17);var list=new List<Errand>(life.duties);duties.Clear();var used=new HashSet<string>();
        Fest f=life.Today(now);
        if(f!=null&&f.duty!=null)Assign(life.Find(f.duty),random,used);
        while(duties.Count<3&&list.Count>0){int i=random.Next(list.Count);Errand e=list[i];list.RemoveAt(i);Assign(e,random,used);}
        today=day;return true;
    }
    void Assign(Errand e,Random random,HashSet<string> used){
        if(e==null||used.Contains(e.stat)||!string.IsNullOrEmpty(e.after)&&Stars(e.after)==0)return;
        string g=null;if(e.gun){g=guns.Count==0?"LK-W00":random.Next(guns.Count+1)==0?"LK-W00":guns[random.Next(guns.Count)];}
        used.Add(e.stat);duties.Add(new Duty{id=e.id,gun=g});
    }
    void Work(Match m,Income got){
        var f=Facts(m);
        foreach(Duty d in duties){
            Errand e=life.Find(d.id);if(d.paid||e==null)continue;int n;
            if(e.gun){int g=Story.Gun(d.gun);n=g>=0&&g<m.byGun.Length?m.byGun[g]:0;}else f.TryGetValue(e.stat,out n);
            d.have=Math.Min(e.need,e.most?Math.Max(d.have,n):d.have+n);
            if(d.have>=e.need){d.paid=true;bonus+=e.coins;xp+=e.xp;got.tasks+=e.xp;got.total+=e.xp;got.duties.Add(d);}
        }
    }
    // The present of a day. A missed day loses nothing: the next present is simply taken later.
    public bool CanGift(DateTime now){return life!=null&&(giftStep==0||Life.Day(now)>giftDay);}
    public Present Next(){return life.week[giftStep%life.week.Length];}
    public Present Gift(DateTime now,Shop shop){
        if(!CanGift(now))return null;
        Present p=Next();giftDay=Life.Day(now);giftStep++;
        bonus+=p.coins;xp+=p.xp;pack=Math.Min(9,pack+p.kits);tickets+=p.tickets;Reach(shop);Honours();title=Math.Max(title,Career());return p;
    }
    // Medkits of the pack go into a game at its beginning, one at a time.
    public void Equip(Match m){if(pack<=0||!m.campaign||m.kits>=m.rules.kitMost)return;int had=m.kits;m.Pack(1);if(m.kits>had)pack--;}
    // ---------- videos and purchases (Core/Deals.cs) ----------
    // The same token is paid once, whatever the network of the advertiser reports again.
    public bool Grant(string token,int coins){
        if(string.IsNullOrEmpty(token)||coins<=0||grants.Contains(token))return false;
        grants.Add(token);while(grants.Count>60)grants.RemoveAt(0);bonus+=coins;return true;
    }
    public bool Granted(string token){return grants.Contains(token);}
    // A confirmed purchase, its repetition, its restoring and its refund all come with the same number of the store.
    public bool Settle(Deal d){
        if(d==null||string.IsNullOrEmpty(d.id)||string.IsNullOrEmpty(d.product))return false;
        foreach(Deal o in deals)if(o.id==d.id){if(o.product!=d.product||o.refunded==d.refunded||o.refunded)return false;o.refunded=d.refunded;return true;}
        deals.Add(new Deal{id=d.id,product=d.product,refunded=d.refunded});return true;
    }
    public bool Bought(string product){foreach(Deal d in deals)if(d.product==product&&!d.refunded)return true;return false;}
    // ---------- two saves of one player ----------
    // Nothing that has been earned or bought gets lost, and nothing is counted twice: the larger number wins, lists are joined.
    public static Progress Merge(Progress a,Progress b){
        bool first=a.xp!=b.xp?a.xp>b.xp:a.kills>=b.kills;Progress m=first?a:b,o=first?b:a;
        m.xp=Math.Max(m.xp,o.xp);m.bonus=Math.Max(m.bonus,o.bonus);m.spent=Math.Min(m.xp+m.bonus,Math.Max(m.spent,o.spent));
        m.kills=Math.Max(m.kills,o.kills);m.sick=Math.Max(m.sick,o.sick);m.hard=Math.Max(m.hard,o.hard);m.title=Math.Max(m.title,o.title);
        Join(m.guns,o.guns);Join(m.firsts,o.firsts);Join(m.honours,o.honours);Join(m.runs,o.runs);Join(m.grants,o.grants);
        foreach(Medal d in o.medals){Medal x=m.Of(d.id);if(x==null)m.medals.Add(d);else{x.stars=Math.Max(x.stars,d.stars);x.best=Math.Max(x.best,d.best);x.plays=Math.Max(x.plays,d.plays);}}
        foreach(Tune t in o.tunes){Tune x=m.tunes.Find(y=>y.gun==t.gun&&y.part==t.part);if(x==null)m.tunes.Add(t);else x.level=Math.Max(x.level,t.level);}
        foreach(Look l in o.looks)if(!m.looks.Exists(y=>y.gun==l.gun))m.looks.Add(l);
        foreach(Tally t in o.tally){Tally x=m.tally.Find(y=>y.id==t.id);if(x==null)m.tally.Add(t);else x.n=Math.Max(x.n,t.n);}
        foreach(Mark r in o.marks){Mark x=m.Of(r.id,true);x.score=Math.Max(x.score,r.score);x.seconds=Math.Max(x.seconds,r.seconds);x.waves=Math.Max(x.waves,r.waves);x.plays=Math.Max(x.plays,r.plays);}
        foreach(Deal d in o.deals){Deal x=m.deals.Find(y=>y.id==d.id);if(x==null)m.deals.Add(d);else x.refunded|=d.refunded;}
        if(o.today>m.today){m.today=o.today;m.duties=o.duties;}
        if(o.giftStep>m.giftStep){m.giftStep=o.giftStep;m.pack=o.pack;m.tickets=o.tickets;}
        m.giftDay=Math.Max(m.giftDay,o.giftDay);return m;
    }
    static void Join(List<string> to,List<string> from){foreach(string s in from)if(!to.Contains(s))to.Add(s);}
    // ---------- the workshop ----------
    public int Level(int weapon,string part){string id=Story.Id(weapon);foreach(Tune t in tunes)if(t.gun==id&&t.part==part)return t.level;return 0;}
    // The price of the next level; -1 when there is none.
    public int Price(Shop shop,int weapon,string part){Part p=shop.Find(part);int n=Level(weapon,part);return p==null||n>=p.cost.Length?-1:p.cost[n];}
    // from: the level the player has seen on the screen. A second tap on the same button asks for the same level and buys nothing.
    public bool Buy(Story story,Shop shop,Emitter raw,int weapon,string part,int from){
        int cost=Price(shop,weapon,part);
        bool free=tickets>0&&cost>Points;
        if(cost<=0||from!=Level(weapon,part)||cost>Points&&!free||!Has(story,weapon)||Array.IndexOf(Shop.Lines(raw),part)<0)return false;
        string id=Story.Id(weapon);if(free)tickets--;else spent+=cost;
        foreach(Tune t in tunes)if(t.gun==id&&t.part==part){t.level++;return true;}
        tunes.Add(new Tune{gun=id,part=part,level=1});return true;
    }
    public Emitter Tuned(Shop shop,Emitter raw,int weapon){return shop.Tune(raw,part=>Level(weapon,part));}
    // ---------- paints ----------
    public int Reached(Skin s){
        if(s.goal=="kills")return kills;if(s.goal=="sick")return sick;if(s.goal=="hard")return hard;if(s.goal=="stars")return AllStars;
        if(s.goal!=null&&s.goal.StartsWith("chapter")){int n=0;foreach(Medal m in medals)if(m.stars>0&&m.id.StartsWith(s.goal.Substring(7)+"-"))n++;return n;}
        return string.IsNullOrEmpty(s.goal)?0:Count(s.goal);
    }
    public bool Earned(Skin s){return s!=null&&Reached(s)>=s.need;}
    public string Skin(Shop shop,int weapon){
        string id=Story.Id(weapon);foreach(Look l in looks)if(l.gun==id&&Earned(shop.Paint(l.skin)))return l.skin;
        return shop.skins[0].id;
    }
    public bool Wear(Story story,Shop shop,int weapon,string skin){
        if(!Has(story,weapon)||!Earned(shop.Paint(skin)))return false;
        string id=Story.Id(weapon);looks.RemoveAll(l=>l.gun==id);looks.Add(new Look{gun=id,skin=skin});return true;
    }

    // ---------- the file ----------
    public bool Sound { get {
        if(version<1||xp<0||spent<0||bonus<0||pack<0||tickets<0||giftStep<0||medals==null)return false;
        foreach(Medal d in medals)if(d==null||string.IsNullOrEmpty(d.id)||d.stars<0||d.stars>3||d.best<0)return false;
        if(guns==null)guns=new List<string>();if(firsts==null)firsts=new List<string>();if(runs==null)runs=new List<string>();
        if(tunes==null)tunes=new List<Tune>();if(looks==null)looks=new List<Look>();
        guns.RemoveAll(g=>Story.Gun(g)<0);looks.RemoveAll(l=>l==null||Story.Gun(l.gun)<0||l.skin==null);
        foreach(Tune t in tunes)if(t==null||Story.Gun(t.gun)<0||t.part==null||t.level<0||t.level>3)return false;
        if(tally==null)tally=new List<Tally>();if(honours==null)honours=new List<string>();if(marks==null)marks=new List<Mark>();if(duties==null)duties=new List<Duty>();if(grants==null)grants=new List<string>();if(deals==null)deals=new List<Deal>();
        tally.RemoveAll(t=>t==null||t.id==null||t.n<0);marks.RemoveAll(t=>t==null||t.id==null);duties.RemoveAll(t=>t==null||t.id==null);deals.RemoveAll(t=>t==null||t.id==null);
        return (long)spent<=(long)xp+bonus;
    }}
    // A broken file is replaced by the one that was being written or by the copy of the previous save, never by an error.
    // The caller moves an old version over with Settle.
    public static Progress Load(string path,Func<string,Progress> read){
        bool newer=false,broken=false;
        foreach(string file in new[]{path,path+".new",path+".bak"}){
            if(!File.Exists(file))continue;
            try{
                Progress p=read(File.ReadAllText(file));
                if(p!=null&&p.version>Version){newer=true;if(!p.Sound)continue;p.frozen=true;return p;}
                if(p!=null&&p.Sound){
                    p.frozen=newer;p.spare=broken;
                    // The file of an older version stays beside the new one: the version before can be installed again without a loss.
                    if(!newer&&p.version<Version&&!File.Exists(path+".v"+p.version))File.Copy(file,path+".v"+p.version);
                    return p;
                }
            }catch(Exception){}
            broken=true;
        }
        return new Progress{version=Version,frozen=newer};
    }
    public bool Save(string path,Func<Progress,string> write){
        if(frozen)return false;
        try{
            version=Version;string fresh=path+".new";
            File.WriteAllText(fresh,write(this));
            if(File.Exists(path)){if(!spare)File.Copy(path,path+".bak",true);File.Delete(path);}
            File.Move(fresh,path);spare=false;return true;
        }catch(Exception){return false;}
    }
}
}
