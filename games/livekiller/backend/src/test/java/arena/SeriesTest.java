package arena;

import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;

import java.util.ArrayList;
import java.util.List;
import java.util.UUID;

import static org.junit.jupiter.api.Assertions.*;

/** Two simulated clients on a virtual clock: every rule of the best-of-three duel without waiting. */
class SeriesTest {
    static final DuelRules RULES = new DuelRules(2,3,100,60000,3000,5000,15000,15000,80);
    long now;
    Room room;
    final int[] seq = new int[2];
    final List<Room.Stage> stages = new ArrayList<>();

    @BeforeEach void open() {
        now = 1000;
        seq[0] = seq[1] = 0;
        stages.clear();
        room = new Room("654321",UUID.randomUUID(),now,RULES);
        note();
    }
    void note() {
        var stage = room.view(0,now).stage();
        if (stages.isEmpty() || stages.get(stages.size()-1) != stage) stages.add(stage);
    }
    void run(long ms) {      // the server loop
        for (long end = now+ms; now < end;) { now = Math.min(end,now+50); room.tick(now); note(); }
    }
    void send(int who, String action, int weapon, int marker) {
        room.input(who,new Room.Command(action,room.round,++seq[who],weapon,marker),now);
        note();
    }
    void join() {
        room.seats[0].online = true;
        note();
        room.seats[1] = new Room.Seat(UUID.randomUUID(),now);
        room.seats[1].online = true;
        note();
    }
    void begin() {
        join();
        send(0,"calibrate",0,0);
        send(1,"calibrate",5,0);
        send(0,"ready",0,0);
        send(1,"ready",0,0);
        run(3000);
        assertEquals(Room.Phase.PLAY,room.phase);
    }
    void hit(int who, int times) { for (int i=0;i<times;i++) { send(who,"fire",0,2-who); run(300); } }
    void win(int who) {
        int before = room.seats[who].wins;
        hit(who,5);
        assertEquals(before+1,room.seats[who].wins);
    }
    void next() { run(5100); assertEquals(Room.Phase.PLAY,room.phase); }

    @Test void statesFollowTheMatch() {
        begin();
        win(0); next(); win(0);
        assertEquals(List.of(Room.Stage.CREATED,Room.Stage.WAITING_FOR_OPPONENT,Room.Stage.CALIBRATION,Room.Stage.READY,
                Room.Stage.COUNTDOWN,Room.Stage.ROUND_ACTIVE,Room.Stage.ROUND_FINISHED,Room.Stage.INTERMISSION,
                Room.Stage.COUNTDOWN,Room.Stage.ROUND_ACTIVE,Room.Stage.MATCH_FINISHED),stages);
        var a = room.view(0,now); var b = room.view(1,now);
        assertEquals(1,a.winner()); assertEquals("1,1",a.history()); assertEquals(2,a.wins()); assertEquals(2,b.enemyWins());
        assertEquals(10,a.hits()); assertEquals(200,a.score()); assertTrue(a.elapsedMs() > 5000);
        assertTrue(room.pending);
    }
    @Test void nothingHappensBeforeTheStart() {
        join();
        send(0,"ready",0,0);
        assertFalse(room.seats[0].ready,"Ready needs calibration of both");
        send(0,"calibrate",0,0); send(1,"calibrate",0,0);
        send(0,"ready",0,0);
        send(0,"unready",0,0);
        send(1,"ready",0,0);
        assertEquals(Room.Phase.LOBBY,room.phase,"Readiness can be taken back");
        send(0,"ready",0,0);
        assertEquals(Room.Phase.COUNTDOWN,room.phase);
        run(2900);
        send(0,"fire",0,2);
        assertEquals(100,room.seats[1].hp);
        assertEquals(0,room.seats[0].shots);
        // Both phones see the same start.
        assertEquals(room.view(0,now).ms(),room.view(1,now).ms());
        run(100);
        send(0,"fire",0,2);
        assertEquals(80,room.seats[1].hp);
        assertEquals(100,room.view(0,now).hp());
    }
    @Test void twoToOne() {
        begin();
        win(0); next(); win(1); next(); win(1);
        assertEquals(2,room.winner); assertEquals("1,2,2",room.view(0,now).history());
        assertEquals(3,room.view(0,now).roundNumber());
    }
    @Test void timeEndsTheRound() {
        begin();
        hit(0,1);
        run(60000);
        assertEquals(Room.Phase.BREAK,room.phase);
        assertEquals(1,room.view(1,now).roundWinner());
        next();
        assertEquals(100,room.seats[1].hp);
        assertEquals(17,room.view(0,now).ammo()[0]);
    }
    @Test void drawGivesAShortExtraRound() {
        begin();
        run(60000);
        assertEquals(0,room.view(0,now).roundWinner());
        assertEquals("0",room.view(0,now).history());
        next();
        var v = room.view(0,now);
        assertTrue(v.overtime()); assertEquals(1,v.roundNumber()); assertTrue(v.ms() <= 15000);
        win(1);
        assertFalse(room.phase == Room.Phase.END);
        next();
        assertFalse(room.view(0,now).overtime()); assertEquals(2,room.view(0,now).roundNumber());
    }
    @Test void simultaneousLastHitsAreADraw() {
        begin();
        hit(0,4); hit(1,4);
        send(0,"fire",0,2);
        now += 40;
        send(1,"fire",0,1);
        run(100);
        assertEquals(0,room.seats[0].hp); assertEquals(0,room.seats[1].hp);
        assertEquals("0",room.view(0,now).history());
        next();
        hit(0,4); hit(1,4);
        send(0,"fire",0,2);
        run(100);
        send(1,"fire",0,1);
        assertEquals(20,room.seats[0].hp,"A late answer does not count");
        assertEquals(1,room.seats[0].wins);
    }
    @Test void rematchNeedsBothAndClearsTheResult() {
        begin();
        win(0); next(); win(0);
        room.pending = false;      // the server has stored the match
        UUID first = room.match;
        send(1,"calibrate",3,0);
        assertEquals(3,room.view(0,now).enemyWeapon(),"The model can be changed before a rematch");
        send(0,"rematch",0,0);
        assertEquals(Room.Stage.REMATCH_PENDING,room.view(1,now).stage());
        run(3000);
        assertEquals(Room.Phase.END,room.phase);
        send(1,"rematch",0,0);
        run(3000);
        var v = room.view(0,now);
        assertEquals(Room.Phase.PLAY,v.phase()); assertEquals("654321",v.code());
        assertEquals("",v.history()); assertEquals(0,v.wins()+v.score()+v.hits()+v.shots()+v.winner());
        assertNotEquals(first,room.match);
        win(1); next(); win(1);
        assertEquals(2,room.winner,"Several matches in one room");
    }
    @Test void refusedRematchClosesAnIdleRoom() {
        begin();
        win(0); next(); win(0);
        room.pending = false;
        send(0,"rematch",0,0);
        run(121000);
        assertEquals(Room.Phase.CLOSED,room.phase);
        assertEquals(1,room.winner);
    }
    @Test void shortLossOfConnectionStopsTheClock() {
        begin();
        hit(0,2);
        int left = room.view(0,now).ms();
        room.seats[1].online = false; room.seats[1].disconnected = now;
        run(9000);
        assertEquals(Room.Stage.DISCONNECTED,room.view(0,now).stage());
        send(0,"fire",0,2);
        assertEquals(60,room.seats[1].hp,"Nobody shoots at a frozen phone");
        room.seats[1].online = true;
        run(50);
        assertEquals(left,room.view(0,now).ms(),100);
        hit(0,3);
        assertEquals(1,room.seats[0].wins);
    }
    @Test void longLossOfConnectionLosesTheMatch() {
        begin();
        room.seats[0].online = false; room.seats[0].disconnected = now;
        run(15100);
        assertEquals(Room.Phase.END,room.phase); assertEquals(2,room.winner);
    }
    @Test void bothGoneClosesTheRoom() {
        begin();
        for (var s : room.seats) { s.online = false; s.disconnected = now; }
        run(16000);
        assertEquals(0,room.winner);
        run(121000);
        assertEquals(Room.Phase.CLOSED,room.phase);
    }
    @Test void exitGivesTheMatchToTheRival() {
        begin();
        win(0); next();
        room.forfeit(2,now);
        assertEquals(2,room.winner); assertEquals("1,2",room.view(0,now).history());
    }
    @Test void duplicatesAndOldRoundsAreIgnored() {
        begin();
        var shot = new Room.Command("fire",room.round,++seq[0],0,2);
        for (int i=0;i<20;i++) { room.input(0,shot,now); now += 400; }
        assertEquals(1,room.seats[0].shots); assertEquals(80,room.seats[1].hp);
        room.input(0,new Room.Command("fire",room.round,seq[0]-1,0,2),now);
        room.input(0,new Room.Command("fire",room.round-1,seq[0]+5,0,2),now);
        room.input(0,new Room.Command("fire",room.round,seq[0]+6,0,1),now);      // own tag
        assertEquals(80,room.seats[1].hp);
        assertEquals(1,room.seats[0].score/20);
    }
    @Test void reloadFillsTheMagazineAndBlocksShots() {
        begin();
        hit(0,4);
        run(3000);
        assertEquals(13,room.view(0,now).ammo()[0],"Cartridges never come back by themselves");
        int shots = room.seats[0].shots;
        send(0,"reload",0,0);
        run(500);
        assertTrue(room.view(0,now).reloadMs() > 0);
        send(0,"fire",0,2);
        assertEquals(shots,room.seats[0].shots);
        run(1100);
        assertEquals(17,room.view(0,now).ammo()[0]);
        send(0,"fire",0,2);
        assertEquals(shots+1,room.seats[0].shots);
    }
    @Test void reloadRightAfterAShotIsAcceptedOnce() {
        begin();
        send(0,"fire",0,2);
        send(0,"reload",0,0);
        run(600);
        assertTrue(room.view(0,now).reloadMs() > 0);
        send(0,"reload",0,0);      // a second tap does not start it again
        run(1000);
        assertEquals(0,room.view(0,now).reloadMs());
        assertEquals(17,room.view(0,now).ammo()[0]);
    }
    @Test void anEmptyMagazineDoesNotFire() {
        begin();
        for (int i=0; i<6; i++) { send(0,"fire",1,0); run(650); }
        assertEquals(6,room.seats[0].shots);
        assertEquals(0,room.view(0,now).ammo()[1]);
        send(0,"fire",1,2);
        assertEquals(6,room.seats[0].shots);
        assertEquals(100,room.seats[1].hp);
        send(0,"fire",5,0);
        assertEquals(27,room.view(0,now).ammo()[5],"A burst takes three cartridges");
    }
    @Test void everyModelKeepsItsBalance() {
        for (int gun=0; gun<Room.DUEL.length; gun++) {
            open(); begin();
            var w = Room.DUEL[gun];
            if (gun == 9) {
                send(0,"fire",9,2);
                assertEquals(100,room.seats[1].hp,"The precise model must be held");
                send(0,"charge",9,0); run(650);
            }
            send(0,"fire",gun,2);
            assertEquals(100-w.damage(),room.seats[1].hp);
            now += w.cooldown()-1;
            send(0,"fire",gun,2);
            assertEquals(1,room.seats[0].shots,"Too fast: "+gun);
        }
    }
    @Test void manyMatchesInARow() {
        begin();
        var random = new java.util.Random(5);
        for (int match=0; match<40; match++) {
            while (room.phase != Room.Phase.END) {
                if (room.phase == Room.Phase.PLAY) { int who = random.nextInt(2); send(who,"fire",0,random.nextInt(3) == 0 ? 0 : 2-who); }
                run(150);
            }
            int a = room.seats[0].wins, b = room.seats[1].wins;
            assertTrue(Math.max(a,b) == 2 && Math.min(a,b) < 2,a+":"+b);
            assertEquals(a > b ? 1 : 2,room.winner);
            room.pending = false;
            send(0,"rematch",0,0); send(1,"rematch",0,0); run(3000);
        }
    }
}
