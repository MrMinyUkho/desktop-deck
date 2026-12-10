package local.desktopdeck.probe;

import org.json.JSONObject;

import java.util.HashSet;
import java.util.UUID;

/** Builds outgoing command and active-screen messages and tracks unacknowledged commands. */
final class CommandSender {
    private final TcpDeckTransport transport;
    private final HashSet<String> pending = new HashSet<String>();
    private long sequence;
    private volatile String sessionId = "";

    CommandSender(TcpDeckTransport transport) {
        this.transport = transport;
    }

    void beginSession(String newSessionId) {
        sessionId = newSessionId;
        sequence = 0;
        pending.clear();
    }

    void clearPending() {
        pending.clear();
    }

    void acknowledge(String key) {
        pending.remove(key);
    }

    void sendCommand(
            String widgetId, long revision, double value, String application, String operation) {
        if (pending.size() >= ProtocolConstants.MAX_PENDING_COMMANDS) {
            return;
        }
        try {
            String id = newId();
            pending.add(id);
            if (!transport.enqueue(
                    message(ProtocolConstants.TYPE_COMMAND, id)
                            .put(ProtocolConstants.KEY_WIDGET_ID, widgetId)
                            .put(ProtocolConstants.KEY_REVISION, revision)
                            .put(ProtocolConstants.KEY_SESSION, sessionId)
                            .put(ProtocolConstants.KEY_SEQUENCE, ++sequence)
                            .put(ProtocolConstants.KEY_VALUE, value)
                            .put(ProtocolConstants.KEY_APPLICATION, application)
                            .put(ProtocolConstants.KEY_OPERATION, operation))) {
                pending.remove(id);
            }
        } catch (Exception ignored) {
        }
    }

    void announceScreen(String screenId, boolean visible) {
        try {
            transport.enqueue(
                    message(ProtocolConstants.TYPE_ACTIVE_SCREEN, newId())
                            .put(ProtocolConstants.KEY_SCREEN_ID, screenId)
                            .put(ProtocolConstants.KEY_VISIBLE, visible));
        } catch (Exception ignored) {
        }
    }

    private static String newId() {
        return UUID.randomUUID().toString().replace("-", "");
    }

    private static JSONObject message(String type, String id) throws Exception {
        return new JSONObject()
                .put(ProtocolConstants.KEY_VERSION, ProtocolConstants.VERSION)
                .put(ProtocolConstants.KEY_TYPE, type)
                .put(ProtocolConstants.KEY_ID, id);
    }
}
