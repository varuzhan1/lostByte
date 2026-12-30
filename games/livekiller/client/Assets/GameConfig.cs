using UnityEngine;
using Rift;

public class GameConfig:ScriptableObject {
    public string title="Shot Zone";
    public bool duel,diagnostics;      // duel: the older one with printed tags, only for checks
    public bool hunt,lan;              // the duel "Fly Hunter"; lan: its test server is a computer in the same Wi-Fi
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
    public string[] palette={"0C100E","1A211D","50CB48","31B438","FF6A4D","FFFFFF"};
}
