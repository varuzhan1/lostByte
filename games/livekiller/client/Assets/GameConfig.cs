using UnityEngine;
using Rift;

public class GameConfig:ScriptableObject {
    public string title="Shot Zone";
    public bool duel,diagnostics;
    public bool cloud;      // saves and leaderboards on the server of endpoint; off until there is one
    // The relief of the room from a phone with LiDAR (Sensors/Spatial.cs), on since build 16. It has not been checked on such a phone yet.
    // Without LiDAR nothing changes: the found planes are used.
    public bool relief=true;
    public string endpoint="",environment="test",build="1";
    // Always the values of the code: a saved asset must not bring back old weapons.
    [System.NonSerialized] public Emitter[] weapons=Emitter.Arsenal();
    [System.NonSerialized] Balance numbers;
    // Resources/Balance.json: levels, points, health, reload time.
    public Balance balance {get{return numbers??(numbers=JsonUtility.FromJson<Balance>(Resources.Load<TextAsset>("Balance").text));}}
    public string[] palette={"15160D","2A2C1B","E8C573","A9B65C","F26B4B","FAF1D8"};
}
