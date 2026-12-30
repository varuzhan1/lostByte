package arena;

import com.fasterxml.jackson.annotation.JsonProperty;
import java.util.UUID;

class Room {
    enum Phase {LOBBY, COUNTDOWN, PLAY, BREAK, END, CLOSED}
    enum Stage {CREATED, WAITING_FOR_OPPONENT, CALIBRATION, READY, COUNTDOWN, ROUND_ACTIVE,
        ROUND_FINISHED, INTERMISSION, MATCH_FINISHED, REMATCH_PENDING, DISCONNECTED, CLOSED}

    record Command(@JsonProperty(required=true) String action, @JsonProperty(required=true) int round,
                   @JsonProperty(required=true) int seq, @JsonProperty(required=true) int weapon,
                   @JsonProperty(required=true) int marker, String name, long at) {
        Command(String action, int round, int seq, int weapon, int marker) {
            this(action, round, seq, weapon, marker, null, 0);
        }
    }
    record State(String code, Phase phase, int me, int players, boolean ready, boolean enemyReady,
                 int hp, int enemyHp, int energy, int score, int enemyScore, int winner,
                 int ms, int round, int seq, boolean enemyOnline, int shots, int hits,
                 boolean duel, Stage stage, long serverMs, int roundNumber, int wins, int enemyWins,
                 int roundWinner, int maxHp, int targetWins, boolean overtime, String history, int elapsedMs,
                 String name, String enemyName, boolean calibrated, boolean enemyCalibrated,
                 int weapon, int enemyWeapon, long enemyShotId, int reloadMs, int[] ammo) {}
    record Weapon(int damage, int cost, int cooldown, int magazine) {      // cost: energy, or cartridges of one press in a duel
        Weapon(int damage, int cost, int cooldown) { this(damage, cost, cooldown, 0); }
    }
    static final Weapon[] WEAPONS = {new Weapon(20,12,300), new Weapon(45,35,900), new Weapon(27,22,650)};

    // Index and balance match Emitter.Defaults. Convert from 120 Hz ticks, rounding up.
    private static Weapon emitter(int magazine, int damage, int ticks, int rounds) {
        return new Weapon(damage, rounds, (ticks*1000+119)/120, magazine);
    }
    static final int RELOAD_MS = 1600;     // reloadSeconds of the client, see Balance.json
    static final Weapon[] DUEL = {
        emitter(17,20,36,1), emitter(6,40,78,1), emitter(30,9,17,1), emitter(50,8,15,1),
        emitter(30,15,28,1), emitter(30,24,46,3), emitter(20,24,44,1), emitter(30,27,52,3),
        emitter(7,45,90,1), emitter(8,70,72,1)
    };

    static final class Seat {
        UUID guest;
        boolean online, ready, calibrated;
        int seq, score, hits, shots, hp = 100, energy = 100000, wins, weapon, reloading;
        final int[] ammo = new int[DUEL.length];
        long nextShot, disconnected, charging = -1, reloadAt = -1, shotId;
        String name = "";
        Seat(UUID guest, long now) {
            this.guest = guest;
            disconnected = now;
            load();
        }
        void load() { for (int i = 0; i < ammo.length; i++) ammo[i] = DUEL[i].magazine; }
        void reset(int health) {
            load();
            nextShot = 0;
            charging = reloadAt = -1;
            hp = health;
            energy = 100000;
            ready = false;
        }
    }

    final Seat[] seats;
    final String code;
    final DuelRules rules; // null for the original single-round protocol
    Phase phase = Phase.LOBBY;
    long deadline, last;
    int round = 1, winner;
    UUID match;
    boolean pending;
    private int roundNumber = 1, roundWinner;
    private String history = "";
    private long started, finished, pausedAt = -1, resolveAt = -1, breakStart;
    private boolean overtime;

    Room(String code, UUID host, long now) { this(code,host,now,null); }
    Room(String code, UUID host, long now, DuelRules rules) {
        this.code = code;
        this.rules = rules;
        seats = new Seat[]{new Seat(host, now), new Seat(null, now)};
        seats[0].hp = seats[1].hp = health();
        deadline = now + 300000;
    }

    // What other rules on the same rooms may change, see Hunt.
    void changed() {}
    int version() { return -1; }                         // -1: a new picture ten times a second
    Object show(int slot, long now) { return view(slot, now); }
    void back(int slot, long now) {}                     // the line of a player is there again

    int health() { return rules == null ? 100 : rules.health(); }
    private Stage stage(long now) {
        if (phase == Phase.CLOSED) return Stage.CLOSED;
        if (phase == Phase.END) return seats[0].ready || seats[1].ready ? Stage.REMATCH_PENDING : Stage.MATCH_FINISHED;
        if (phase == Phase.LOBBY && seats[1].guest == null)
            return seats[0].online ? Stage.WAITING_FOR_OPPONENT : Stage.CREATED;
        if (!seats[0].online || !seats[1].online) return Stage.DISCONNECTED;
        return switch (phase) {
            case LOBBY -> rules == null || seats[0].calibrated && seats[1].calibrated ? Stage.READY : Stage.CALIBRATION;
            case COUNTDOWN -> Stage.COUNTDOWN;
            case PLAY -> Stage.ROUND_ACTIVE;
            case BREAK -> now-breakStart < 1000 ? Stage.ROUND_FINISHED : Stage.INTERMISSION;
            default -> throw new IllegalStateException("Unexpected stage");
        };
    }

    State view(int slot, long now) {
        Seat p = seats[slot], other = seats[1-slot];
        long clock = pausedAt < 0 ? now : pausedAt;
        int elapsed = match == null ? 0 : (int)Math.max(0,(finished == 0 ? clock : finished)-started);
        return new State(code, phase, slot+1, seats[1].guest == null ? 1 : 2, p.ready, other.ready,
                p.hp, other.hp, p.energy/1000, p.score, other.score, winner,
                (int)Math.max(0, deadline-clock), round, p.seq, other.online, p.shots, p.hits,
                rules != null, stage(clock), now, roundNumber, p.wins, other.wins, roundWinner, health(),
                rules == null ? 1 : rules.target(), overtime, history, elapsed,
                p.name.isEmpty() ? "Player "+(slot+1) : p.name, other.name.isEmpty() ? "Player "+(2-slot) : other.name,
                p.calibrated, other.calibrated, p.weapon, other.weapon, other.shotId,
                p.reloadAt < 0 ? 0 : (int)Math.max(0, p.reloadAt-clock), rules == null ? null : p.ammo.clone());
    }

    private void prepare(long now, boolean newMatch) {
        if (phase != Phase.LOBBY) round++;
        if (newMatch) {
            match = UUID.randomUUID();
            history = "";
            overtime = false;
            roundNumber = 1;
            winner = 0;
            finished = 0;
            for (Seat p : seats) p.wins = p.score = p.hits = p.shots = 0;
        } else {
            overtime = roundWinner == 0;
            if (!overtime) roundNumber++;
        }
        phase = Phase.COUNTDOWN;
        roundWinner = 0;
        deadline = now + (rules == null ? 3000 : rules.countdownMs());
        if (newMatch) started = deadline;
        for (Seat seat : seats) seat.reset(health());
    }

    private void finish(int result, long now) {
        winner = result;
        phase = Phase.END;
        deadline = now + 120000;
        pending = true;
        finished = now;
        pausedAt = resolveAt = -1;
        for (Seat seat : seats) seat.ready = false;
    }

    private void resolve(long now) {
        resolveAt = -1;
        roundWinner = Integer.compare(seats[0].hp, seats[1].hp);
        if (roundWinner < 0) roundWinner = 2;
        if (roundWinner != 0) seats[roundWinner-1].wins++;
        history += (history.isEmpty() ? "" : ",") + roundWinner;
        if (rules == null || roundWinner != 0 && seats[roundWinner-1].wins >= rules.target()) {
            finish(roundWinner, now);
        } else if (history.length() >= 127) {
            // Bound pathological all-draw sessions and the size of each websocket snapshot.
            finish(0, now);
        } else {
            phase = Phase.BREAK;
            breakStart = now;
            deadline = now + rules.breakMs() - rules.countdownMs();
        }
    }

    void forfeit(int result, long now) {
        if (phase == Phase.PLAY || rules != null && (phase == Phase.BREAK || phase == Phase.COUNTDOWN)) {
            if (phase != Phase.BREAK) {
                roundWinner = result;
                history += (history.isEmpty() ? "" : ",") + result;
                if (result != 0) seats[result-1].wins++;
            }
            finish(result, pausedAt >= 0 ? pausedAt : now);
            deadline = now + 120000;
        } else if (phase == Phase.LOBBY) phase = Phase.CLOSED;
    }

    // Stop the game clock while a client recovers. A lost connection cannot extend the
    // room indefinitely: the disconnected seat has a bounded reconnect window.
    private boolean disconnected(long now) {
        if (phase == Phase.END) return false;
        boolean offline = false;
        for (int i = 0; i < 2; i++) {
            Seat seat = seats[i];
            if (seat.guest == null || seat.online) continue;
            offline = true;
            if (now-seat.disconnected >= (rules == null ? 15000 : rules.reconnectMs())) {
                forfeit(seats[1-i].online ? 2-i : 0, now);
                if (phase != Phase.END) phase = Phase.CLOSED;
                return true;
            }
        }
        if (rules == null || phase == Phase.LOBBY) return false;
        if (offline && pausedAt < 0) {
            pausedAt = now;
            for (Seat seat : seats) seat.charging = -1;
        } else if (!offline && pausedAt >= 0) {
            long pause = now-pausedAt;
            deadline += pause;
            last += pause;
            started += pause;
            breakStart += pause;
            for (Seat seat : seats) {
                seat.nextShot += pause;
                if (seat.reloadAt >= 0) seat.reloadAt += pause;
            }
            pausedAt = -1;
        }
        return offline;
    }

    void tick(long now) {
        if (phase == Phase.CLOSED) return;
        if (resolveAt >= 0 && now >= resolveAt) resolve(resolveAt);
        if (disconnected(now)) return;
        if (phase == Phase.BREAK && now >= deadline) prepare(deadline,false);
        if (phase == Phase.COUNTDOWN && now >= deadline) {
            phase = Phase.PLAY;
            last = deadline;
            deadline += rules == null ? 90000 : overtime ? rules.overtimeMs() : rules.roundMs();
        }
        if (phase == Phase.PLAY) {
            for (Seat p : seats) {
                if (rules == null) p.energy = (int)Math.min(100000, p.energy + 12 * (now-last));
                if (p.reloadAt >= 0 && now >= p.reloadAt) {
                    p.ammo[p.reloading] = DUEL[p.reloading].magazine;
                    p.reloadAt = -1;
                }
            }
            last = now;
            if (now >= deadline) resolve(now);
        } else if (now >= deadline) phase = Phase.CLOSED;
    }

    boolean input(int slot, Command cmd, long now) {
        int had = seats[slot].seq;
        apply(slot, cmd, now);
        return seats[slot].seq != had;
    }
    private void apply(int slot, Command cmd, long now) {
        tick(now);
        Seat p = seats[slot], other = seats[1-slot];
        if (!p.online || cmd.round != round || cmd.seq <= p.seq || cmd.seq <= 0) return;
        p.seq = cmd.seq;
        if (rules != null && "calibrate".equals(cmd.action) && (phase == Phase.LOBBY || phase == Phase.END)
                && cmd.weapon >= 0 && cmd.weapon < DUEL.length) {
            if (cmd.name != null && cmd.name.matches("[\\p{L}\\p{N}_ .-]{1,16}")) p.name = cmd.name.strip();
            p.weapon = cmd.weapon;
            p.calibrated = true;
            p.ready = false;
            return;
        }
        if ("unready".equals(cmd.action) && (phase == Phase.LOBBY || phase == Phase.END)) {
            p.ready = false;
            return;
        }
        if (("ready".equals(cmd.action) && (phase == Phase.LOBBY || phase == Phase.END)
                || "rematch".equals(cmd.action) && phase == Phase.END) && !pending) {
            if (rules != null && (!p.calibrated || !other.calibrated || !other.online)) return;
            p.ready = true;
            if (other.ready && other.online) prepare(now,true);
            return;
        }
        Weapon[] guns = rules == null ? WEAPONS : DUEL;
        // A reload is accepted right after a shot too: the phone already shows it.
        if ("reload".equals(cmd.action)) {
            if (rules != null && phase == Phase.PLAY && other.online && resolveAt < 0 && p.reloadAt < 0
                    && cmd.weapon >= 0 && cmd.weapon < DUEL.length && p.ammo[cmd.weapon] < DUEL[cmd.weapon].magazine) {
                p.charging = -1;
                p.reloading = cmd.weapon;
                p.nextShot = p.reloadAt = now + RELOAD_MS;
            }
            return;
        }
        if (phase != Phase.PLAY || !other.online || other.hp == 0 || cmd.weapon < 0 || cmd.weapon >= guns.length
                || cmd.marker != 0 && cmd.marker != 2-slot || now < p.nextShot) return;
        int hold = rules == null ? 1 : 9;
        if ("charge".equals(cmd.action) && cmd.weapon == hold && resolveAt < 0) {
            p.charging = now;
            return;
        }
        if (!"fire".equals(cmd.action)) return;
        Weapon weapon = guns[cmd.weapon];
        if (cmd.weapon == hold && (p.charging < 0 || now-p.charging < 600 || now-p.charging > 4000)) return;
        if (rules == null ? p.energy < weapon.cost * 1000 : p.ammo[cmd.weapon] <= 0) return;
        p.charging = -1;
        p.nextShot = now + weapon.cooldown;
        if (rules == null) p.energy -= weapon.cost * 1000;
        else p.ammo[cmd.weapon] = Math.max(0, p.ammo[cmd.weapon] - weapon.cost);
        p.shots++;
        p.weapon = cmd.weapon;
        p.shotId = cmd.seq;
        if (cmd.marker != 0) {
            p.hits++;
            p.score += Math.min(other.hp, weapon.damage);
            other.hp = Math.max(0, other.hp-weapon.damage);
            if (other.hp == 0) {
                // One response already in transit may still land within the same server frame.
                if (rules == null || resolveAt >= 0) resolve(now);
                else resolveAt = Math.min(deadline, now+rules.simultaneousMs());
            }
        }
    }
}