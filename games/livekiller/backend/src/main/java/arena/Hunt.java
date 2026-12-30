package arena;

import com.fasterxml.jackson.annotation.JsonInclude;
import java.util.*;

/**
 * Duel "Fly Hunter": both phones get the same flies from one seed, every player hunts them in the own room.
 * The phone says "this shot has hit fly 7 at 12345 ms"; the server checks everything that can be checked without
 * a picture of the room: that the fly was there and alive, the pace of the shots, cartridges, the reload, the order.
 * It cannot know whether the aim itself was honest.
 */
final class Hunt extends Room {
    static final int SWATTER = 10, HIT = 10, KILL = 50, GOLD = 100, MOST = 5, STEP = 3;      // points as in Balance.json
    static final int[] HEALTH = {20,20,40,30};
    static final int[] KIT = {0,2,8,SWATTER};      // the same weapons for everybody, whatever has been bought in the campaign
    static final int SWING_FROM = 60, SWING_TO = 700, SWING_COOLDOWN = 550, SWING_POWER = 40, SWING_MOST = 4;
    static final int FLUSH = 8000;      // after a return: time to send what happened without a line
    record Target(int at, int kind, boolean gold, int angle) {}

    /** The same small generator as Core/Hunt.cs: only whole numbers, so both languages give the same flies. */
    static List<Target> plan(int seed, int length) {
        var list = new ArrayList<Target>();
        long s = seed & 0x7fffffffL;
        int at = 800;
        while (at < length-2500) {
            s = next(s); int k = (int)(s>>8)%9;
            s = next(s); boolean gold = (s>>8)%10 == 0;
            s = next(s); int angle = (int)((s>>8)%360);
            list.add(new Target(at, k<3 ? 0 : k<6 ? 1 : k<7 ? 2 : 3, gold, angle));
            s = next(s); at += 700+(int)((s>>8)%500);
        }
        return list;
    }
    private static long next(long s) { return (s*1103515245L+12345L) & 0x7fffffffL; }

    /** What is not shown is not sent: a name that is missing has the usual value 0, false or nothing. */
    @JsonInclude(JsonInclude.Include.NON_DEFAULT)
    record Seen(String code, Phase phase, Stage stage, boolean hunt, int me, int players, boolean ready, boolean enemyReady,
                boolean enemyOnline, boolean calibrated, boolean enemyCalibrated, String name, String enemyName,
                int score, int enemyScore, int kills, int enemyKills, int shots, int hits, int enemyShots, int enemyHits,
                int best, int enemyBest, int winner, String reason, int round, int seq, long serverMs, long startMs,
                int length, int seed, int ms, int[] kit, int enemyPing) {}

    static final class Hunter {
        int[] hp, ammo;
        int combo, best, kills, weapon, reloading, blow, ping, refused;
        long lastAt, nextAt, reloadAt = -1, swingAt = -1, backAt;
        boolean struck = true, done;
    }
    private final HuntRules set;
    private final Random random;
    final int length;
    final Hunter[] hunters = {new Hunter(), new Hunter()};
    List<Target> targets = List.of();
    int seed, version;
    long start;
    String reason;

    Hunt(String code, UUID host, long now, HuntRules set, int seconds, Random random) {
        super(code, host, now, null);
        this.set = set;
        this.random = random;
        length = seconds*1000;
        deadline = now+set.lobbyMs();
    }

    @Override void changed() { version++; }
    @Override int version() { return version; }

    @Override Object show(int slot, long now) {
        Seat p = seats[slot], o = seats[1-slot];
        Hunter a = hunters[slot], b = hunters[1-slot];
        return new Seen(code, phase, stage(), true, slot+1, seats[1].guest == null ? 1 : 2, p.ready, o.ready, o.online,
                p.calibrated, o.calibrated, p.name, o.name, p.score, o.score, a.kills, b.kills, p.shots, p.hits, o.shots, o.hits,
                a.best, b.best, winner, reason, round, p.seq, now, start, length, phase == Phase.LOBBY ? 0 : seed,
                (int)Math.max(0,deadline-now), phase == Phase.LOBBY ? KIT : null, b.ping);
    }
    private Stage stage() {
        return switch (phase) {
            case CLOSED -> Stage.CLOSED;
            case END -> seats[0].ready || seats[1].ready ? Stage.REMATCH_PENDING : Stage.MATCH_FINISHED;
            case COUNTDOWN -> Stage.COUNTDOWN;
            case PLAY, BREAK -> Stage.ROUND_ACTIVE;
            case LOBBY -> seats[1].guest == null ? Stage.WAITING_FOR_OPPONENT : !seats[0].online || !seats[1].online ? Stage.DISCONNECTED
                    : seats[0].calibrated && seats[1].calibrated ? Stage.READY : Stage.CALIBRATION;
        };
    }

    private void begin(long now) {
        if (phase != Phase.LOBBY) round++;
        match = UUID.randomUUID();
        seed = 1+random.nextInt(0x7ffffffe);
        targets = plan(seed, length);
        winner = 0;
        reason = null;
        for (int i = 0; i < 2; i++) {
            Seat p = seats[i];
            p.score = p.hits = p.shots = 0;
            p.ready = false;
            Hunter h = new Hunter();
            h.ping = hunters[i].ping;
            h.hp = targets.stream().mapToInt(t -> HEALTH[t.kind()]).toArray();
            h.ammo = Arrays.stream(DUEL).mapToInt(Weapon::magazine).toArray();
            hunters[i] = h;
        }
        phase = Phase.COUNTDOWN;
        start = deadline = now+set.countdownMs();
        changed();
    }
    private void end(int result, String why, long now) {
        winner = result;
        reason = why;
        phase = Phase.END;
        deadline = now+120000;
        pending = true;
        for (Seat p : seats) p.ready = false;
        changed();
    }
    private void count(long now) {
        int n = Integer.compare(seats[0].score, seats[1].score);
        if (n == 0) n = Integer.compare(hunters[0].kills, hunters[1].kills);
        end(n > 0 ? 1 : n < 0 ? 2 : 0, "time", now);
    }

    @Override void forfeit(int result, long now) {
        if (phase == Phase.PLAY || phase == Phase.COUNTDOWN) end(result, "left", now);
    }

    /** The clock never stops: a lost line gives no pause and no advantage. What happened meanwhile is sent after the return. */
    @Override void tick(long now) {
        if (phase == Phase.CLOSED) return;
        if (phase == Phase.COUNTDOWN && now >= deadline) { phase = Phase.PLAY; deadline = start+length; changed(); }
        if (phase == Phase.LOBBY || phase == Phase.COUNTDOWN || phase == Phase.PLAY) {
            int wait = phase == Phase.LOBBY ? set.lobbyMs() : set.reconnectMs();
            for (int i = 0; i < 2; i++) {
                Seat p = seats[i];
                if (p.guest == null || p.online || now-p.disconnected < wait) continue;
                if (phase == Phase.LOBBY) phase = Phase.CLOSED;
                else end(seats[1-i].online ? 2-i : 0, "lost", now);
                changed();
                return;
            }
        }
        if (phase == Phase.PLAY && now >= deadline) {
            boolean waits = false;
            for (int i = 0; i < 2; i++) if (!hunters[i].done && (!seats[i].online || now < deadline+set.graceMs() || now-hunters[i].backAt < FLUSH)) waits = true;
            if (!waits) count(now);
        } else if ((phase == Phase.LOBBY || phase == Phase.END) && now >= deadline) { phase = Phase.CLOSED; changed(); }
    }

    @Override void back(int slot, long now) { hunters[slot].backAt = now; changed(); }

    @Override boolean input(int slot, Command cmd, long now) {
        tick(now);
        Seat p = seats[slot], o = seats[1-slot];
        Hunter h = hunters[slot];
        if (!p.online) return false;
        if ("ping".equals(cmd.action())) { h.ping = Math.max(0,Math.min(9999,cmd.marker())); return true; }
        if (cmd.round() != round || cmd.seq() <= p.seq) return false;
        p.seq = cmd.seq();
        boolean lobby = phase == Phase.LOBBY || phase == Phase.END;
        switch (cmd.action()) {
            case "calibrate" -> {
                if (!lobby) return false;
                if (cmd.name() != null && cmd.name().matches("[\\p{L}\\p{N}_ .-]{1,16}")) p.name = cmd.name().strip();
                p.calibrated = true;
            }
            case "unready" -> { if (!lobby) return false; p.ready = false; }
            case "ready", "rematch" -> {
                if (!lobby || pending || !p.calibrated || !o.calibrated || !o.online) return false;
                p.ready = true;
                if (o.ready) begin(now);
            }
            case "done" -> { if (phase != Phase.PLAY || now < deadline-500) return false; h.done = true; tick(now); }
            case "fire", "slap", "reload", "swap" -> {
                boolean ok = phase == Phase.PLAY && act(p, h, cmd, now);
                if (!ok) h.refused++;
                changed();
                return ok;
            }
            default -> { return false; }
        }
        changed();
        return true;
    }

    private boolean act(Seat p, Hunter h, Command cmd, long now) {
        long at = cmd.at(), clock = now-start;
        // Not from the future, not after the end, never backwards, and late only as much as the line may be broken.
        long late = now-h.backAt < FLUSH ? set.reconnectMs()+FLUSH : 3000;
        if (at < 0 || at > length || at > clock+250 || at < clock-late || at < h.lastAt) return false;
        int w = cmd.weapon();
        boolean swing = w == SWATTER;
        if (Arrays.stream(KIT).noneMatch(k -> k == w)) return false;
        h.lastAt = at;
        if (h.reloadAt >= 0 && at >= h.reloadAt-set.slackMs()) {
            h.ammo[h.reloading] = DUEL[h.reloading].magazine();
            h.reloadAt = -1;
        }
        if (w != h.weapon) {      // another weapon in the hand: a reload that has not been finished gives nothing
            h.weapon = p.weapon = w;
            h.reloadAt = h.swingAt = -1;
        }
        switch (cmd.action()) {
            case "swap": return true;
            case "reload":
                if (swing || h.reloadAt >= 0 || h.ammo[w] >= DUEL[w].magazine()) return false;
                h.reloading = w;
                h.reloadAt = at+RELOAD_MS;
                return true;
            case "slap":
                if (!swing || h.swingAt < 0 || at-h.swingAt < SWING_FROM || at-h.swingAt > SWING_TO || h.blow >= SWING_MOST) return false;
                if (!alive(h, cmd.marker(), at)) return false;
                if (h.blow++ == 0) p.hits++;
                h.struck = true;
                land(p, h, cmd.marker()-1, SWING_POWER);
                return true;
            default:
                if (h.reloadAt >= 0 || at < h.nextAt-set.slackMs() || !swing && h.ammo[w] <= 0) return false;
                h.nextAt = Math.max(h.nextAt,at)+(swing ? SWING_COOLDOWN : DUEL[w].cooldown());
                if (!h.struck) { h.combo = 0; h.struck = true; }      // the last blow went into the air
                p.shots++;
                if (swing) { h.swingAt = at; h.blow = 0; h.struck = false; return cmd.marker() == 0; }
                h.ammo[w] -= DUEL[w].cost();
                if (cmd.marker() == 0) { h.combo = 0; return true; }
                if (!alive(h, cmd.marker(), at)) { h.combo = 0; return false; }
                p.hits++;
                land(p, h, cmd.marker()-1, DUEL[w].damage());
                return true;
        }
    }
    private boolean alive(Hunter h, int marker, long at) {
        int i = marker-1;
        return i >= 0 && i < h.hp.length && h.hp[i] > 0 && at >= targets.get(i).at()+250;      // a new fly cannot be hit in its first moments
    }
    private void land(Seat p, Hunter h, int i, int power) {
        h.combo++;
        h.best = Math.max(h.best,h.combo);
        h.hp[i] -= power;
        boolean dead = h.hp[i] <= 0;
        p.score += (HIT+(dead ? KILL+(targets.get(i).gold() ? GOLD : 0) : 0))*Math.min(MOST,1+h.combo/STEP);
        if (dead) h.kills++;
    }
}
