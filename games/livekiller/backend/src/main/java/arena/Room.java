package arena;

import java.util.UUID;

final class Room {
    enum Phase {LOBBY, COUNTDOWN, PLAY, END, CLOSED}

    record Command(String action, int round, int seq, int weapon, int marker) {}
    record State(String code, Phase phase, int me, int players, boolean ready, boolean enemyReady,
                 int hp, int enemyHp, int energy, int score, int enemyScore, int winner,
                 int ms, int round, int seq, boolean enemyOnline, int shots, int hits) {}
    record Weapon(int damage, int cost, int cooldown) {}
    static final Weapon[] WEAPONS = {new Weapon(20,12,300), new Weapon(45,35,900), new Weapon(27,22,650)};

    static final class Seat {
        UUID guest;
        boolean online, ready;
        int seq, score, hits, shots, hp = 100, energy = 100000;
        long nextShot, disconnected, charging = -1;
        Seat(UUID guest, long now) {
            this.guest = guest;
            disconnected = now;
        }
        void reset() {
            score = hits = shots = 0;
            nextShot = 0;
            charging = -1;
            hp = 100;
            energy = 100000;
            ready = false;
        }
    }

    final Seat[] seats;
    final String code;
    Phase phase = Phase.LOBBY;
    long deadline, last;
    int round = 1, winner;
    UUID match;
    boolean pending;

    Room(String code, UUID host, long now) {
        this.code = code;
        seats = new Seat[]{new Seat(host, now), new Seat(null, now)};
        deadline = now + 300000;
    }

    State view(int slot, long now) {
        Seat p = seats[slot], other = seats[1-slot];
        return new State(code, phase, slot+1, seats[1].guest == null ? 1 : 2, p.ready, other.ready,
                p.hp, other.hp, p.energy/1000, p.score, other.score, winner,
                (int)Math.max(0, deadline-now), round, p.seq, other.online, p.shots, p.hits);
    }

    void finish(int result, long now) {
        winner = result;
        phase = Phase.END;
        deadline = now + 120000;
        pending = true;
        for (Seat seat : seats) seat.ready = false;
    }

    void tick(long now) {
        if (phase == Phase.CLOSED) return;
        if (phase == Phase.COUNTDOWN && now >= deadline) {
            phase = Phase.PLAY;
            last = deadline;
            deadline += 90000;
        }
        if (phase == Phase.PLAY) {
            for (Seat p : seats) p.energy = (int)Math.min(100000, p.energy + 12 * (now-last));
            last = now;
            if (now >= deadline) {
                int diff = seats[0].score - seats[1].score;
                finish(diff == 0 ? 0 : diff > 0 ? 1 : 2, now);
                return;
            }
        } else if (now >= deadline) {
            phase = Phase.CLOSED;
            return;
        }
        for (int i = 0; i < seats.length; i++) {
            Seat seat = seats[i];
            if (seat.guest == null || seat.online || now - seat.disconnected < 15000) continue;
            if (phase == Phase.PLAY) finish(seats[1-i].online ? 2-i : 0, now);
            else if (phase != Phase.END) phase = Phase.CLOSED;
            return;
        }
    }

    void input(int slot, Command cmd, long now) {
        tick(now);
        Seat p = seats[slot], other = seats[1-slot];
        if (!p.online || cmd.round != round || cmd.seq <= p.seq || cmd.seq <= 0) return;
        p.seq = cmd.seq;
        if ("ready".equals(cmd.action) && (phase == Phase.LOBBY || phase == Phase.END) && !pending) {
            p.ready = true;
            if (other.ready && other.online) {
                if (phase == Phase.END) round++;
                phase = Phase.COUNTDOWN;
                winner = 0;
                match = UUID.randomUUID();
                deadline = now + 3000;
                for (Seat seat : seats) seat.reset();
            }
            return;
        }
        if (phase != Phase.PLAY || !other.online || cmd.weapon < 0 || cmd.weapon >= WEAPONS.length
                || cmd.marker != 0 && cmd.marker != 2-slot || now < p.nextShot) return;
        if ("charge".equals(cmd.action) && cmd.weapon == 1) {
            p.charging = now;
            return;
        }
        if (!"fire".equals(cmd.action)) return;
        Weapon weapon = WEAPONS[cmd.weapon];
        if (cmd.weapon == 1 && (p.charging < 0 || now-p.charging < 600 || now-p.charging > 4000)) return;
        if (p.energy < weapon.cost * 1000) return;
        p.charging = -1;
        p.nextShot = now + weapon.cooldown;
        p.energy -= weapon.cost * 1000;
        p.shots++;
        if (cmd.marker != 0) {
            p.hits++;
            p.score += Math.min(other.hp, weapon.damage);
            other.hp = Math.max(0, other.hp-weapon.damage);
            if (other.hp == 0) finish(slot+1, now);
        }
    }
}
