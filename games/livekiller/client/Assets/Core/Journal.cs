using System;
using System.Collections.Generic;

namespace Rift {
[Serializable]
public class Note { public string id,name,text; public long at; public int value; }
// What happened in the game, without a name, a place or a picture. It is kept only when the player allows it, and it stays on the phone:
// this version has no server to send it to. The oldest notes go first.
[Serializable]
public class Journal {
    public const int Most=400;
    public static readonly string[] Names={"first_run","ready","session","session_end","game","win","loss","grade","weapon","medkit","duty","honour","gift","video","video_reward","purchase","error"};
    public bool on;
    public List<Note> notes=new List<Note>();
    public bool Write(string name,DateTime now,int value=0,string text=""){
        if(!on||Array.IndexOf(Names,name)<0)return false;
        if(text!=null&&text.Length>60)text=text.Substring(0,60);
        notes.Add(new Note{id=Guid.NewGuid().ToString("N"),name=name,text=text??"",value=value,at=(long)(now-new DateTime(1970,1,1)).TotalSeconds});
        if(notes.Count>Most)notes.RemoveRange(0,notes.Count-Most);return true;
    }
    public void Allow(bool yes){on=yes;if(!yes)notes.Clear();}
}
}
