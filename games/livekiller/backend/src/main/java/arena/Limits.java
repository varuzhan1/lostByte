package arena;

import org.springframework.boot.context.properties.ConfigurationProperties;
import org.springframework.boot.context.properties.bind.DefaultValue;

/** How much one server takes. address: sockets from one address; requests and messages: a second. */
@ConfigurationProperties("arena.limits")
record Limits(@DefaultValue("200") int rooms, @DefaultValue("512") int guests, @DefaultValue("8") int address,
              @DefaultValue("60") int requests, @DefaultValue("30") int messages, @DefaultValue("512") int bytes) {
    Limits {
        if (rooms < 1 || guests < 2 || address < 1 || requests < 1 || messages < 5 || bytes < 256 || bytes > 8192)
            throw new IllegalArgumentException("Invalid arena.limits settings");
    }
}
