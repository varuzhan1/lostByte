package arena;

import com.fasterxml.jackson.databind.*;
import org.junit.jupiter.api.*;
import org.springframework.boot.builder.SpringApplicationBuilder;
import org.springframework.boot.web.servlet.context.ServletWebServerApplicationContext;

import java.net.URI;
import java.net.http.*;
import java.time.Instant;
import java.util.UUID;

import static org.junit.jupiter.api.Assertions.*;

class PlayersTest {
    static final String ADMIN = "0123456789abcdef0123456789abcdef";
    static ServletWebServerApplicationContext app;
    static int port;
    final ObjectMapper json = new ObjectMapper();
    final HttpClient client = HttpClient.newHttpClient();

    @BeforeAll static void start() {
        app = (ServletWebServerApplicationContext)new SpringApplicationBuilder(Server.class).run("--server.port=0","--server.address=127.0.0.1","--arena.admin="+ADMIN,
                "--spring.datasource.url=jdbc:h2:mem:players;DB_CLOSE_DELAY=-1;MODE=PostgreSQL;DATABASE_TO_LOWER=TRUE");
        port = app.getWebServer().getPort();
    }
    @AfterAll static void stop() { app.close(); }

    JsonNode call(String method, String path, String key, String body, int status) throws Exception {
        Thread.sleep(20);       // the address limit of the server is sixty requests a second
        var req = HttpRequest.newBuilder(URI.create("http://127.0.0.1:"+port+"/v1/"+path)).header("Content-Type","application/json")
                .method(method, body == null ? HttpRequest.BodyPublishers.noBody() : HttpRequest.BodyPublishers.ofString(body));
        if (key != null) req.header("Authorization","Key "+key);
        var res = client.send(req.build(), HttpResponse.BodyHandlers.ofString());
        assertEquals(status, res.statusCode(), method+" "+path+" "+res.body());
        return json.readTree(res.body().isEmpty() ? "null" : res.body());
    }
    String player() throws Exception { return call("POST","player",null,null,200).path("key").asText(); }
    static String save(int revision, int xp) { return "{\"revision\":"+revision+",\"body\":{\"version\":4,\"xp\":"+xp+"}}"; }

    @Test void saves() throws Exception {
        String a = player(), b = player();
        assertEquals(64, a.length());
        call("GET","save",null,null,401); call("GET","save","0".repeat(64),null,401);
        assertEquals(0, call("GET","save",a,null,200).path("revision").asInt());
        assertEquals(1, call("PUT","save",a,save(0,10),200).path("revision").asInt());
        call("PUT","save",a,save(0,10),200);                                 // the answer was lost, the same request again
        assertEquals(1, call("GET","save",a,null,200).path("revision").asInt());
        assertEquals(2, call("PUT","save",a,save(1,20),200).path("revision").asInt());
        var newer = call("PUT","save",a,save(1,15),409);                      // a second phone with an old save
        assertEquals(2, newer.path("revision").asInt()); assertEquals(20, newer.path("body").path("xp").asInt());
        assertEquals(0, call("GET","save",b,null,200).path("revision").asInt());
        call("PUT","save",b,"{\"revision\":0,\"body\":{\"version\":4,\"xp\":-1}}",400); call("PUT","save",b,"{\"revision\":0}",400); call("PUT","save",b,"{",400);
        call("PUT","save",b,"{\"revision\":0,\"body\":{\"version\":4,\"xp\":1,\"a\":\""+"x".repeat(61000)+"\"}}",413);
        call("DELETE","player",a,null,200); call("GET","save",a,null,401);
    }
    @Test void scores() throws Exception {
        String a = player(), b = player(); UUID run = UUID.randomUUID();
        String mine = "{\"run\":\""+run+"\",\"mode\":\"survival\",\"grade\":1,\"score\":900,\"seconds\":60,\"wave\":4}";
        call("POST","scores",a,mine,200); call("POST","scores",a,mine,200);
        call("POST","scores",b,mine.replace(run.toString(),UUID.randomUUID().toString()).replace("900","1500"),200);
        call("POST","scores",b,mine.replace(run.toString(),UUID.randomUUID().toString()).replace("900","100"),200);
        var board = call("GET","scores?mode=survival&grade=1&period=week",a,null,200);
        assertEquals(2, board.size()); assertEquals(1500, board.get(0).path("score").asInt()); assertTrue(board.get(1).path("me").asBoolean());
        assertEquals(0, call("GET","scores?mode=survival&grade=2",a,null,200).size());
        for (String bad : new String[]{mine.replace("900","90000"), mine.replace("survival","other"), mine.replace("\"wave\":4","\"wave\":99"), mine.replace("\"seconds\":60","\"seconds\":0")}) call("POST","scores",a,bad,400);
        call("GET","scores?mode=survival",null,null,401);
    }
    @Test void journal() throws Exception {
        String a = player(), b = player(); long now = Instant.now().getEpochSecond(), day = 86400;
        String one = note("session",now), old = note("session",now-3*day), next = note("win",now-2*day);
        assertEquals(3, call("POST","notes",a,"["+one+","+old+","+next+"]",200).path("taken").asInt());
        assertEquals(0, call("POST","notes",a,"["+one+","+note("photo",now)+","+note("win",now-200*day)+"]",200).path("taken").asInt());
        call("POST","notes",b,"["+note("session",now-3*day)+"]",200);
        call("GET","report",a,null,404); call("GET","report",null,null,404);
        var report = call("GET","report",ADMIN,null,200);
        assertEquals(1, report.path("dau").asInt()); assertEquals(2, report.path("wau").asInt()); assertEquals(50, report.path("d1").asInt()); assertTrue(report.path("d30").isNull());
        call("DELETE","player",a,null,200); assertEquals(0, call("GET","report",ADMIN,null,200).path("dau").asInt());
    }
    static String note(String name, long at) { return "{\"id\":\""+UUID.randomUUID()+"\",\"name\":\""+name+"\",\"value\":1,\"text\":\"\",\"at\":"+at+"}"; }
}
