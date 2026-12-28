using System;

namespace Rift {
// The numbers of the game live in Resources/Balance.json. Change them there: no code has to be touched.
[Serializable]
public class Level {
    public int flies,active,attackers,bite;                 // to destroy, at the same time, biting together, health per bite
    public double spawnSeconds,speed,agility,dodgeSeconds;  // dodgeSeconds: pause between sudden darts, 0 means never
    public double near,far,attackSeconds;                   // metres from the player, pause between attacks
    public int[] mix;                                       // shares of the green, the striped and the blue fly
    public bool boss;                                       // the last fly of the level is the huge one
}
[Serializable]
public class Balance {
    public int hitPoints,killPoints,maxMultiplier,hitsPerStep;
    public int health,levelHeal,lowHealth;
    public double protectionSeconds,levelPauseSeconds,warnSeconds,lungeSpeed,reloadSeconds;
    public int trainingSeconds,trainingGoal;
    public int[] flyHealth;
    public double[] flySize;
    public Level[] levels;
}
}
