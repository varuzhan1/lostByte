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
    // The same level for the chosen difficulty. Whole numbers stay whole and never fall to nothing.
    public Level With(Grade g){
        var l=(Level)MemberwiseClone();
        l.flies=g.Count(flies);l.speed=speed*g.speed;l.attackSeconds=Math.Max(2,attackSeconds/g.attempts);
        l.bite=Math.Max(1,(int)Math.Round(bite*g.harm,MidpointRounding.AwayFromZero));
        return l;
    }
}
// The difficulty: chosen before a game and the same until its end.
[Serializable]
public class Grade {
    public string id,en,ru;
    public double flies,speed,attempts,harm,xp;             // factors of the numbers of a level and of the experience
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
    public int kitHeal,kitMost,sickHealth;                  // health of one medkit, the largest stock
    public double reactSeconds,behindPart,returnSeconds;    // the shortest warning; how much longer from behind; quiet time after a pause
    public int xpNest,xpBoss,xpBonus,xpRoom;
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
