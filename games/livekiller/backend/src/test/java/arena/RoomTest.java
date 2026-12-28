package arena;

import org.junit.jupiter.api.Test;
import java.util.UUID;
import static org.junit.jupiter.api.Assertions.*;

class RoomTest {
    Room start() {
        Room room = new Room("123456", UUID.randomUUID(),0);
        room.seats[1].guest = UUID.randomUUID();
        for (int i=0;i<2;i++) {
            room.seats[i].online=true;
            room.input(i,new Room.Command("ready",1,1,0,0),0);
        }
        assertEquals(Room.Phase.COUNTDOWN,room.phase);
        return room;
    }
    @Test void orderingAndValidation() {
        Room r=start();
        r.input(0,new Room.Command("fire",1,2,0,2),2999);
        r.input(0,new Room.Command("fire",1,2,0,2),3000);
        r.input(0,new Room.Command("fire",2,3,0,2),3000);
        r.input(0,new Room.Command("fire",1,3,0,1),3000);
        r.input(0,new Room.Command("fire",1,4,4,2),3000);
        assertEquals(0,r.seats[0].shots);
        r.input(0,new Room.Command("fire",1,5,0,0),3000);
        r.input(0,new Room.Command("fire",1,6,0,2),3299);
        r.input(0,new Room.Command("fire",1,5,0,2),3300);
        assertEquals(1,r.seats[0].shots);
        assertEquals(0,r.seats[0].hits);
        r.tick(93000);
        assertEquals(Room.Phase.END,r.phase);
        assertEquals(0,r.winner);
    }
    @Test void chargeBurstAndDisconnect() {
        Room r=start();
        r.input(0,new Room.Command("charge",1,2,1,0),3000);
        r.input(0,new Room.Command("fire",1,3,1,2),3599);
        assertEquals(0,r.seats[0].shots);
        r.input(0,new Room.Command("fire",1,4,1,2),3600);
        r.input(0,new Room.Command("fire",1,5,2,2),4500);
        assertEquals(28,r.seats[1].hp);
        assertEquals(53,r.view(0,4500).energy());
        r.seats[0].online=false;
        r.seats[0].disconnected=4500;
        r.tick(19500);
        assertEquals(2,r.winner);
    }
    @Test void energyIndependentOfTickRate() {
        for (int fps : new int[]{30,60,90,120}) {
            Room r=start();
            r.input(0,new Room.Command("fire",1,2,2,0),3000);
            for (int i=1;i<=fps;i++) r.tick(3000+1000*i/fps);
            assertEquals(90,r.view(0,4000).energy());
        }
    }
}
