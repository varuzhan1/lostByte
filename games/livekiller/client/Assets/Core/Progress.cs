using System;
using System.IO;
using System.Collections.Generic;

namespace Rift {
[Serializable]
public class Medal { public string id; public int stars,best,plays; }
// What the player has reached in the story. Stays on the device.
[Serializable]
public class Progress {
    public const int Version=1;
    public int version;
    public int xp;
    public List<Medal> medals=new List<Medal>();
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
    // Returns true for a new best result.
    public bool Add(Mission m){
        Medal d=Of(m.quest.id);
        if(d==null){d=new Medal{id=m.quest.id};medals.Add(d);}
        d.plays++;xp+=m.Xp;
        bool better=m.score>d.best;
        d.best=Math.Max(d.best,m.score);d.stars=Math.Max(d.stars,m.Stars);
        return better;
    }
    bool Sound { get {
        if(version<1||version>Version||xp<0||medals==null)return false;
        foreach(Medal d in medals)if(d==null||string.IsNullOrEmpty(d.id)||d.stars<0||d.stars>3||d.best<0)return false;
        return true;
    }}
    // A broken file is replaced by the copy of the previous save, never by an error.
    public static Progress Load(string path,Func<string,Progress> read){
        foreach(string file in new[]{path,path+".bak"}){
            try{if(File.Exists(file)){Progress p=read(File.ReadAllText(file));if(p!=null&&p.Sound)return p;}}catch(Exception){}
        }
        return new Progress{version=Version};
    }
    public bool Save(string path,Func<Progress,string> write){
        try{
            version=Version;string fresh=path+".new";
            File.WriteAllText(fresh,write(this));
            if(File.Exists(path)){File.Copy(path,path+".bak",true);File.Delete(path);}
            File.Move(fresh,path);return true;
        }catch(Exception){return false;}
    }
}
}
