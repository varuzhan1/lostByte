using System;

namespace Rift {
// A purchase as the store has confirmed it. id is its number in the store.
[Serializable]
public class Deal { public string id,product; public bool refunded; }

// Videos that the player asks for. The game knows only this; a real network lives behind it in its own file.
// done is called once with true only after the network has confirmed the reward.
public interface IAds {
    bool Ready { get; }
    void Show(string token,Action<bool> done);
}
// Cosmetic things. Every report of the store, also a late, a repeated or a cancelled one, goes to Progress.Settle.
public interface IStore {
    bool Ready { get; }
    void Buy(string product,Action<Deal> done);      // null: cancelled or failed
    void Restore(Action<Deal> each);
}
// This build has neither: no button appears, nothing is loaded and nothing is asked.
public sealed class NoShop : IAds,IStore {
    public bool Ready { get { return false; } }
    public void Show(string token,Action<bool> done){done(false);}
    public void Buy(string product,Action<Deal> done){done(null);}
    public void Restore(Action<Deal> each){}
}
}
