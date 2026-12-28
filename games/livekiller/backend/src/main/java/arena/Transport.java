package arena;

import jakarta.servlet.*;
import jakarta.servlet.http.*;
import jakarta.websocket.*;
import jakarta.websocket.server.*;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;
import org.springframework.web.server.ResponseStatusException;

import java.io.IOException;
import java.util.HashMap;
import java.util.Map;

@Component
public class Transport extends OncePerRequestFilter {
    private final Arena arena;
    private final Map<String,Integer> requests = new HashMap<>();
    private long window;

    public Transport(Arena arena) { this.arena = arena; }

    synchronized boolean allowed(String address) {
        if (Arena.now()-window >= 1000) { window = Arena.now(); requests.clear(); }
        return requests.merge(address,1,Integer::sum) <= 60;
    }

    @Override
    protected void doFilterInternal(HttpServletRequest req, HttpServletResponse res, FilterChain chain)
            throws ServletException, IOException {
        res.setHeader("Cache-Control","no-store");
        if (!allowed(req.getRemoteAddr())) { res.setStatus(429); return; }
        if (req.getHeader("Origin") != null) { res.setStatus(403); return; }
        if (!"/play".equals(req.getRequestURI())) {
            chain.doFilter(req,res);
            return;
        }
        if (!"GET".equals(req.getMethod()) || !"websocket".equalsIgnoreCase(req.getHeader("Upgrade"))) {
            res.setStatus(400);
            return;
        }
        try {
            Arena.Guest g = arena.require(req,true);
            Room room = g.room;
            ServerContainer sc = (ServerContainer)req.getServletContext().getAttribute(ServerContainer.class.getName());
            ServerEndpointConfig config = ServerEndpointConfig.Builder.create(Link.class,"/play")
                    .configurator(new ServerEndpointConfig.Configurator() {
                        @Override public <T> T getEndpointInstance(Class<T> type) {
                            return type.cast(new Link(arena,g,room));
                        }
                    }).build();
            sc.upgradeHttpToWebSocket(req,res,config,Map.of());
        } catch (ResponseStatusException ex) { res.setStatus(ex.getStatusCode().value()); }
        catch (DeploymentException ex) { throw new ServletException(ex); }
    }

    public static final class Link extends Endpoint {
        final Arena arena;
        final Arena.Guest guest;
        final Room room;

        Link(Arena arena,Arena.Guest guest,Room room) {
            this.arena = arena;
            this.guest = guest;
            this.room = room;
        }

        @Override public void onOpen(Session s, EndpointConfig config) {
            s.addMessageHandler(String.class,text -> arena.receive(guest,s,text));
            arena.connect(guest,room,s);
        }
        @Override public void onClose(Session s,CloseReason reason) { arena.disconnect(guest,s); }
        @Override public void onError(Session s, Throwable cause) { Arena.close(s); }
    }
}
