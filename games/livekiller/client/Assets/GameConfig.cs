using UnityEngine;
using Rift;

public class GameConfig:ScriptableObject {
    public string title="LiveKiller";
    public bool duel,diagnostics;
    public string endpoint="",environment="test",build="1";
    // Always the values of the code: a saved asset must not bring back old weapons.
    [System.NonSerialized] public Emitter[] weapons=Emitter.Defaults();
    public string[] palette={"0B1018","101C2E","00E5FF","765CFF","FF7849","F1F6FF"};
}
