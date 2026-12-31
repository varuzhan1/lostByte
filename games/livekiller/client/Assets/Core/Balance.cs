using System;

namespace Rift {
// The numbers of the game live in Resources/Balance.json. Change them there: no code has to be touched.
[Serializable]
public class Level {
    public int flies,active,attackers,bite;                 // to destroy, at the same time, biting together, health per bite
    public double spawnSeconds,speed,agility,dodgeSeconds;  // dodgeSeconds: pause between sudden darts, 0 means never
    public double near,far,attackSeconds;                   // metres from the player, pause between attacks
    public int[] mix;                                       // shares of the house fly, the green one, the horsefly and the blue one
    public double around,close;                             // share of the circle around the player (0 is the whole one); how often a fly comes near
    public bool boss;                                       // the last fly of the level is the huge one
    public double angry,sick;                               // shares of the aggressive and of the infected flies
    public double special;                                  // share of the rare kinds below
    public int[] kinds;                                     // their weights: golden, armoured, medic, ghost, diver
    public double wild;                                     // share of the infected creatures that are no flies, see Beasts.cs
    public int[] breeds;                                    // their weights, in the order of Balance.breeds
    // The level of an endless game after so many waves. Every number has a border: the crowd stays small, a warning stays long enough.
    public Level Grow(int wave){
        var l=(Level)MemberwiseClone();int n=Math.Max(0,wave-1);
        l.active=Math.Min(7,active+n/3);l.attackers=Math.Min(3,attackers+n/5);
        l.speed=speed*Math.Min(1.7,1+.045*n);l.attackSeconds=Math.Max(2,attackSeconds/Math.Min(2,1+.07*n));l.spawnSeconds=Math.Max(.6,spawnSeconds/(1+.05*n));
        l.bite=(int)Math.Round(bite*Math.Min(10,1+.03*n+.006*n*n));           // this one ends every game at last
        l.angry=Math.Min(.4,angry+.02*n);l.sick=Math.Min(.3,sick+.015*n);l.special=Math.Min(.45,special+.025*n);if(wild>0)l.wild=Math.Min(.6,wild+.02*n);
        return l;
    }
    // The level of an infected room at this stage. The factors of the difficulty have already been counted.
    public Level Sick(Plague p,int stage){
        var l=(Level)MemberwiseClone();int i=stage-1;
        l.active=p.active[i];l.attackers=p.attackers[i];l.spawnSeconds=p.spawnSeconds[i];l.wild=p.wild[i];l.attackSeconds=Math.Max(2,p.attackSeconds[i]*attackSeconds/3);
        l.breeds=new int[12];Array.Copy(p.breeds,i*12,l.breeds,0,12);l.sick=Math.Min(.3,.04+.05*i);l.angry=Math.Min(.35,.06+.06*i);return l;
    }
    // The same level for the chosen difficulty. Whole numbers stay whole and never fall to nothing.
    public Level With(Grade g){
        var l=(Level)MemberwiseClone();
        l.flies=g.Count(flies);l.speed=speed*g.speed;l.special=special*g.special;l.attackSeconds=Math.Max(2,attackSeconds/g.attempts);
        l.bite=Math.Max(1,(int)Math.Round(bite*g.harm,MidpointRounding.AwayFromZero));
        return l;
    }
}
// The difficulty: chosen before a game and the same until its end.
[Serializable]
public class Grade {
    public string id,en,ru;
    public double flies,speed,attempts,harm,xp,special;             // factors of the numbers of a level and of the experience
    public int kitStart,kitRoom,streak;                     // medkits at the start and for a cleared room; hits in a row for the side goal
    public int Count(int n){return n<=0?n:Math.Max(1,(int)Math.Round(n*flies,MidpointRounding.AwayFromZero));}
}
// How a calm, an aggressive and an infected fly attack.
[Serializable]
public class Temper {
    public double warn,speed,range,harm,rest,will;          // seconds of warning, metres in a second, metres of reach, factor of a bite, seconds after it, how often it is chosen
    public int xp;
}
[Serializable]
public class Balance {
    public Grade[] grades;
    public Temper[] tempers;
    public Breed[] breeds;                                  // the twelve infected species, see Beasts.cs
    public Plague plague;                                   // the infection of the room, see Infection.cs
    public int kitHeal,kitMost,sickHealth;                  // health of one medkit, the largest stock
    public double reactSeconds,behindPart,returnSeconds;    // the shortest warning; how much longer from behind; quiet time after a pause
    public int xpNest,xpBoss,xpBonus,xpRoom,xpWave,mendHealth;
    public double mendSeconds;                              // a medic helps so often
    public Grade Middle { get { return grades[1]; } }
    public int hitPoints,killPoints,maxMultiplier,hitsPerStep;
    public int health,levelHeal,lowHealth;
    public double protectionSeconds,levelPauseSeconds,warnSeconds,lungeSpeed,reloadSeconds;
    public int trainingSeconds,trainingGoal;
    public int[] flyHealth;
    public double[] flySize;
    public Level[] levels;
}
}
