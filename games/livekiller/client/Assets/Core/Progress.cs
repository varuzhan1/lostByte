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
public class Income { public int kills,rooms,bonus,goal,first,total; public bool record,fresh; public List<int> guns=new List<int>(); }
// What the player has reached. It stays on the device and holds no pictures, maps or places of the flat.
[Serializable]
public class Progress {
    // 1: missions and experience; 2: the chosen weapon; 3: rights, improvements, paints. An older file is read and moved over.
    public const int Version=3;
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
    [NonSerialized] public bool frozen;                 // the file was written by a newer version: it is read but never overwritten
    [NonSerialized] bool spare;                         // the main file was broken: it must not replace the good copy
    public int Points { get { return Math.Max(0,xp-spent); } }

    public bool Has(Story story,int weapon){return weapon==Story.Gun(story.first)||weapon>=0&&guns.Contains(Story.Id(weapon));}
    public int Arsenal(Story story,int weapons){int n=0;for(int i=0;i<weapons;i++)if(Has(story,i))n++;return n;}
    // Opens everything the experience has reached. Nothing is ever closed. Returns the new ones, the cheapest first.
    public List<int> Reach(Shop shop){
        var list=new List<Gate>(shop.gates);list.Sort((a,b)=>a.xp.CompareTo(b.xp));var fresh=new List<int>();
        foreach(Gate g in list)if(xp>=g.xp&&Story.Gun(g.gun)>=0&&!guns.Contains(g.gun)){guns.Add(g.gun);fresh.Add(Story.Gun(g.gun));}
        return fresh;
    }
    // Once after loading: the weapons of the old rule first (a won mission gave its weapon), then the thresholds.
    public void Settle(Story story,Shop shop){
        if(version<3){
            foreach(Quest q in story.quests)if(Stars(q.id)>0){
                if(Story.Gun(q.unlock)>=0&&!guns.Contains(q.unlock))guns.Add(q.unlock);
                if(!firsts.Contains(q.id))firsts.Add(q.id);
            }
        }
        version=Version;Reach(shop);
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
    public Income Add(Match m,Shop shop){
        var got=new Income();if(m==null||!m.campaign||runs.Contains(m.run))return got;
        runs.Add(m.run);while(runs.Count>12)runs.RemoveAt(0);
        got.fresh=true;got.kills=m.KillXp;got.bonus=m.BonusXp;kills+=m.kills;sick+=m.sickKills;
        var q=m as Mission;
        if(q!=null){
            Medal d=Of(q.quest.id);if(d==null){d=new Medal{id=q.quest.id};medals.Add(d);}
            d.plays++;got.record=q.score>d.best;d.best=Math.Max(d.best,q.score);d.stars=Math.Max(d.stars,q.Stars);
            got.rooms=q.RoomXp;got.goal=q.GoalXp;
            if(q.outcome==1){
                if(!firsts.Contains(q.quest.id)){firsts.Add(q.quest.id);got.first=q.FirstXp;}
                if(q.grade==q.rules.grades[q.rules.grades.Length-1])hard++;
            }
        }
        got.total=got.kills+got.bonus+got.rooms+got.goal+got.first;xp+=got.total;got.guns=Reach(shop);return got;
    }
    // ---------- the workshop ----------
    public int Level(int weapon,string part){string id=Story.Id(weapon);foreach(Tune t in tunes)if(t.gun==id&&t.part==part)return t.level;return 0;}
    // The price of the next level; -1 when there is none.
    public int Price(Shop shop,int weapon,string part){Part p=shop.Find(part);int n=Level(weapon,part);return p==null||n>=p.cost.Length?-1:p.cost[n];}
    // from: the level the player has seen on the screen. A second tap on the same button asks for the same level and buys nothing.
    public bool Buy(Story story,Shop shop,Emitter raw,int weapon,string part,int from){
        int cost=Price(shop,weapon,part);
        if(cost<=0||from!=Level(weapon,part)||cost>Points||!Has(story,weapon)||Array.IndexOf(Shop.Lines(raw),part)<0)return false;
        string id=Story.Id(weapon);spent+=cost;
        foreach(Tune t in tunes)if(t.gun==id&&t.part==part){t.level++;return true;}
        tunes.Add(new Tune{gun=id,part=part,level=1});return true;
    }
    public Emitter Tuned(Shop shop,Emitter raw,int weapon){return shop.Tune(raw,part=>Level(weapon,part));}
    // ---------- paints ----------
    public int Reached(Skin s){
        if(s.goal=="kills")return kills;if(s.goal=="sick")return sick;if(s.goal=="hard")return hard;if(s.goal=="stars")return AllStars;
        if(s.goal=="chapter1"||s.goal=="chapter2"){int n=0;foreach(Medal m in medals)if(m.stars>0&&m.id.StartsWith(s.goal.Substring(7)+"-"))n++;return n;}
        return 0;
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
    bool Sound { get {
        if(version<1||xp<0||spent<0||medals==null)return false;
        foreach(Medal d in medals)if(d==null||string.IsNullOrEmpty(d.id)||d.stars<0||d.stars>3||d.best<0)return false;
        if(guns==null)guns=new List<string>();if(firsts==null)firsts=new List<string>();if(runs==null)runs=new List<string>();
        if(tunes==null)tunes=new List<Tune>();if(looks==null)looks=new List<Look>();
        guns.RemoveAll(g=>Story.Gun(g)<0);looks.RemoveAll(l=>l==null||Story.Gun(l.gun)<0||l.skin==null);
        foreach(Tune t in tunes)if(t==null||Story.Gun(t.gun)<0||t.part==null||t.level<0||t.level>3)return false;
        return spent<=xp;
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
                if(p!=null&&p.Sound){p.frozen=newer;p.spare=broken;return p;}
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
