package arena;

import jakarta.servlet.http.HttpServletRequest;
import jakarta.websocket.Session;
import org.slf4j.LoggerFactory;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.server.ResponseStatusException;

import java.security.SecureRandom;
import java.util.*;

import static org.springframework.http.HttpStatus.*;

@RestController
@org.springframework.boot.context.properties.EnableConfigurationProperties(DuelRules.class)
public class Arena {
    static final class Guest {
        final UUID id = UUID.randomUUID();
        Room room;
        int slot;
        Session socket;
        long seen, window;
        int count, misses;
        long missedAt;
        boolean sending;
        Guest(long now) { seen = now; }
        Room.Seat seat() { return room.seats[slot]; }
        Room.State view() { return room.view(slot, now()); }
    }
    private final JdbcTemplate db;
    private final DuelRules duelRules;
    private final SecureRandom random = new SecureRandom();
    private final Map<String,Guest> guests = new HashMap<>();
    private final Map<String,Room> rooms = new HashMap<>();
    private final com.fasterxml.jackson.databind.ObjectMapper json;
    private long matches;
    private static final long origin = System.nanoTime();
    static long now() { return (System.nanoTime()-origin)/1000000; }

    Arena(JdbcTemplate db, com.fasterxml.jackson.databind.ObjectMapper json, DuelRules duelRules) {
        this.duelRules = duelRules;
        this.db = db;
        this.json = json;
    }

    @GetMapping("/health") Map<String,String> health() { return Map.of("status","up"); }

    @GetMapping("/metrics") synchronized Object metrics() {
        return Map.of("rooms",rooms.size(),"guests",guests.size(),"matches",matches);
    }

    @PostMapping("/guest") synchronized Object guest() {
        if (guests.size() >= 512) throw new ResponseStatusException(TOO_MANY_REQUESTS);
        var token = UUID.randomUUID().toString();
        guests.put("Bearer " + token, new Guest(now()));
        return Map.of("token", token);
    }

    synchronized Guest require(HttpServletRequest request, boolean inRoom) {
        Guest g = guests.get(request.getHeader("Authorization"));
        if (g == null) throw new ResponseStatusException(UNAUTHORIZED);
        if (inRoom && g.room == null) throw new ResponseStatusException(CONFLICT);
        g.seen = now();
        return g;
    }

    @GetMapping("/profile") synchronized Object profile(HttpServletRequest r) {
        return Map.of("id", require(r,false).id, "weapons",List.of(0,1,2), "duelWeapons",List.of(0,1,2,3,4,5,6,7,8,9));
    }

    @GetMapping("/history") synchronized Object history(HttpServletRequest r) {
        return db.queryForList("select * from results where player=? order by ended_at desc limit 50",require(r,false).id).stream().map(Arena::upper).toList();
    }

    @GetMapping("/stats") synchronized Object stats(HttpServletRequest r) {
        return upper(db.queryForMap("select count(*) games, count(case when outcome='win' then 1 end) wins, " +
                "coalesce(sum(hits),0) hits, coalesce(sum(shots),0) shots, coalesce(sum(score),0) score " +
                "from results where player=?",require(r,false).id));
    }
    // The names of the columns in the answers do not depend on the database.
    static Map<String,Object> upper(Map<String,Object> row) {
        var out = new LinkedHashMap<String,Object>();
        row.forEach((k,v) -> out.put(k.toUpperCase(Locale.ROOT),v));
        return out;
    }

    @PostMapping("/create") synchronized Room.State create(HttpServletRequest r, @RequestParam(defaultValue="false") boolean duel) {
        var g = require(r,false);
        if (g.room != null) throw new ResponseStatusException(CONFLICT);
        String code;
        do code = Integer.toString(100000+random.nextInt(900000)); while (rooms.containsKey(code));
        g.room = new Room(code,g.id,now(),duel ? duelRules : null);
        g.slot = 0;
        rooms.put(code,g.room);
        return g.view();
    }

    @PostMapping("/join/{code}") synchronized Room.State join(HttpServletRequest r, @PathVariable String code) {
        var g = require(r,false);
        // Six digits are easy to guess in a loop: ten wrong codes a minute for one guest.
        long t = now();
        if (t-g.missedAt >= 60000) { g.missedAt = t; g.misses = 0; }
        if (g.misses >= 10) throw new ResponseStatusException(TOO_MANY_REQUESTS);
        Room room = rooms.get(code);
        if (room == null) {
            g.misses++;
            throw new ResponseStatusException(NOT_FOUND);
        }
        if (g.room != null || room.phase != Room.Phase.LOBBY || room.seats[1].guest != null)
            throw new ResponseStatusException(CONFLICT);
        g.room = room;
        g.slot = 1;
        room.seats[1] = new Room.Seat(g.id,now());
        room.seats[1].hp = room.health();
        return g.view();
    }

    @GetMapping("/state") synchronized Room.State state(HttpServletRequest r) { return require(r,true).view(); }

    @PostMapping("/leave") synchronized void leave(HttpServletRequest r) {
        Guest g = require(r,true);
        g.room.tick(now());
        g.room.forfeit(2-g.slot, now());
        persist(g.room);
        g.room.phase = Room.Phase.CLOSED;
        release(g.room);
    }

    private void release(Room room) {
        rooms.remove(room.code);
        for (Guest g : guests.values()) {
            if (g.room != room) continue;
            Session old = g.socket;
            String payload = encode(g);
            g.socket = null;
            g.room = null;
            if (old != null && old.isOpen()) {
                try { old.getAsyncRemote().sendText(payload, result -> close(old)); }
                catch (RuntimeException ex) { close(old); }
            }
        }
    }

    private void persist(Room room) {
        if (!room.pending) return;
        for (int i=0; i<2; i++) {
            var p = room.seats[i];
            String outcome = room.winner == 0 ? "draw" : room.winner == i+1 ? "win" : "loss";
            // Two plain commands instead of MERGE: the same in H2 and in PostgreSQL.
            if (db.update("update results set outcome=?,score=?,shots=?,hits=? where player=? and match_id=?", outcome, p.score, p.shots, p.hits, p.guest, room.match) == 0)
                db.update("insert into results(player,match_id,outcome,score,shots,hits) values(?,?,?,?,?,?)",
                        p.guest, room.match, outcome, p.score, p.shots, p.hits);
        }
        room.pending = false;
        matches++;
        LoggerFactory.getLogger(Arena.class).info("duel completed");
    }

    static void close(Session socket) {
        try { socket.close(); } catch (Exception ignored) {}
    }

    synchronized void connect(Guest g, Room room, Session socket) {
        if (room != g.room || room == null) { close(socket); return; }
        var old = g.socket;
        g.socket = socket;
        g.sending = false;
        g.seat().online = true;
        socket.setMaxTextMessageBufferSize(512);
        socket.getAsyncRemote().setSendTimeout(1500);
        if (old != null) close(old);
    }

    synchronized void disconnect(Guest g, Session socket) {
        if (socket != g.socket) return;
        g.socket = null;
        g.seat().online = false;
        g.seat().disconnected = now();
        g.seat().ready = false;
        g.seat().charging = -1;
        g.room.tick(g.seat().disconnected);
    }

    synchronized void receive(Guest g, Session socket, String text) {
        if (g.socket != socket) return;
        long t = now();
        if (t - g.window >= 1000) { g.window = t; g.count = 0; }
        if (++g.count > 30) { close(socket); return; }
        try {
            Room.Command cmd = json.readerFor(Room.Command.class)
                    .with(com.fasterxml.jackson.databind.DeserializationFeature.FAIL_ON_TRAILING_TOKENS)
                    .with(com.fasterxml.jackson.databind.DeserializationFeature.FAIL_ON_NULL_FOR_PRIMITIVES)
                    .with(com.fasterxml.jackson.databind.DeserializationFeature.FAIL_ON_UNKNOWN_PROPERTIES)
                    .readValue(text);
            if (cmd == null) return;
            g.room.input(g.slot,cmd,t);
            persist(g.room);
        } catch (java.io.IOException ignored) { /* Invalid commands never enter simulation. */ }
    }

    private String encode(Guest g) {
        try { return json.writeValueAsString(g.view()); }
        catch (java.io.IOException ex) { throw new IllegalStateException(ex); }
    }

    @Scheduled(fixedDelay=100)
    synchronized void broadcast() {
        long t = now();
        for (Room room : List.copyOf(rooms.values())) {
            room.tick(t);
            persist(room);
            if (room.phase == Room.Phase.CLOSED) release(room);
        }
        guests.values().removeIf(g -> {
            if (g.room != null || t-g.seen < 1800000) return false;
            db.update("delete from results where player=?",g.id);
            return true;
        });
        for (Guest g : guests.values()) {
            Session socket = g.socket;
            if (socket == null || g.sending || !socket.isOpen()) continue;
            g.seen = t;
            g.sending = true;
            try {
                socket.getAsyncRemote().sendText(encode(g), result -> {
                    synchronized (Arena.this) {
                        if (socket == g.socket) g.sending = false;
                    }
                    if (!result.isOK()) close(socket);
                });
            } catch (RuntimeException ex) { close(socket); }
        }
    }
}
