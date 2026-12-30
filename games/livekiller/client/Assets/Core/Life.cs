using System;
using System.Collections.Generic;

namespace Rift {
// What is special on some days: more golden or infected flies, more coins. Written in Resources/Life.json, no code is needed for a new one.
[Serializable]
public class Fest {
    public string id,en,ru;
    public int[] week;                     // days of the week, 0 is Sunday; empty: every day of the season
    public string from,to;                 // a season as "MM-dd", also over the end of a year; empty: always
    public double gold,sick,coins;         // extra shares of the flies; factor of the coins, 0 is the usual one
    public string duty;                    // a daily task that is always there on such a day
    public bool On(DateTime day){
        if(week!=null&&week.Length>0&&Array.IndexOf(week,(int)day.DayOfWeek)<0)return false;
        if(string.IsNullOrEmpty(from)||string.IsNullOrEmpty(to))return true;
        string d=day.ToString("MM-dd",System.Globalization.CultureInfo.InvariantCulture);
        bool a=string.CompareOrdinal(d,from)>=0,b=string.CompareOrdinal(d,to)<=0;
        return string.CompareOrdinal(from,to)<=0?a&&b:a||b;
    }
}
// One kind of a daily task. stat is a name from Progress.Facts.
[Serializable]
public class Errand {
    public string id,stat,en,ru,after;     // after: the mission that must have been won, otherwise the task cannot be done yet
    public int need,coins,xp;
    public bool most;                      // the best of one game counts, not the sum of all
    public bool gun;                       // with one of the weapons of the player
    public bool duel;                      // only while the network duel is on
}
[Serializable]
public class Present { public int coins,xp,kits,tickets,skin; }
[Serializable]
public class Honour { public string id,stat,en,ru; public int need,coins; }
[Serializable]
public class Title { public string id,en,ru; public int xp,kills,bosses; }
// Resources/Life.json: what makes a day different from the day before. All of it works without a network.
[Serializable]
public class Life {
    public Errand[] duties;
    public Present[] week;
    public Honour[] honours;
    public Title[] titles;
    public Fest[] fests;
    [NonSerialized] public int allDuties;          // coins for all the tasks of a day, from the economy
    [NonSerialized] public bool duel;
    public Errand Find(string id){foreach(Errand e in duties)if(e.id==id)return e;return null;}
    // Everything that is on today, as one.
    public Fest Today(DateTime day){
        Fest all=null;
        foreach(Fest f in fests)if(f.On(day)){
            if(all==null)all=new Fest{id=f.id,en=f.en,ru=f.ru,coins=1};else{all.id+="+"+f.id;all.en+=" · "+f.en;all.ru+=" · "+f.ru;}
            all.gold+=f.gold;all.sick+=f.sick;if(f.coins>0)all.coins*=f.coins;if(!string.IsNullOrEmpty(f.duty))all.duty=f.duty;
        }
        return all;
    }
    // The number of a day by the clock of the player.
    public static int Day(DateTime t){return (int)(t.Date-new DateTime(2026,1,1)).TotalDays;}
}
[Serializable]
public class Duty { public string id,gun; public int have; public bool paid; }
[Serializable]
public class Tally { public string id; public int n; }
[Serializable]
public class Mark { public string id; public int score,seconds,waves,plays; }
}
