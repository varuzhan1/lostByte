package arena;

import com.fasterxml.jackson.databind.ObjectMapper;
import org.junit.jupiter.api.Test;
import java.nio.file.*;
import java.util.*;
import static org.junit.jupiter.api.Assertions.*;

class HuntTest {
    final HuntRules rules = new HuntRules(90,4000,15000,180000,1500,60);
    Hunt room;
    final int[] seq = new int[2];
    long start;

    boolean send(int who, String action, int weapon, int marker, long at, long now) {
        return room.input(who,new Room.Command(action,room.round,++seq[who],weapon,marker,null,at),now);
    }
    void begin() {
        room = new Hunt("123456",UUID.randomUUID(),0,rules,90,new Random(7));
        room.seats[1].guest = UUID.randomUUID();
        for (int i = 0; i < 2; i++) { room.seats[i].online = true; assertFalse(send(i,"ready",0,0,0,10)); assertTrue(send(i,"calibrate",0,0,0,10)); }
        assertTrue(send(0,"ready",0,0,0,20));
        assertTrue(send(0,"unready",0,0,0,30));
        assertTrue(send(1,"ready",0,0,0,40));
        assertEquals(Room.Phase.LOBBY,room.phase);
        assertTrue(send(0,"ready",0,0,0,50));
        assertEquals(Room.Phase.COUNTDOWN,room.phase);
        start = room.start;
        assertEquals(4050,start);
    }
    /** The first fly of the kind that dies from one shot of the pistol, and when it can be hit. */
    int weak(int from) { for (int i = from; ; i++) if (Hunt.HEALTH[room.targets.get(i).kind()] == 20 && !room.targets.get(i).gold()) return i; }
    boolean shot(int who, int target, long at) { return send(who,"fire",0,target+1,at,start+at+80); }

    @Test void sameFliesInBothLanguages() {
        long sum = 0;
        var plan = Hunt.plan(12345,90000);
        for (var t : plan) sum = (sum*31+t.at()*7L+t.kind()*5L+(t.gold() ? 3 : 0)+t.angle()) & 0xffffffffL;
        assertEquals(92,plan.size());      // the same numbers are in tests/NetHarness.cs
        assertEquals(3334127102L,sum);
        for (int length : new int[]{60000,90000,120000}) for (int seed = 1; seed < 400; seed++) {
            var p = Hunt.plan(seed*7919,length);
            assertTrue(p.size() > length/1300 && p.get(p.size()-1).at() < length-2500);
        }
    }
    @Test void numbersOfTheClient() throws Exception {
        var b = new ObjectMapper().readTree(Files.readString(Path.of("../client/Assets/Resources/Balance.json")));
        assertEquals(Hunt.HIT,b.get("hitPoints").asInt());
        assertEquals(Hunt.KILL,b.get("killPoints").asInt());
        assertEquals(Hunt.MOST,b.get("maxMultiplier").asInt());
        assertEquals(Hunt.STEP,b.get("hitsPerStep").asInt());
        for (int i = 0; i < 4; i++) assertEquals(Hunt.HEALTH[i],b.get("flyHealth").get(i).asInt());
    }
    @Test void shotsAndPoints() {
        begin();
        assertFalse(shot(0,weak(0),10),"before the start of the match");
        room.tick(start);
        assertEquals(Room.Phase.PLAY,room.phase);
        int a = weak(0);
        long at = room.targets.get(a).at()+400;
        assertFalse(shot(0,a,room.targets.get(a).at()),"a fly that is just coming");
        at += 1000;
        assertTrue(shot(0,a,at));
        assertEquals(60,room.seats[0].score);
        assertEquals(1,room.hunters[0].kills);
        assertEquals(0,room.seats[1].score,"the rival has the own flies");
        assertFalse(shot(0,a,at+400),"the same fly twice");
        assertEquals(60,room.seats[0].score);
        assertTrue(shot(1,a,at));
        assertFalse(shot(0,5000,at+800),"no such fly");
        assertFalse(shot(0,a,at+100),"back in time");
        assertFalse(send(0,"fire",4,0,at+1300,start+at+1300),"a weapon that is not in the kit");
        assertFalse(send(0,"fire",0,0,at+9000,start+at+1500),"from the future");
        assertFalse(send(0,"fire",0,0,at+1600,start+at+9000),"much too late");
    }
    @Test void packetsOnlyOnce() {
        begin(); room.tick(start);
        int a = weak(0); long at = room.targets.get(a).at()+500;
        var same = new Room.Command("fire",room.round,++seq[0],0,a+1,null,at);
        assertTrue(room.input(0,same,start+at));
        assertFalse(room.input(0,same,start+at));
        assertFalse(room.input(0,new Room.Command("fire",room.round+1,++seq[0],0,0,null,at+400),start+at+400),"another match");
        assertEquals(1,room.seats[0].shots);
    }
    @Test void paceMagazineReloadAndChange() {
        begin(); room.tick(start);
        long at = 3000; int fired = 0;
        for (int i = 0; i < 40; i++, at += 100) if (send(0,"fire",0,0,at,start+at)) fired++;
        assertTrue(fired >= 10 && fired <= 14,"pace "+fired);
        while (room.hunters[0].ammo[0] > 0) { at += 310; send(0,"fire",0,0,at,start+at); }
        assertEquals(17,room.seats[0].shots);
        at += 400;
        assertFalse(send(0,"fire",0,0,at,start+at),"empty");
        assertTrue(send(0,"reload",0,0,at,start+at));
        assertFalse(send(0,"fire",0,0,at+800,start+at+800),"during the reload");
        assertTrue(send(0,"swap",2,0,at+900,start+at+900));
        assertTrue(send(0,"fire",2,0,at+950,start+at+950));
        assertFalse(send(0,"fire",0,0,at+3000,start+at+3000),"an interrupted reload gives nothing");
        assertTrue(send(0,"reload",0,0,at+3100,start+at+3100));
        assertTrue(send(0,"fire",0,0,at+4700,start+at+4700));
        assertEquals(16,room.hunters[0].ammo[0]);
    }
    @Test void swatter() {
        begin(); room.tick(start);
        long at = 20000; int n = 0;
        var near = new ArrayList<Integer>();
        for (int i = 0; near.size() < 5; i++) near.add(i);
        assertFalse(send(0,"slap",10,1,at,start+at),"a slap without a blow");
        assertTrue(send(0,"fire",10,0,at+10,start+at));
        for (int i : near) if (send(0,"slap",10,i+1,at+200,start+at+200)) n++;
        assertEquals(4,n,"one blow, four flies at most");
        assertEquals(1,room.seats[0].hits);
        assertFalse(send(0,"fire",10,0,at+300,start+at+300),"too quick for a hand");
        assertTrue(send(0,"fire",10,0,at+600,start+at+600));
        assertEquals(4,room.hunters[0].combo);
        assertTrue(send(0,"fire",10,0,at+1200,start+at+1200));
        assertEquals(0,room.hunters[0].combo,"a blow into the air ends the series");
    }
    /** Whoever sends everything that the rules allow gets no more than the flies are worth. */
    @Test void mostPoints() {
        begin(); room.tick(start);
        long most = 0;
        for (var t : room.targets) most += 5L*(2*Hunt.HIT+Hunt.KILL+(t.gold() ? Hunt.GOLD : 0));
        for (long at = 1000; at < 90000; at += 140) for (int i = 0; i < 90; i++) send(0,"fire",2,i+1,at,start+at);
        assertTrue(room.seats[0].score > 0 && room.seats[0].score <= most);
        assertTrue(room.hunters[0].kills <= room.targets.size());
    }
    void finish(long now) { for (int i = 0; i < 2; i++) send(i,"done",0,0,0,now); }
    @Test void winLossDrawRematch() {
        begin(); room.tick(start);
        int a = weak(0); long at = room.targets.get(a).at()+500;
        shot(0,a,at);
        room.tick(start+90000);
        assertEquals(Room.Phase.PLAY,room.phase,"the last shots are still on their way");
        assertTrue(shot(1,weak(80),89950));
        finish(start+90100);
        assertEquals(Room.Phase.END,room.phase);
        assertEquals(0,room.winner,"equal points and flies");
        assertTrue(room.pending);
        room.pending = false;
        int old = room.seed, round = room.round;
        assertTrue(send(0,"rematch",0,0,0,start+95000));
        assertTrue(send(1,"rematch",0,0,0,start+95100));
        assertEquals(Room.Phase.COUNTDOWN,room.phase);
        assertEquals(round+1,room.round);
        assertNotEquals(old,room.seed);
        assertEquals(0,room.seats[0].score+room.seats[1].score);
        start = room.start; room.tick(start);
        a = weak(0); at = room.targets.get(a).at()+500;
        assertTrue(shot(1,a,at));
        room.tick(start+91600);
        assertEquals(Room.Phase.END,room.phase,"nobody waits for ever for a phone that is silent");
        assertEquals(2,room.winner);
        assertEquals("time",room.reason);
    }
    /** The clock goes on without a line; the shots of that time count when the player is back in time. */
    @Test void brokenLine() {
        begin(); room.tick(start);
        long off = start+20000;
        room.seats[0].online = false; room.seats[0].disconnected = off;
        room.tick(off+14000);
        assertEquals(Room.Phase.PLAY,room.phase);
        assertEquals(start+90000,room.deadline,"no pause");
        room.seats[0].online = true; room.back(0,off+14000);
        int a = weak(18);
        assertTrue(send(0,"fire",0,a+1,room.targets.get(a).at()+300,off+14100));
        assertEquals(60,room.seats[0].score);
        room.seats[1].online = false; room.seats[1].disconnected = off+20000;
        room.tick(off+34999);
        assertEquals(Room.Phase.PLAY,room.phase);
        room.tick(off+35000);
        assertEquals(Room.Phase.END,room.phase);
        assertEquals(1,room.winner);
        assertEquals("lost",room.reason);
    }
    @Test void lineBreaksAtTheEnd() {
        begin(); room.tick(start);
        room.seats[1].online = false; room.seats[1].disconnected = start+88000;
        room.tick(start+92000);
        assertEquals(Room.Phase.PLAY,room.phase,"the window of the return is still open");
        room.seats[1].online = true; room.back(1,start+95000);
        assertTrue(shot2(1,weak(80),89900,start+95100));
        finish(start+95200);
        assertEquals(2,room.winner);
    }
    boolean shot2(int who, int target, long at, long now) { return send(who,"fire",0,target+1,at,now); }
    @Test void bothLostAndIdleRooms() {
        begin(); room.tick(start);
        for (var s : room.seats) { s.online = false; s.disconnected = start+1000; }
        room.tick(start+16000);
        assertEquals(0,room.winner);
        assertEquals(Room.Phase.END,room.phase);
        room.tick(start+16000+120000);
        assertEquals(Room.Phase.CLOSED,room.phase);
        var idle = new Hunt("1",UUID.randomUUID(),0,rules,60,new Random(1));
        idle.seats[0].online = true;
        idle.tick(179999); assertEquals(Room.Phase.LOBBY,idle.phase);
        idle.tick(180000); assertEquals(Room.Phase.CLOSED,idle.phase);
        begin(); room.tick(start);
        room.forfeit(2,start+5000);
        assertEquals("left",room.reason);
        assertEquals(2,room.winner);
    }
    /** What goes over the line is small and holds nothing about the room or the person. */
    @Test void smallPictures() throws Exception {
        begin(); room.tick(start);
        String s = new ObjectMapper().writeValueAsString(room.show(0,start+5000));
        assertTrue(s.length() < 420,s);
        assertFalse(s.contains("kit"));
    }
}
