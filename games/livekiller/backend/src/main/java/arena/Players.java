package arena;

import com.fasterxml.jackson.databind.JsonNode;
import com.fasterxml.jackson.databind.ObjectMapper;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.web.bind.annotation.*;
import org.springframework.web.server.ResponseStatusException;

import java.nio.charset.StandardCharsets;
import java.security.*;
import java.sql.Timestamp;
import java.time.*;
import java.util.*;

import static org.springframework.http.HttpStatus.*;

/** Saves, leaderboards and the journal of the solo game. The game works without any of it. */
@RestController
@RequestMapping("/v1")
public class Players {
    record Key(String key) {}
    record Saved(int revision, JsonNode body) {}
    record Score(UUID run, String mode, int grade, int score, int seconds, int wave) {}
    record Row(int place, String player, int score, int seconds, int wave, boolean me) {}
    record Note(UUID id, String name, int value, String text, long at) {}

    static final Set<String> MODES = Set.of("survival","onelife","bosshunt","defend");
    static final Set<String> NOTES = Set.of("first_run","ready","session","session_end","game","win","loss","grade","weapon","medkit",
            "duty","honour","gift","video","video_reward","purchase","error");
    private final JdbcTemplate db;
    private final ObjectMapper json;
    private final String admin;
    private final Clock clock;
    private final SecureRandom random = new SecureRandom();

    @org.springframework.beans.factory.annotation.Autowired
    Players(JdbcTemplate db, ObjectMapper json, @Value("${arena.admin:}") String admin) { this(db, json, admin, Clock.systemUTC()); }
    Players(JdbcTemplate db, ObjectMapper json, String admin, Clock clock) {
        this.db = db; this.json = json; this.admin = admin; this.clock = clock;
    }

    static String hash(String key) {
        try { return HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(key.getBytes(StandardCharsets.UTF_8))); }
        catch (NoSuchAlgorithmException e) { throw new IllegalStateException(e); }
    }
    private UUID player(String header) {
        if (header == null || !header.startsWith("Key ") || header.length() != 68) throw new ResponseStatusException(UNAUTHORIZED);
        var found = db.queryForList("select id from players where key_hash=?", UUID.class, hash(header.substring(4)));
        if (found.isEmpty()) throw new ResponseStatusException(UNAUTHORIZED);
        return found.get(0);
    }
    private static void require(boolean ok) { if (!ok) throw new ResponseStatusException(BAD_REQUEST); }
    private Timestamp now() { return Timestamp.from(clock.instant()); }

    /** The key is shown once; only its hash is kept. */
    @PostMapping("/player") Key player() {
        byte[] raw = new byte[32];
        random.nextBytes(raw);
        String key = HexFormat.of().formatHex(raw);
        db.update("insert into players(id,key_hash,created_at) values(?,?,?)", UUID.randomUUID(), hash(key), now());
        return new Key(key);
    }
    @DeleteMapping("/player") void forget(@RequestHeader(value="Authorization",required=false) String who) {
        db.update("delete from players where id=?", player(who));
    }

    @GetMapping("/save") Saved load(@RequestHeader(value="Authorization",required=false) String who) {
        return load(player(who));
    }
    private Saved load(UUID p) {
        var found = db.query("select revision,body from saves where player=?", (r,i) -> {
            try { return new Saved(r.getInt(1), json.readTree(r.getString(2))); }
            catch (java.io.IOException e) { throw new IllegalStateException(e); }
        }, p);
        return found.isEmpty() ? new Saved(0,null) : found.get(0);
    }
    /**
     * A save replaces only the revision it was made from. Another phone was faster: 409 with the newer save, the game joins both
     * (Progress.Merge) and tries again. The same request twice is harmless.
     */
    @PutMapping("/save") ResponseEntity<Saved> store(@RequestHeader(value="Authorization",required=false) String who, @RequestBody Saved save) {
        UUID p = player(who);
        require(save.body() != null && save.body().isObject() && save.body().path("version").isInt() && save.body().path("xp").asInt(-1) >= 0 && save.revision() >= 0);
        String text = save.body().toString();
        if (text.length() > 60000) throw new ResponseStatusException(PAYLOAD_TOO_LARGE);
        int changed;
        if (save.revision() == 0) {
            try { changed = db.update("insert into saves(player,revision,body,changed_at) values(?,1,?,?)", p, text, now()); }
            catch (DuplicateKeyException e) { changed = 0; }
        } else changed = db.update("update saves set revision=revision+1, body=?, changed_at=? where player=? and revision=?", text, now(), p, save.revision());
        Saved held = load(p);
        if (changed == 1 || held.revision() == save.revision()+1 && save.body().equals(held.body())) return ResponseEntity.ok(new Saved(save.revision()+1,null));
        return ResponseEntity.status(CONFLICT).body(held);
    }

    /** A result is taken once by the number of its run and only when it is possible at all. This stops nonsense, not a skilled cheat. */
    @PostMapping("/scores") void score(@RequestHeader(value="Authorization",required=false) String who, @RequestBody Score s) {
        UUID p = player(who);
        require(s.run() != null && s.mode() != null && MODES.contains(s.mode()) && s.grade() >= 0 && s.grade() <= 2 && s.seconds() >= 1 && s.seconds() <= 7200
                && s.score() >= 0 && s.score() <= 400L*s.seconds() && s.wave() >= 0 && s.wave() <= 1+s.seconds()/2);
        try {
            db.update("insert into scores(run,player,mode,grade,score,seconds,wave,made_at) values(?,?,?,?,?,?,?,?)",
                    s.run(), p, s.mode(), s.grade(), s.score(), s.seconds(), s.wave(), now());
        } catch (DuplicateKeyException ignored) { /* sent again after a lost answer */ }
    }
    @GetMapping("/scores") List<Row> board(@RequestHeader(value="Authorization",required=false) String who, @RequestParam String mode,
                                          @RequestParam(defaultValue="1") int grade, @RequestParam(defaultValue="all") String period) {
        UUID p = player(who);
        require(MODES.contains(mode) && Set.of("day","week","all").contains(period));
        Instant from = period.equals("all") ? Instant.EPOCH : clock.instant().minus(Duration.ofDays(period.equals("day") ? 1 : 7));
        // One line for a player: the best result, the earlier of two equal ones.
        var best = new LinkedHashMap<UUID,Row>();
        db.query("select player,score,seconds,wave from scores where mode=? and grade=? and made_at>=? order by score desc, made_at limit 5000", r -> {
            UUID id = r.getObject(1, UUID.class);
            if (!best.containsKey(id)) best.put(id, new Row(best.size()+1, "Hunter "+id.toString().substring(0,4).toUpperCase(), r.getInt(2), r.getInt(3), r.getInt(4), id.equals(p)));
        }, mode, grade, Timestamp.from(from));
        return best.values().stream().filter(r -> r.place() <= 50 || r.me()).toList();
    }

    /** Notes that the player has allowed. Known names only, each number once: no pictures, no maps of rooms. */
    @PostMapping("/notes") Map<String,Integer> notes(@RequestHeader(value="Authorization",required=false) String who, @RequestBody List<Note> list) {
        UUID p = player(who);
        require(list.size() <= 100);
        long now = clock.instant().getEpochSecond();
        int taken = 0;
        for (Note n : list) {
            if (n == null || n.id() == null || n.name() == null || !NOTES.contains(n.name()) || n.at() > now+86400 || n.at() < now-90*86400L || n.text() != null && n.text().length() > 60) continue;
            try { taken += db.update("insert into notes(id,player,name,amount,detail,made_at) values(?,?,?,?,?,?)", n.id(), p, n.name(), n.value(), n.text() == null ? "" : n.text(), Timestamp.from(Instant.ofEpochSecond(n.at()))); }
            catch (DuplicateKeyException ignored) { /* sent again */ }
        }
        return Map.of("taken", taken);
    }
    /** Numbers of the owner: active players and who came back. Without ARENA_ADMIN this page does not exist. */
    @GetMapping("/report") Map<String,Object> report(@RequestHeader(value="Authorization",required=false) String who) {
        if (admin.length() < 24 || who == null || !MessageDigest.isEqual(("Key "+admin).getBytes(StandardCharsets.UTF_8), who.getBytes(StandardCharsets.UTF_8))) throw new ResponseStatusException(NOT_FOUND);
        LocalDate today = LocalDate.now(clock.withZone(ZoneOffset.UTC));
        var days = new HashMap<UUID,TreeSet<LocalDate>>();
        db.query("select player,made_at from notes", r -> { days.computeIfAbsent(r.getObject(1,UUID.class), k -> new TreeSet<>()).add(r.getTimestamp(2).toInstant().atZone(ZoneOffset.UTC).toLocalDate()); });
        var out = new LinkedHashMap<String,Object>();
        for (int n : new int[]{1,7,30}) out.put(n == 1 ? "dau" : n == 7 ? "wau" : "mau", days.values().stream().filter(d -> !d.last().isBefore(today.minusDays(n-1))).count());
        for (int n : new int[]{1,3,7,30}) {
            // Only players whose n-th day is already over can have come back.
            long old = days.values().stream().filter(d -> d.first().isBefore(today.minusDays(n))).count();
            long back = days.values().stream().filter(d -> d.first().isBefore(today.minusDays(n)) && d.contains(d.first().plusDays(n))).count();
            out.put("d"+n, old == 0 ? null : 100*back/old);
        }
        out.put("events", db.queryForList("select name, count(*) as n, count(distinct player) as players from notes group by name order by name"));
        return out;
    }
}
