package arena;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.junit.jupiter.api.Test;
import org.springframework.boot.builder.SpringApplicationBuilder;
import org.springframework.boot.web.servlet.context.ServletWebServerApplicationContext;

import java.net.URI;
import java.net.http.*;
import java.time.Duration;
import java.util.concurrent.*;
import java.util.function.Predicate;

import static org.junit.jupiter.api.Assertions.*;

class DuelTest {
    int port;
    final ObjectMapper json = new ObjectMapper();
    final HttpClient client = HttpClient.newBuilder().version(HttpClient.Version.HTTP_1_1).build();

    JsonNode call(String token, String path, int status) throws Exception {
        var req = HttpRequest.newBuilder(URI.create("http://127.0.0.1:"+port+"/"+path))
                .timeout(Duration.ofSeconds(5)).header("Authorization","Bearer "+token);
        if (path.matches("guest|create.*|join/.*|leave")) req.POST(HttpRequest.BodyPublishers.noBody());
        var res = client.send(req.build(),HttpResponse.BodyHandlers.ofString());
        assertEquals(status,res.statusCode(),path);
        return json.readTree(res.body());
    }

    class Player implements WebSocket.Listener {
        final String token;
        final BlockingQueue<String> states = new LinkedBlockingQueue<>();
        private final StringBuilder part = new StringBuilder();
        WebSocket ws;
        Player() throws Exception { token=call("","guest",200).path("token").asText(); }
        void connect() throws Exception {
            states.clear();
            ws = client.newWebSocketBuilder().header("Authorization","Bearer "+token)
                    .buildAsync(URI.create("ws://127.0.0.1:"+port+"/play"),this).get(5,TimeUnit.SECONDS);
        }
        @Override public CompletionStage<?> onText(WebSocket s,CharSequence text,boolean last) {
            part.append(text);      // a snapshot may arrive in several frames
            if (last) { states.add(part.toString()); part.setLength(0); }
            s.request(1);
            return null;
        }
        void send(String action,int seq,int marker) throws Exception {
            send(action,1,seq,0,marker,null);
        }
        void send(String action,int round,int seq,int weapon,int marker,String name) throws Exception {
            var payload = new Room.Command(action,round,seq,weapon,marker,name,0);
            ws.sendText(json.writeValueAsString(payload),true).join();
        }
        Room.State await(Predicate<Room.State> condition) throws Exception {
            long until = System.nanoTime()+TimeUnit.SECONDS.toNanos(7);
            Room.State last = null;
            while (System.nanoTime()<until) {
                String line=states.poll(2,TimeUnit.SECONDS);
                if (line==null) continue;
                last=json.readValue(line,Room.State.class);
                if (condition.test(last)) return last;
            }
            throw new AssertionError("State timeout: "+last);
        }
    }

    @Test void twoClients() throws Exception {
        try (var app = new SpringApplicationBuilder(Server.class)
                .run("--server.port=0","--server.address=127.0.0.1")) {
            port=((ServletWebServerApplicationContext)app).getWebServer().getPort();
            simulate();
            guessingCodes();
        }
    }
    void guessingCodes() throws Exception {
        String host = call("","guest",200).path("token").asText(), other = call("","guest",200).path("token").asText();
        String code = call(host,"create?duel=true",200).path("code").asText();
        for (int i=0; i<10; i++) call(other,"join/00000"+i,404);
        call(other,"join/"+code,429);
        call(call("","guest",200).path("token").asText(),"join/"+code,200);      // others are not affected
    }

    void simulate() throws Exception {
        call("bad","state",401);
        var a = new Player();
        var b = new Player();
        var outsider = new Player();
        String code = call(a.token,"create",200).get("code").asText();
        assertEquals(2,call(b.token,"join/"+code,200).get("me").asInt());
        call(outsider.token,"join/"+code,409);
        a.connect();
        b.connect();
        a.await(Room.State::enemyOnline);
        a.ws.sendText("not-json",true).join();
        a.send("ready",1,0);
        b.send("ready",1,0);
        b.await(s->s.phase()==Room.Phase.COUNTDOWN);
        a.await(s->s.phase()==Room.Phase.PLAY);
        b.ws.sendClose(1000,"pause").join();
        a.await(s->!s.enemyOnline());
        b.connect();
        a.await(Room.State::enemyOnline);
        for (int seq=2; seq<=6; seq++) {
            a.send("fire",seq,2);
            a.send("fire",seq,2);
            int expected=seq-1;
            assertEquals(expected*20, a.await(s->s.hits()==expected).score());
            Thread.sleep(330);
        }
        assertEquals(1,b.await(s->s.phase()==Room.Phase.END).winner());
        assertEquals(1,call(a.token,"stats",200).get("WINS").asInt());
        assertEquals(1,call(b.token,"history",200).size());
        a.send("ready",7,0);
        b.send("ready",2,0);
        assertEquals(100,b.await(s->s.round()==2).hp());
        call(a.token,"leave",200);
        b.await(s->s.phase()==Room.Phase.CLOSED);
        call(b.token,"state",409);
    }

    /** The whole match over real sockets with short rounds: two wins, a rematch and the rival leaving. */
    @Test void seriesOverSockets() throws Exception {
        try (var app = new SpringApplicationBuilder(Server.class).run("--server.port=0","--server.address=127.0.0.1",
                "--arena.duel.countdown-ms=300","--arena.duel.break-ms=500")) {
            port=((ServletWebServerApplicationContext)app).getWebServer().getPort();
            var a = new Player();
            var b = new Player();
            String code = call(a.token,"create?duel=true",200).get("code").asText();
            call(b.token,"join/"+code,200);
            a.connect();
            b.connect();
            a.await(Room.State::enemyOnline);
            a.send("calibrate",1,1,7,0,"Ann");
            b.send("calibrate",1,1,0,0,"Игрок 2");
            var lobby = b.await(s->s.stage()==Room.Stage.READY);
            assertEquals("Ann",lobby.enemyName());
            assertEquals(7,lobby.enemyWeapon());
            a.send("ready",1,2,0,0,null);
            b.send("ready",1,2,0,0,null);
            int seq=3;
            for (int round=1; round<=2; round++) {
                int current=round;
                a.await(s->s.phase()==Room.Phase.PLAY && s.roundNumber()==current);
                for (int i=1; i<=2; i++) {
                    int left=100-i*70;
                    a.send("charge",round,seq++,9,0,null);
                    Thread.sleep(640);
                    a.send("fire",round,seq++,9,2,null);
                    a.await(s->s.enemyHp()==Math.max(0,left));
                    if (i==1) Thread.sleep(950);      // the pause of the precise model
                }
            }
            var end = b.await(s->s.phase()==Room.Phase.END);
            assertEquals("1,1",end.history());
            assertEquals(2,end.enemyWins());
            assertEquals(1,call(b.token,"history",200).size());
            a.send("rematch",2,seq++,0,0,null);
            b.await(s->s.stage()==Room.Stage.REMATCH_PENDING);
            b.send("rematch",2,3,0,0,null);
            var next = a.await(s->s.round()==3 && s.phase()==Room.Phase.PLAY);
            assertEquals(0,next.wins());
            assertEquals("",next.history());
            call(b.token,"leave",200);
            assertEquals(1,a.await(s->s.phase()==Room.Phase.CLOSED).winner(),"The one who stays wins");
        }
    }
}
