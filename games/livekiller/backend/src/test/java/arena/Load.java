package arena;

import java.io.IOException;
import java.net.URI;
import java.net.http.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.concurrent.atomic.*;
import java.util.regex.*;

/**
 * Players for a load test, only against an own local server: Load HOST:PORT PLAYERS[,PLAYERS...] MINUTES LATENCIES PID
 * Every pair plays real matches of 60 s by the rules. LATENCIES are added ways there and back in ms, given to the pairs in turn.
 */
final class Load {
    static final HttpClient http = HttpClient.newBuilder().version(HttpClient.Version.HTTP_1_1).build();
    static final ScheduledExecutorService timer = Executors.newScheduledThreadPool(4);
    static String host;
    static volatile boolean closing;

    static String call(String method, String path, String token) throws Exception {
        var req = HttpRequest.newBuilder(URI.create("http://"+host+path));
        if (token != null) req.header("Authorization","Bearer "+token);
        req.method(method,HttpRequest.BodyPublishers.noBody());
        var res = http.send(req.build(),HttpResponse.BodyHandlers.ofString());
        if (res.statusCode() != 200) throw new IOException(path+" "+res.statusCode());
        return res.body();
    }
    static long number(String json, String name) {
        Matcher m = Pattern.compile("\""+name+"\":(-?\\d+)").matcher(json);
        return m.find() ? Long.parseLong(m.group(1)) : 0;
    }
    static String word(String json, String name) {
        Matcher m = Pattern.compile("\""+name+"\":\"([^\"]*)\"").matcher(json);
        return m.find() ? m.group(1) : "";
    }
    static final class Player implements WebSocket.Listener {
        final int lag;
        String token, code, phase = "";
        WebSocket ws;
        final StringBuilder part = new StringBuilder();
        final Map<Long,Long> sent = new ConcurrentHashMap<>();
        final Queue<Integer> answers = new ConcurrentLinkedQueue<>();
        final AtomicInteger errors = new AtomicInteger();
        CompletableFuture<?> tail = CompletableFuture.completedFuture(null);
        long seq, round, shift, best = Long.MAX_VALUE, start, length, nextShot, nextPing, reload = -1;
        int fired, ammo, matches, lost, target, asked;
        int[] hp;
        List<Hunt.Target> plan = List.of();
        Player(int lag) { this.lag = lag; }
        static long now() { return System.nanoTime()/1000000; }
        void later(Runnable r) { if (lag == 0) r.run(); else timer.schedule(r,lag/2,TimeUnit.MILLISECONDS); }
        void open() throws Exception {
            ws = http.newWebSocketBuilder().header("Authorization","Bearer "+token).buildAsync(URI.create("ws://"+host+"/play"),this).get(10,TimeUnit.SECONDS);
        }
        void raw(String s) { later(() -> { synchronized (this) { tail = tail.handle((a,e) -> null).thenCompose(a -> ws.sendText(s,true)).whenComplete((a,e) -> { if (e != null && !closing) errors.incrementAndGet(); }); } }); }
        void send(String action, int marker, long at) {
            seq++;
            sent.put(seq,now());
            raw("{\"action\":\""+action+"\",\"name\":\"\",\"round\":"+round+",\"seq\":"+seq+",\"weapon\":0,\"marker\":"+marker+",\"at\":"+at+"}");
        }
        @Override public CompletionStage<?> onText(WebSocket s, CharSequence text, boolean last) {
            part.append(text);
            if (last) { String all = part.toString(); part.setLength(0); later(() -> take(all)); }
            s.request(1);
            return null;
        }
        @Override public void onError(WebSocket s, Throwable e) { if (!closing) errors.incrementAndGet(); }
        @Override public CompletionStage<?> onClose(WebSocket s, int c, String why) { if (!closing) errors.incrementAndGet(); return null; }
        synchronized void take(String s) {
            long t = now();
            if (s.startsWith("{\"pong\"")) {
                long way = t-number(s,"pong");
                if (way <= best) { best = way; shift = number(s,"serverMs")+way/2-t; }
                return;
            }
            long done = number(s,"seq");
            for (var i = sent.entrySet().iterator(); i.hasNext();) { var e = i.next(); if (e.getKey() <= done) { answers.add((int)(t-e.getValue())); i.remove(); } }
            String was = phase;
            phase = word(s,"phase");
            if (round != number(s,"round") || plan.isEmpty() && number(s,"seed") != 0) {
                round = number(s,"round");
                if (number(s,"seed") != 0) {
                    length = number(s,"length");
                    plan = Hunt.plan((int)number(s,"seed"),(int)length);
                    start = number(s,"startMs");
                    hp = plan.stream().mapToInt(x -> Hunt.HEALTH[x.kind()]).toArray();
                    fired = target = asked = 0; ammo = 17; reload = -1; nextShot = 0;
                }
            }
            if (phase.equals("END") && !was.equals("END")) {
                if (word(s,"reason").equals("time")) matches++;
                lost += Math.abs(fired-(int)number(s,"shots"));
                send("rematch",0,0);
            }
        }
        synchronized void step() {
            long t = now();
            if (t >= nextPing) { nextPing = t+(best == Long.MAX_VALUE ? 400 : 2000); raw("{\"action\":\"ping\",\"name\":\"\",\"round\":"+round+",\"seq\":0,\"weapon\":0,\"marker\":"+(best == Long.MAX_VALUE ? 0 : Math.max(1,best))+",\"at\":"+t+"}"); }
            if (!phase.equals("PLAY") || plan.isEmpty()) return;
            long at = t+shift-start;
            if (at > length) { if (asked++ == 0) send("done",0,0); return; }
            if (at < nextShot || at < 0 || at > length-50) return;
            if (reload >= 0) { if (at < reload+1650) return; reload = -1; ammo = 17; }
            if (ammo == 0) { send("reload",0,at); reload = at; return; }
            while (target < hp.length && hp[target] <= 0) target++;
            boolean hit = target < hp.length && plan.get(target).at()+300 <= at;
            if (hit) hp[target] -= 20;
            send("fire",hit ? target+1 : 0,at);
            fired++; ammo--;
            nextShot = at+330+ThreadLocalRandom.current().nextInt(500);
        }
    }
    static double part(int[] a, double p) { return a.length == 0 ? 0 : a[(int)Math.min(a.length-1,a.length*p)]; }
    static long memory(String pid) throws Exception {
        if (pid.equals("0")) return 0;
        var p = new ProcessBuilder("powershell","-NoProfile","-Command","[int]((Get-Process -Id "+pid+").WorkingSet64/1MB)").start();
        return Long.parseLong(new String(p.getInputStream().readAllBytes()).trim());
    }
    public static void main(String[] a) throws Exception {
        host = a[0];
        if (!host.matches("(127\\.0\\.0\\.1|localhost):\\d+")) throw new IllegalArgumentException("Only an own local server");
        double minutes = Double.parseDouble(a[2]);
        int[] lags = Arrays.stream(a[3].split(",")).mapToInt(Integer::parseInt).toArray();
        System.out.println("players  finished  lost  errors  cpu%core  heapMB  ramMB  in B/s/player  out B/s/player  answer ms by added way (mean/P95/P99)");
        for (String size : a[1].split(",")) {
            closing = false;
            var players = new ArrayList<Player>();
            for (int i = 0; i < Integer.parseInt(size); i++) {
                Player p = new Player(lags[i/2%lags.length]);
                p.token = word(call("POST","/guest",null),"token");
                p.code = i%2 == 0 ? word(call("POST","/create?hunt=true&seconds=60",p.token),"code") : players.get(i-1).code;
                if (i%2 == 1) call("POST","/join/"+p.code,p.token);
                p.round = 1;
                p.open();
                players.add(p);
            }
            for (Player p : players) p.send("calibrate",0,0);
            Thread.sleep(1500);
            for (Player p : players) p.send("ready",0,0);
            Thread.sleep(3000);
            String before = call("GET","/metrics",null);
            long from = System.nanoTime(), until = from+(long)(minutes*60e9), top = 0, heap = 0, look = 0;
            for (Player p : players) p.answers.clear();
            while (System.nanoTime() < until) {
                for (Player p : players) p.step();
                if (System.nanoTime() > look) { look = System.nanoTime()+10_000_000_000L; top = Math.max(top,memory(a[4])); heap = Math.max(heap,number(call("GET","/metrics",null),"heapMb")); }
                Thread.sleep(10);
            }
            String after = call("GET","/metrics",null);
            double seconds = (System.nanoTime()-from)/1e9;
            closing = true;
            int done = players.stream().mapToInt(p -> p.matches).sum()/2, lost = players.stream().mapToInt(p -> p.lost).sum(), errors = players.stream().mapToInt(p -> p.errors.get()).sum();
            var line = new StringBuilder();
            for (int lag : lags) {
                int[] all = players.stream().filter(p -> p.lag == lag).flatMap(p -> p.answers.stream()).mapToInt(x -> x).sorted().toArray();
                if (all.length > 0) line.append(String.format(Locale.ROOT," +%d: %.0f/%.0f/%.0f",lag,Arrays.stream(all).average().orElse(0),part(all,.95),part(all,.99)));
            }
            System.out.printf(Locale.ROOT,"%7s  %8d  %4d  %6d  %8.1f  %6d  %5d  %13.0f  %14.0f %s%n",size,done,lost,errors,
                    (number(after,"cpuMs")-number(before,"cpuMs"))/seconds/10,heap,top,(number(after,"bytesIn")-number(before,"bytesIn"))/seconds/players.size(),
                    (number(after,"bytesOut")-number(before,"bytesOut"))/seconds/players.size(),line);
            for (Player p : players) { p.ws.abort(); try { call("POST","/leave",p.token); } catch (IOException ignored) {} }
            Thread.sleep(500);
        }
        timer.shutdownNow();
        System.exit(0);
    }
}
