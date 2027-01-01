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
    public int coins; public bool all; public Bill bill=new Bill(); public List<Duty> duties=new List<Duty>(),trials=new List<Duty>(); public List<string> found=new List<string>(); public List<Honour> honours=new List<Honour>(); public int title=-1; public List<string> opened=new List<string>(); }      // opened: cards of the bestiary
// What the player has reached. It stays on the device and holds no pictures, maps or places of the flat.
[Serializable]
public class Progress {
    // 1: missions and experience; 2: the chosen weapon; 3: rights, improvements, paints; 4: coins, days, honours, records; 5: a wallet apart from the experience, weapons and paints for coins.
    // 6: two places for weapons, species that open one after another.
    // An older file is read and moved over.
    public const int Version=6;
    public int version;
    public int xp;                                      // all of it, never spent
    public int spent;                                   // until version 4: points of the workshop, now only read
    public List<Medal> medals=new List<Medal>();
    public string gun;                                  // the chosen weapon, LK-W00..10
    public string second;                               // the second place: any own weapon beside the swatter, which is always there
    public List<string> guns=new List<string>();        // weapons that belong to the player for ever
    public List<string> firsts=new List<string>();      // missions whose bonus of the first victory has been given
    public List<string> runs=new List<string>();        // the last games that have been paid
    public List<Tune> tunes=new List<Tune>();
    public List<Look> looks=new List<Look>();
    public int kills,sick,hard;                         // for the paints: flies, infected ones, victories at the hard grade
    public int bonus;                                   // until version 4, now only read
    public Wallet wallet=new Wallet();                  // the coins, see Wallet.cs
    public List<string> skins=new List<string>();       // paints that belong to the player: LK-W01:sand, *:sand for every weapon
    public AdDay videos=new AdDay();
    public int payDay,dayCoins;                         // ordinary coins of that day
    public bool allPaid;                                // the reward for all the tasks of today
    public int pack,tickets;                            // medkits of the player; free improvements
    public int kicks,moved;                             // kicks of the player; how often the two stocks have changed
    public List<Tally> tally=new List<Tally>();         // sums and best values of a whole career, see Facts
    public List<string> honours=new List<string>();     // honours that have been paid
    public List<Mark> marks=new List<Mark>();           // records of the modes
    public int today;                                   // the day of the tasks below
    public List<Duty> duties=new List<Duty>();
    public int week=-1;                                 // the week of the trials below
    public List<Duty> trials=new List<Duty>();
    public int giftDay,giftStep;                        // the last day of a present, how many have been taken
    public int title;                                   // the highest title that has been announced
    public List<string> grants=new List<string>();      // rewards of a video that have been given, by their tokens
    public string glove;                                // what the hands wear; empty: nothing
    public List<string> gloves=new List<string>();      // gloves that have been bought for coins
    public List<Deal> deals=new List<Deal>();           // purchases by the number of the store
    [NonSerialized] Quest[] campaign;
    [NonSerialized] public Life life;                   // set by Settle; without it only the old rules work
    [NonSerialized] public bool frozen;                 // the file was written by a newer version: it is read but never overwritten
    [NonSerialized] bool spare;                         // the main file was broken: it must not replace the good copy
    public int Coins { get { return wallet.Coins; } }
    // What happens once for a mission or a chapter: first, stars, chapter, campaign.
    public bool Paid(string what,string id){return wallet.Done(Wallet.Goal+":"+what+":"+id);}

    public bool Has(Story story,int weapon){return weapon==Story.Gun(story.first)||weapon>=0&&guns.Contains(Story.Id(weapon));}
    public int Arsenal(Story story,int weapons){int n=0;for(int i=0;i<weapons;i++)if(Has(story,i))n++;return n;}
    // The rule of the versions before 5: the experience opened weapons. It is used once, to keep the rights of an old player.
    List<int> Reach(Shop shop){
        var list=new List<Gate>(shop.gates);list.Sort((a,b)=>a.xp.CompareTo(b.xp));var fresh=new List<int>();
        foreach(Gate g in list)if(xp>=g.xp&&Story.Gun(g.gun)>=0&&!guns.Contains(g.gun)){guns.Add(g.gun);fresh.Add(Story.Gun(g.gun));}
        return fresh;
    }
    // Once after loading: the weapons of the old rule first (a won mission gave its weapon), then the thresholds.
    public void Settle(Story story,Shop shop,Life days=null){
        life=days;campaign=story.quests;if(life!=null)life.allDuties=shop.economy.allDuties;
        if(version<3){
            foreach(Quest q in story.quests)if(Stars(q.id)>0){
                if(Story.Gun(q.unlock)>=0&&!guns.Contains(q.unlock))guns.Add(q.unlock);
                if(!firsts.Contains(q.id))firsts.Add(q.id);
            }
        }
        if(version<5)Move(story,shop);
        // Whoever has been met in an older version stays open.
        if(version<6){foreach(Tally t in tally.ToArray())if(t.n>0&&(t.id.StartsWith("met:",StringComparison.Ordinal)||t.id.StartsWith("foe:",StringComparison.Ordinal)))Record("open:"+t.id.Substring(4),1,true);int w=Second(story);if(w>=0)second=Story.Id(w);}
        version=Version;
        Begin();
        if(wallet.serial==0)wallet.Move(Wallet.Initial,0,"new",null,null,true,DateTime.MinValue,shop.economy.version);
        if(life!=null){Honours();title=Math.Max(title,Career());}
    }
    // From the old points to coins, once: first everything that was open is written down, then the rest of the points is moved 1 : 1.
    // What the player has already done is remembered as paid, so that nothing of the past is paid again.
    void Move(Story story,Shop shop){
        Reach(shop);
        foreach(Skin s in shop.skins)if(s.price>0&&Reached(s)>=s.need&&!skins.Contains("*:"+s.id))skins.Add("*:"+s.id);
        int most=0;foreach(Quest q in story.quests)most=Math.Max(most,q.chapter);bool all=true;
        for(int c=1;c<=most;c++){
            bool whole=true;foreach(Quest q in story.quests)if(q.chapter==c&&Stars(q.id)==0)whole=false;
            if(whole)wallet.Mark(Wallet.Goal,"chapter",c.ToString());else all=false;
        }
        if(all)wallet.Mark(Wallet.Goal,"campaign","1");
        foreach(Quest q in story.quests){if(Stars(q.id)>0)wallet.Mark(Wallet.Goal,"first",q.id);if(Stars(q.id)==3)wallet.Mark(Wallet.Goal,"stars",q.id);}
        wallet.Move(Wallet.Migration,(int)Math.Max(0,Math.Min(int.MaxValue,(long)xp+bonus-spent)),"version "+version,null,null,true,DateTime.MinValue,shop.economy.version);
    }
    // The next weapon of the player after this one, in the order of the numbers.
    public int After(Story story,int weapon,int weapons){
        for(int i=1;i<weapons;i++)if(Has(story,(weapon+i)%weapons))return (weapon+i)%weapons;
        return weapon;
    }
    // The saved choice, or the first weapon when it is still closed.
    public int Chosen(Story story){int w=Story.Gun(gun);return w>=0&&Has(story,w)?w:Story.Gun(story.first);}
    // The weapon in the second place, -1 when the player has only the swatter. Older saves have no such line: the chosen weapon stands there, or the last one that belongs to the player.
    public int Second(Story story){
        int w=Story.Gun(second);if(w>=0&&w!=Emitter.Swatter&&Has(story,w))return w;
        w=Story.Gun(gun);if(w>=0&&w!=Emitter.Swatter&&Has(story,w))return w;
        for(int i=Emitter.Swatter-1;i>=0;i--)if(Has(story,i))return i;
        return -1;
    }
    // Chosen in the arsenal: a weapon goes to the second place, the swatter leaves that place as it is.
    public void Hold(Story story,int weapon){
        int kept=Second(story);if(weapon!=Emitter.Swatter)second=Story.Id(weapon);else if(kept>=0)second=Story.Id(kept);gun=Story.Id(weapon);
    }
    // The other of the two places.
    public int Other(Story story,int weapon){if(weapon!=Emitter.Swatter)return Emitter.Swatter;int w=Second(story);return w<0?weapon:w;}
    public Medal Of(string id){
        foreach(Medal m in medals)if(m.id==id)return m;
        return null;
    }
    public int Stars(string id){Medal m=Of(id);return m==null?0:m.stars;}
    public int AllStars { get { int n=0;foreach(Medal m in medals)n+=m.stars;return n; } }
    // The first mission is open; every next one after a victory in the one before it.
    public bool Open(Quest[] quests,int i){return i==0||Stars(quests[i].id)>0||Stars(quests[i-1].id)>0&&Rank>=quests[i].rank;}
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
            var hadCards=new List<string>();if(q.quest.meets!=null)foreach(string card in q.quest.meets)if(Opened(card))hadCards.Add(card);
            Medal d=Of(q.quest.id);if(d==null){d=new Medal{id=q.quest.id};medals.Add(d);}
            d.plays++;got.record=q.score>d.best;d.best=Math.Max(d.best,q.score);d.stars=Math.Max(d.stars,q.Stars);
            got.rooms=q.RoomXp;got.goal=q.GoalXp;
            if(q.outcome==1){
                if(q.quest.meets!=null)foreach(string card in q.quest.meets)if(!hadCards.Contains(card))got.opened.Add(card);
                if(!firsts.Contains(q.quest.id)){firsts.Add(q.quest.id);got.first=q.FirstXp;}
                if(q.grade==q.rules.grades[q.rules.grades.Length-1])hard++;
            }
        }
        got.total=got.kills+got.bonus+got.rooms+got.goal+got.first;xp+=got.total;
        foreach(var f in Facts(m))Record(f.Key,f.Value,Best(f.Key));
        Earn(m,shop,now,got);
        if(life!=null&&now!=DateTime.MinValue){Dawn(now);Work(Facts(m),m.byGun,m.run,got);}
        Meet(m);
        if(life!=null){got.honours=Honours();int t=Career();if(t>title){title=t;got.title=t;}}
        return got;
    }
    // Ordinary coins become fewer after a long day.
    public double PartOf(Economy e,DateTime now){return now==DateTime.MinValue||Life.Day(now)>payDay?1:Math.Pow(e.dayLess,dayCoins/e.dayMost);}
    // The coins of a game: an entry for the enemies, one for the bosses, one for the mission, and one for everything that happens once in a life.
    void Earn(Match m,Shop shop,DateTime now,Income got){
        var e=shop.economy;Fest f=life==null?null:life.Today(now);
        var b=Bill.Of(m,this,e,campaign,f==null?1:f.coins);
        if(now!=DateTime.MinValue){b.part=PartOf(e,now);int day=Life.Day(now);if(day>payDay){payDay=day;dayCoins=0;}}
        var q=m as Mission;string id=q!=null?q.quest.id:"swarm";
        Action<string,int> pay=(kind,n)=>{if(n>0)wallet.Move(kind,n,id,null,m.run,false,now,e.version);};
        pay(Wallet.Enemy,b.Enemy);pay(Wallet.Boss,b.Boss);pay(Wallet.Goal,b.Usual-b.Enemy-b.Boss);
        Action<string,string,int> once=(what,which,n)=>{if(n>0)wallet.Move(Wallet.Goal,n,id,what,which,true,now,e.version);};
        foreach(string who in b.found)once("found",who,e.found);got.found=b.found;
        once("first",id,b.first);once("stars",id,b.stars);if(q!=null)once("chapter",q.quest.chapter.ToString(),b.chapter);once("campaign","1",b.campaign);
        dayCoins+=b.Usual;got.bill=b;got.coins=b.Total;
    }
    // ---------- the bestiary ----------
    // What has been met, destroyed and seen as a mutation: tallies "met:", "foe:" and "twist:" with the names of the species.
    public static readonly string[] Giants={"queen","titan","mutant"};
    static string Giant(Match m){var q=m as Mission;string t=q==null||q.quest.champion>0?null:q.quest.trick;return t=="call"?Giants[0]:t=="flank"?Giants[1]:t=="spit"?Giants[2]:null;}
    void Meet(Match m){
        int flies=0;foreach(int n in m.byMood)flies+=n;Record("foe:fly",flies,false);
        for(int i=0;i<m.met.Length;i++){var k=i==0?null:m.Kin(i);if(i>0&&k==null)continue;string id=i==0?"fly":k.id;if(m.met[i]||i==0&&flies>0||m.byBreed[i]>0)Record("met:"+id,1,true);if(i>0)Record("foe:"+id,m.byBreed[i],false);}
        string g=Giant(m);if(g!=null&&(m.bossMet||m.bossKills>0)){Record("met:"+g,1,true);Record("foe:"+g,m.bossKills,false);}
        var p=m.rules.plague;if(p!=null&&p.twists!=null)for(int i=1;i<m.byTwist.Length&&i<=p.twists.Length;i++)Record("twist:"+p.twists[i-1].id,m.byTwist[i],false);
        if(p!=null)foreach(int t in m.turned){var k=m.Kin(t/10);Record("mut:"+(k==null?"fly":k.id)+":"+p.twists[t%10-1].id,1,false);}
    }
    public bool Met(string id){return Count("met:"+id)>0||Count("foe:"+id)>0;}
    // 0: never met, 1: met, 2: attack and weak places, 3: everything.
    // A species is open when its mission has been won, or when an older version has already shown it.
    public void Told(int chapter){Record("told:"+chapter,1,true);}      // its warning has been read
    public bool Opened(string id){Quest q=Debut(id);return q==null?Met(id):Stars(q.id)>0||Count("open:"+id)>0;}
    // The mission where it is met for the first time.
    public Quest Debut(string id){if(campaign!=null)foreach(Quest q in campaign)if(q.Meets(id))return q;return null;}
    // How far the way to this mission is: missions that have been won, and all of them.
    public int Toward(Quest q,out int all){int n=0;all=0;foreach(Quest o in campaign){all++;if(Stars(o.id)>0)n++;if(o==q)break;}return n;}
    // Which species may not come into this game, by their numbers. The mission of the first meeting shows its own one.
    public bool[] Closed(Balance b,Quest now){
        if(b.breeds==null)return null;var shut=new bool[b.breeds.Length+1];
        for(int i=0;i<b.breeds.Length;i++)shut[i+1]=!Opened(b.breeds[i].id)&&(now==null||!now.Meets(b.breeds[i].id));
        return shut;
    }
    public int Studied(Card c){if(!Opened(c.id))return 0;int n=Count("foe:"+c.id),s=1;foreach(int need in c.learn)if(n>=need)s++;return s;}
    // The infected species of this game that the player has never seen before.
    public List<string> News(Match m){var list=new List<string>();for(int i=1;i<m.met.Length;i++)if(m.met[i]&&m.Kin(i)!=null&&!Met(m.Kin(i).id))list.Add(m.Kin(i).id);return list;}
    int Kinds(string head){int n=0;foreach(Tally t in tally)if(t.n>0&&t.id.StartsWith(head,StringComparison.Ordinal))n++;return n;}
    // ---------- the career ----------
    public Mark Of(string mode,bool make){foreach(Mark m in marks)if(m.id==mode)return m;if(!make)return null;var n=new Mark{id=mode};marks.Add(n);return n;}
    static bool Best(string stat){return stat=="streak"||stat=="survive"||stat=="accuracy"||stat=="kinds";}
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
        f["shots"]=m.shots;f["hits"]=m.hits;f["nests"]=m.nestKills;f["hand"]=m.byGun[Emitter.Swatter];f["duels"]=0;
        int kinds=0,twists=0;foreach(int n in m.byMood)kinds+=n;if(kinds>0)kinds=1;for(int i=1;i<m.byBreed.Length;i++)if(m.byBreed[i]>0)kinds++;foreach(int n in m.byTwist)twists+=n;
        bool cure=won&&q!=null&&q.Outbreak;f["kinds"]=kinds;f["twists"]=twists;f["nokit"]=won&&m.healed==0?1:0;f["cured"]=cure?1:0;f["spotless"]=cure&&m.bites==0?1:0;
        f["calm"]=cure&&q.infection!=null&&q.infection.peak<=40?1:0;f["saved"]=cure&&q.crisis?1:0;f["guards"]=won&&q!=null&&q.quest.goal=="defend"?1:0;f["hunts"]=won&&q!=null&&q.quest.mode=="bosshunt"?1:0;
        return f;
    }
    public int Count(string stat){
        if(stat=="kills")return kills;if(stat=="xp")return xp;if(stat=="guns")return guns.Count+1;if(stat=="missions"){int n=0;foreach(Medal m in medals)if(m.stars>0)n++;return n;}
        if(stat=="species")return Kinds("met:");if(stat=="types")return Kinds("twist:");
        if(stat=="weeks")return life==null?0:giftStep/life.week.Length;
        foreach(Tally t in tally)if(t.id==stat)return t.n;return 0;
    }
    // Every honour is paid once.
    List<Honour> Honours(){
        var got=new List<Honour>();foreach(Honour h in life.honours)if(!honours.Contains(h.id)&&Count(h.stat)>=h.need){honours.Add(h.id);wallet.Move(Wallet.Honour,h.coins,"honour",h.id,null,true,DateTime.MinValue,0);got.Add(h);}
        return got;
    }
    public bool Holds(Title t){return xp>=t.xp&&kills>=t.kills&&Count("bosses")>=t.bosses;}
    public int Career(){int n=0;while(n+1<life.titles.Length&&Holds(life.titles[n+1]))n++;return n;}
    // ---------- a day ----------
    // Three tasks that this player can do today. The same day gives the same ones; a clock that was put back gives nothing new.
    public bool Dawn(DateTime now){bool a=Morning(now),b=Monday(now);return a||b;}
    bool Morning(DateTime now){
        int day=Life.Day(now);if(day<=today&&duties.Count>0||day<today)return false;
        var random=new Random(day*7919+17);var list=new List<Errand>(life.duties);duties.Clear();var used=new HashSet<string>();
        Fest f=life.Today(now);
        if(f!=null&&f.duty!=null)Assign(life.Find(f.duty),random,used);
        for(int tier=1;tier<=3&&duties.Count<3;tier++){
            var some=list.FindAll(e=>e.tier==tier);int had=duties.Count;
            if(had>0&&life.Find(duties[0].id).tier==tier&&f!=null&&f.duty==duties[0].id)continue;      // the task of the day of a season is one of them
            while(duties.Count==had&&some.Count>0){int i=random.Next(some.Count);Errand e=some[i];some.RemoveAt(i);list.Remove(e);Assign(e,random,used);}
        }
        while(duties.Count<3&&list.Count>0){int i=random.Next(list.Count);Errand e=list[i];list.RemoveAt(i);Assign(e,random,used);}
        today=day;allPaid=false;return true;
    }
    // Two trials of a week, in turn. A clock that was put back gives nothing again.
    bool Monday(DateTime now){
        int n=Life.Week(now);if(life.trials==null||life.trials.Length==0||n<week||n==week&&trials.Count>0)return false;
        trials.Clear();week=n;var bosses=new List<Errand>();var others=new List<Errand>();foreach(Errand e in life.trials)(e.boss?bosses:others).Add(e);int turn=Math.Max(0,n);
        Func<Errand,bool> can=e=>string.IsNullOrEmpty(e.after)||Stars(e.after)>0||e.beast!=null&&e.beast!=""&&Opened(e.beast);
        if(bosses.Count>0&&can(bosses[turn%bosses.Count]))trials.Add(new Duty{id=bosses[turn%bosses.Count].id});
        for(int i=0;i<others.Count&&trials.Count<2;i++){Errand e=others[(turn+i)%others.Count];if(can(e))trials.Add(new Duty{id=e.id});}
        return true;
    }
    // The boss of the week in its mode: a copy, the mode itself stays as it is.
    public Quest Special(Quest q){
        if(life!=null)foreach(Duty d in trials){Errand e=life.Find(d.id);if(e!=null&&e.boss&&e.champion>0&&e.mode==q.mode&&(string.IsNullOrEmpty(e.beast)||Opened(e.beast)))return q.With(e.champion);}
        return q;
    }
    void Assign(Errand e,Random random,HashSet<string> used){
        if(e==null||used.Contains(e.stat)||e.duel&&!life.duel||!string.IsNullOrEmpty(e.after)&&Stars(e.after)==0)return;
        string g=null;if(e.gun){g=guns.Count==0?"LK-W00":random.Next(guns.Count+1)==0?"LK-W00":guns[random.Next(guns.Count)];}
        used.Add(e.stat);duties.Add(new Duty{id=e.id,gun=g});
    }
    void Work(Dictionary<string,int> f,int[] byGun,string run,Income got){
        Work(trials,"week "+week,got.trials,f,byGun,run,got);Work(duties,"day "+today,got.duties,f,byGun,run,got);
        if(allPaid||duties.Count<3)return;foreach(Duty d in duties)if(!d.paid)return;
        allPaid=got.all=true;wallet.Move(Wallet.Task,life.allDuties,"day "+today,"all",run,false,DateTime.MinValue,0);got.coins+=life.allDuties;
    }
    void Work(List<Duty> list,string when,List<Duty> done,Dictionary<string,int> f,int[] byGun,string run,Income got){
        foreach(Duty d in list){
            Errand e=life.Find(d.id);if(d.paid||e==null)continue;int n;
            if(e.gun){int g=Story.Gun(d.gun);n=byGun!=null&&g>=0&&g<byGun.Length?byGun[g]:0;}else f.TryGetValue(e.stat,out n);
            d.have=Math.Min(e.need,e.most?Math.Max(d.have,n):d.have+n);
            if(d.have>=e.need){d.paid=true;wallet.Move(Wallet.Task,e.coins,when,e.id,run,false,DateTime.MinValue,0);got.coins+=e.coins;xp+=e.xp;got.tasks+=e.xp;got.total+=e.xp;done.Add(d);}
        }
    }
    // The present of a day. A missed day loses nothing: the next present is simply taken later.
    public bool CanGift(DateTime now){return life!=null&&(giftStep==0||Life.Day(now)>giftDay);}
    public Present Next(){return life.week[giftStep%life.week.Length];}
    public Present Gift(DateTime now,Shop shop){
        if(!CanGift(now))return null;
        Present p=Next();giftDay=Life.Day(now);giftStep++;
        if(p.coins>0)wallet.Move(Wallet.Gift,p.coins,"day "+giftDay,"present",giftStep.ToString(),true,now,shop.economy.version);
        xp+=p.xp;if(p.kits>0){pack=Math.Max(pack,Math.Min(PackMost,pack+p.kits));moved++;}tickets+=p.tickets;Honours();title=Math.Max(title,Career());return p;
    }
    // ---------- kicks and medkits ----------
    // The first stock of an account, once in its life, on top of what an old player has. The mark lives in the wallet, so neither a new version nor a joined save gives it again.
    public const int Start=3;
    void Begin(){
        if(wallet.Done(Wallet.Gift+":stock:1"))return;wallet.Mark(Wallet.Gift,"stock","1");
        pack=Math.Max(pack,Math.Min(PackMost,pack+Start));kicks=Math.Max(kicks,Math.Min(PackMost,kicks+Start));moved++;
    }
    public int Stock(string kind){return kind=="kick"?kicks:kind=="kit"?pack:0;}
    void Put(string kind){if(kind=="kick")kicks++;else pack++;moved++;}
    public bool Supply(Shop shop,string kind){
        int cost=shop.economy.Supply(kind);if(cost<=0||Stock(kind)>=PackMost||cost>Coins||!wallet.Move(Wallet.Supply,-cost,"shop",kind,null,false,DateTime.MinValue,shop.economy.version))return false;
        Put(kind);return true;
    }
    // A game sees both stocks and takes nothing at its beginning. What it has really used is paid by Charge at once.
    public void Equip(Match m){if(m.campaign){Charge(m);m.Bring(pack,kicks);}}
    public bool Charge(Match m){
        if(m==null||m.owedFeet==0&&m.owedKits==0)return false;
        pack=Math.Max(0,pack-m.owedKits);kicks=Math.Max(0,kicks-m.owedFeet);m.owedFeet=m.owedKits=0;moved++;return true;
    }
    // ---------- videos and purchases (Core/Deals.cs) ----------
    public const int PackMost=9;
    // How many times a video may still be watched today. A clock that was put back opens no new day.
    public int VideosLeft(Economy e,string kind,DateTime now){
        AdKind a=e.Ad(kind);if(a==null)return 0;
        int day=Life.Day(now);if(day>videos.day)return a.most;
        int n=0;foreach(string s in videos.seen)if(s==kind)n++;
        return a.coins>0&&videos.coins>=e.adMost?0:Math.Max(0,a.most-n);
    }
    // What a video of this kind gives now; the player sees this number before it starts. base: the reward it is added to.
    public int VideoCoins(Economy e,string kind,int basis){AdKind a=e.Ad(kind);return a==null?0:kind=="shop"?a.coins:Math.Max(0,Math.Min(a.coins,basis));}
    // The same token is paid once, whatever the network of the advertiser reports again.
    public bool Grant(Economy e,string kind,string token,int coins,DateTime now){
        AdKind a=e.Ad(kind);if(a==null||string.IsNullOrEmpty(token)||grants.Contains(token)||coins<0||coins>a.coins||a.coins>0&&coins==0||VideosLeft(e,kind,now)<=0)return false;
        bool supply=kind=="kit"||kind=="kick";if(supply&&Stock(kind)>=PackMost)return false;
        int day=Life.Day(now);if(day>videos.day){videos.day=day;videos.coins=0;videos.seen.Clear();}
        if(videos.coins+coins>e.adMost)return false;
        grants.Add(token);while(grants.Count>60)grants.RemoveAt(0);
        videos.seen.Add(kind);videos.coins+=coins;
        if(coins>0)wallet.Move(Wallet.Ad,coins,kind,null,token,false,now,e.version);
        if(supply)Put(kind);
        return true;
    }
    // A duel is paid only when it is switched on and the server itself has named the result.
    public int Duel(Economy e,string match,int result,bool confirmed,DateTime now){
        if(!e.duelPaid||!confirmed||string.IsNullOrEmpty(match)||runs.Contains(match))return 0;
        int day=Life.Day(now),had=0;foreach(string g in grants)if(g.StartsWith("duel"+day+":"))had++;
        runs.Add(match);while(runs.Count>12)runs.RemoveAt(0);if(had>=e.duelDay)return 0;
        grants.Add("duel"+day+":"+match);while(grants.Count>60)grants.RemoveAt(0);
        int n=result>0?e.duelWin:result<0?e.duelLoss:e.duelDraw;return wallet.Move(Wallet.Duel,n,"duel",null,match,false,now,e.version)?n:0;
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
    // a is the save of this phone: its purse goes on to be the one that is used here.
    public static Progress Merge(Progress a,Progress b){
        bool first=a.xp!=b.xp?a.xp>b.xp:a.kills>=b.kills;a.Begin();b.Begin();Progress m=first?a:b,o=first?b:a;string phone=a.wallet.phone;
        m.wallet.Join(o.wallet);if(!string.IsNullOrEmpty(phone))m.wallet.phone=phone;Join(m.skins,o.skins);
        if(o.videos.day>m.videos.day)m.videos=o.videos;else if(o.videos.day==m.videos.day&&o.videos.seen.Count>m.videos.seen.Count)m.videos=o.videos;
        if(o.payDay>m.payDay||o.payDay==m.payDay&&o.dayCoins>m.dayCoins){m.payDay=o.payDay;m.dayCoins=o.dayCoins;}
        m.xp=Math.Max(m.xp,o.xp);m.bonus=Math.Max(m.bonus,o.bonus);m.spent=Math.Max(m.spent,o.spent);
        m.kills=Math.Max(m.kills,o.kills);m.sick=Math.Max(m.sick,o.sick);m.hard=Math.Max(m.hard,o.hard);m.title=Math.Max(m.title,o.title);
        Join(m.guns,o.guns);Join(m.firsts,o.firsts);Join(m.honours,o.honours);Join(m.runs,o.runs);Join(m.grants,o.grants);Join(m.gloves,o.gloves);if(string.IsNullOrEmpty(m.glove))m.glove=o.glove;if(string.IsNullOrEmpty(m.second))m.second=o.second;
        foreach(Medal d in o.medals){Medal x=m.Of(d.id);if(x==null)m.medals.Add(d);else{x.stars=Math.Max(x.stars,d.stars);x.best=Math.Max(x.best,d.best);x.plays=Math.Max(x.plays,d.plays);}}
        foreach(Tune t in o.tunes){Tune x=m.tunes.Find(y=>y.gun==t.gun&&y.part==t.part);if(x==null)m.tunes.Add(t);else x.level=Math.Max(x.level,t.level);}
        foreach(Look l in o.looks)if(!m.looks.Exists(y=>y.gun==l.gun))m.looks.Add(l);
        foreach(Tally t in o.tally){Tally x=m.tally.Find(y=>y.id==t.id);if(x==null)m.tally.Add(t);else x.n=Math.Max(x.n,t.n);}
        foreach(Mark r in o.marks){Mark x=m.Of(r.id,true);x.score=Math.Max(x.score,r.score);x.seconds=Math.Max(x.seconds,r.seconds);x.waves=Math.Max(x.waves,r.waves);x.plays=Math.Max(x.plays,r.plays);}
        foreach(Deal d in o.deals){Deal x=m.deals.Find(y=>y.id==d.id);if(x==null)m.deals.Add(d);else x.refunded|=d.refunded;}
        if(o.today>m.today){m.today=o.today;m.duties=o.duties;m.allPaid=o.allPaid;}else if(o.today==m.today)m.allPaid|=o.allPaid;
        if(o.week>m.week){m.week=o.week;m.trials=o.trials;}else if(o.week==m.week)foreach(Duty d in o.trials){Duty x=m.trials.Find(y=>y.id==d.id);if(x!=null){x.have=Math.Max(x.have,d.have);x.paid|=d.paid;}}
        // The stocks of the save in which they have changed more often: what has been used does not come back.
        if(o.moved>m.moved||o.moved==m.moved&&o.giftStep>m.giftStep){m.pack=o.pack;m.kicks=o.kicks;m.moved=o.moved;}
        if(o.giftStep>m.giftStep){m.giftStep=o.giftStep;m.tickets=o.tickets;}
        m.giftDay=Math.Max(m.giftDay,o.giftDay);return m;
    }
    static void Join(List<string> to,List<string> from){foreach(string s in from)if(!to.Contains(s))to.Add(s);}
    // ---------- the workshop ----------
    public int Level(int weapon,string part){string id=Story.Id(weapon);foreach(Tune t in tunes)if(t.gun==id&&t.part==part)return t.level;return 0;}
    // The price of the next level; -1 when there is none.
    public int Price(Shop shop,int weapon,string part){return shop.Cost(weapon,part,Level(weapon,part));}
    // A weapon for coins: in any order, once, for ever.
    public bool Buy(Story story,Shop shop,int weapon){
        Ware w=shop.Of(weapon);if(w==null||w.price<=0||Has(story,weapon)||w.price>Coins)return false;
        if(!wallet.Move(Wallet.Weapon,-w.price,"shop",w.gun,null,true,DateTime.MinValue,shop.economy.version))return false;
        guns.Add(w.gun);return true;
    }
    // from: the level the player has seen on the screen. A second tap on the same button asks for the same level and buys nothing.
    public bool Buy(Story story,Shop shop,Emitter raw,int weapon,string part,int from){
        int cost=Price(shop,weapon,part);
        bool free=tickets>0&&cost>Coins;
        if(cost<=0||from!=Level(weapon,part)||cost>Coins&&!free||!Has(story,weapon)||Array.IndexOf(Shop.Lines(raw),part)<0)return false;
        string id=Story.Id(weapon);if(free)tickets--;else if(!wallet.Move(Wallet.Upgrade,-cost,"shop",id+":"+part,(from+1).ToString(),true,DateTime.MinValue,shop.economy.version))return false;
        foreach(Tune t in tunes)if(t.gun==id&&t.part==part){t.level++;return true;}
        tunes.Add(new Tune{gun=id,part=part,level=1});return true;
    }
    public Emitter Tuned(Shop shop,Emitter raw,int weapon){return shop.Tune(raw,part=>Level(weapon,part));}
    // ---------- paints ----------
    public int Reached(Skin s){return Reached(s.goal);}
    public int Reached(string goal){
        if(goal=="kills")return kills;if(goal=="sick")return sick;if(goal=="hard")return hard;if(goal=="stars")return AllStars;
        if(goal!=null&&goal.StartsWith("chapter")){int n=0;foreach(Medal m in medals)if(m.stars>0&&m.id.StartsWith(goal.Substring(7)+"-"))n++;return n;}
        return string.IsNullOrEmpty(goal)?0:Count(goal);
    }
    public bool Owns(Skin s,int weapon){return s!=null&&(s.price<=0||skins.Contains("*:"+s.id)||skins.Contains(Story.Id(weapon)+":"+s.id));}
    // A legendary paint also asks for a deed.
    public bool Worthy(Skin s){return s!=null&&(!s.deed||Reached(s)>=s.need);}
    public bool Buy(Story story,Shop shop,int weapon,string skin){
        Skin s=shop.Paint(skin);if(s==null||Owns(s,weapon)||!Worthy(s)||!Has(story,weapon)||s.price>Coins)return false;
        string id=Story.Id(weapon)+":"+s.id;if(!wallet.Move(Wallet.Skin,-s.price,"shop",id,null,true,DateTime.MinValue,shop.economy.version))return false;
        skins.Add(id);return true;
    }
    public string Skin(Shop shop,int weapon){
        string id=Story.Id(weapon);foreach(Look l in looks)if(l.gun==id&&Owns(shop.Paint(l.skin),weapon))return l.skin;
        return shop.skins[0].id;
    }
    public bool Wear(Story story,Shop shop,int weapon,string skin){
        if(!Has(story,weapon)||!Owns(shop.Paint(skin),weapon))return false;
        string id=Story.Id(weapon);looks.RemoveAll(l=>l.gun==id);looks.Add(new Look{gun=id,skin=skin});return true;
    }

    // ---------- gloves ----------
    public bool Earned(Glove g){return g!=null&&(g.cost>0?gloves.Contains(g.id):Reached(g.goal)>=g.need);}
    // The number of the gloves on the hands; 0 is bare. Closed or unknown ones are never shown.
    public int Glove(Shop shop){for(int i=1;shop.gloves!=null&&i<shop.gloves.Length;i++)if(shop.gloves[i].id==glove&&Earned(shop.gloves[i]))return i;return 0;}
    public bool PutOn(Shop shop,string id){Glove g=shop.Hand(id);if(!Earned(g))return false;glove=id;return true;}
    // A second tap buys nothing: gloves that belong to the player have no price any more.
    public bool Buy(Shop shop,string id){Glove g=shop.Hand(id);if(g==null||g.cost<=0||Earned(g)||g.cost>Coins||!wallet.Move(Wallet.Glove,-g.cost,"shop",id,null,true,DateTime.MinValue,shop.economy.version))return false;gloves.Add(id);return true;}

    // ---------- the file ----------
    public bool Sound { get {
        if(version<1||xp<0||spent<0||bonus<0||pack<0||kicks<0||tickets<0||giftStep<0||medals==null)return false;
        foreach(Medal d in medals)if(d==null||string.IsNullOrEmpty(d.id)||d.stars<0||d.stars>3||d.best<0)return false;
        if(guns==null)guns=new List<string>();if(firsts==null)firsts=new List<string>();if(runs==null)runs=new List<string>();
        if(tunes==null)tunes=new List<Tune>();if(looks==null)looks=new List<Look>();
        guns.RemoveAll(g=>Story.Gun(g)<0);looks.RemoveAll(l=>l==null||Story.Gun(l.gun)<0||l.skin==null);
        foreach(Tune t in tunes)if(t==null||Story.Gun(t.gun)<0||t.part==null||t.level<0||t.level>3)return false;
        if(tally==null)tally=new List<Tally>();if(honours==null)honours=new List<string>();if(marks==null)marks=new List<Mark>();if(duties==null)duties=new List<Duty>();if(trials==null)trials=new List<Duty>();trials.RemoveAll(t=>t==null||t.id==null);if(grants==null)grants=new List<string>();if(gloves==null)gloves=new List<string>();if(deals==null)deals=new List<Deal>();
        tally.RemoveAll(t=>t==null||t.id==null||t.n<0);marks.RemoveAll(t=>t==null||t.id==null);duties.RemoveAll(t=>t==null||t.id==null);deals.RemoveAll(t=>t==null||t.id==null);
        if(skins==null)skins=new List<string>();if(videos==null)videos=new AdDay();if(videos.seen==null)videos.seen=new List<string>();if(wallet==null)wallet=new Wallet();
        return wallet.Sound&&(version>=5||(long)spent<=(long)xp+bonus);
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
