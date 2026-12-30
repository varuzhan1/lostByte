package arena;

import org.junit.jupiter.api.Test;
import org.springframework.boot.builder.SpringApplicationBuilder;
import org.springframework.boot.web.servlet.context.ServletWebServerApplicationContext;
import java.net.URI;
import java.net.http.*;
import java.util.concurrent.*;
import static org.junit.jupiter.api.Assertions.*;

/** What a stranger can do to a server that is seen from outside. */
class LimitsTest {
    int port;
    final HttpClient http = HttpClient.newBuilder().version(HttpClient.Version.HTTP_1_1).build();
    HttpResponse<String> ask(String method, String path, String... headers) throws Exception {
        var r = HttpRequest.newBuilder(URI.create("http://127.0.0.1:"+port+path)).method(method,HttpRequest.BodyPublishers.noBody());
        if (headers.length > 0) r.headers(headers);
        return http.send(r.build(),HttpResponse.BodyHandlers.ofString());
    }
    String guest() throws Exception { return "Bearer "+ask("POST","/guest").body().replaceAll(".*\"token\":\"([^\"]+)\".*","$1"); }
    WebSocket open(String token, CompletableFuture<Integer> closed) throws Exception {
        return http.newWebSocketBuilder().header("Authorization",token).buildAsync(URI.create("ws://127.0.0.1:"+port+"/play"),new WebSocket.Listener() {
            @Override public CompletionStage<?> onClose(WebSocket s, int code, String why) { closed.complete(code); return null; }
            @Override public void onError(WebSocket s, Throwable e) { closed.complete(-1); }
        }).get(5,TimeUnit.SECONDS);
    }
    @Test void outside() throws Exception {
        String key = "k".repeat(30);
        try (var app = new SpringApplicationBuilder(Server.class).run("--server.port=0","--server.address=127.0.0.1","--spring.profiles.active=test","--arena.admin="+key,
                "--arena.limits.rooms=3","--arena.limits.guests=5","--arena.limits.address=2")) {
            port = ((ServletWebServerApplicationContext)app).getWebServer().getPort();
            assertEquals(200,ask("GET","/health").statusCode());
            assertFalse(ask("GET","/health").body().contains("rooms"));
            assertEquals(404,ask("GET","/metrics").statusCode());
            assertEquals(404,ask("GET","/metrics","X-Admin","guess").statusCode());
            assertTrue(ask("GET","/metrics","X-Admin",key).body().contains("pingP95"));
            assertEquals(401,ask("POST","/create?hunt=true").statusCode());
            String a = guest(), b = guest(), c = guest(), d = guest();
            assertEquals(400,ask("POST","/create?hunt=true&seconds=5","Authorization",a).statusCode());
            for (String who : new String[]{a,b,c}) assertEquals(200,ask("POST","/create?hunt=true","Authorization",who).statusCode());
            assertEquals(429,ask("POST","/create?hunt=true","Authorization",d).statusCode(),"the most rooms");
            guest();
            assertEquals(429,ask("POST","/guest").statusCode(),"the most guests");
            app.getBean(Arena.class).idleMs = -1;
            assertEquals(200,ask("POST","/guest").statusCode(),"an idle one gives way");
            assertEquals(200,ask("GET","/state","Authorization",a).statusCode(),"a player in a room stays");
            var one = new CompletableFuture<Integer>(); var two = new CompletableFuture<Integer>();
            var first = open(a,one); open(b,two);
            assertThrows(ExecutionException.class,() -> open(c,new CompletableFuture<>()),"the third line from one address");
            first.sendText("x".repeat(3000),true);
            assertNotNull(one.get(5,TimeUnit.SECONDS),"a long message closes the line");
            Thread.sleep(300);
            var again = new CompletableFuture<Integer>();
            var line = open(a,again);
            for (int i = 0; i < 200 && !again.isDone(); i++) try { line.sendText("{\"action\":\"ping\",\"name\":\"\",\"round\":1,\"seq\":0,\"weapon\":0,\"marker\":0,\"at\":1}",true).get(1,TimeUnit.SECONDS); } catch (ExecutionException e) { break; }
            assertNotNull(again.get(5,TimeUnit.SECONDS),"a flood closes the line");
        }
    }
}
