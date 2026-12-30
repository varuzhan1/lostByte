package arena;

import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.boot.context.properties.bind.DefaultValue;

/** Settings of the hunt: two players, each with the same flies in the own room. Times are milliseconds. */
@ConfigurationProperties("arena.hunt")
record HuntRules(@DefaultValue("90") int seconds, @DefaultValue("4000") int countdownMs,
                 @DefaultValue("15000") int reconnectMs, @DefaultValue("180000") int lobbyMs,
                 @DefaultValue("1500") int graceMs, @DefaultValue("60") int slackMs) {
    static final java.util.Set<Integer> LENGTHS = java.util.Set.of(60,90,120);
    HuntRules {
        if (!LENGTHS.contains(seconds) || countdownMs < 1000 || countdownMs > 10000 || reconnectMs < 1000 || reconnectMs > 60000
                || lobbyMs < 15000 || graceMs < 0 || graceMs > 5000 || slackMs < 0 || slackMs > 100)
            throw new IllegalArgumentException("Invalid arena.hunt settings");
    }
}
