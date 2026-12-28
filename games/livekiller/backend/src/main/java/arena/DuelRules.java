package arena;

import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.boot.context.properties.bind.DefaultValue;

/** Per-server duel settings. Times are milliseconds, including the countdown in the break. */
@ConfigurationProperties("arena.duel")
record DuelRules(@DefaultValue("2") int players, @DefaultValue("3") int bestOf,
                 @DefaultValue("100") int health, @DefaultValue("60000") int roundMs,
                 @DefaultValue("3000") int countdownMs, @DefaultValue("5000") int breakMs,
                 @DefaultValue("15000") int overtimeMs, @DefaultValue("15000") int reconnectMs,
                 @DefaultValue("80") int simultaneousMs) {
    DuelRules {
        if (players != 2 || bestOf < 1 || bestOf > 15 || bestOf % 2 == 0 || health < 1 || health > 1000
                || countdownMs < 100 || breakMs <= countdownMs || roundMs < 500 || overtimeMs < 500
                || reconnectMs < 1000 || simultaneousMs < 1 || simultaneousMs > 120)
            throw new IllegalArgumentException("Invalid arena.duel settings");
    }

    int target() { return bestOf / 2 + 1; }
}