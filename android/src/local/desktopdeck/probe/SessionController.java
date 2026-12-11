package local.desktopdeck.probe;

import android.os.Build;

import org.json.JSONObject;

import java.io.IOException;
import java.io.InputStream;
import java.net.Socket;

/** Reads protocol messages of one connection, enforces the handshake and dispatches them. */
final class SessionController {
    interface Host {
        void onProfileCatalog(JSONObject packet);
        boolean isRunning();

        void onSessionStarted(String sessionId, Socket socket);

        void applyConfiguration(JSONObject next, String id, Socket socket) throws Exception;

        void pruneIcons() throws Exception;

        void onState(JSONObject values, long validMillis, long controlRevision);

        void onCommandAck(
                String key, boolean ok, String error, JSONObject changes, long ackRevision);
    }

    private final Host host;
    private final TcpDeckTransport transport;
    private final IconStore icons;
    private final DiagnosticsJournal diagnostics;

    SessionController(
            Host host,
            TcpDeckTransport transport,
            IconStore icons,
            DiagnosticsJournal diagnostics) {
        this.host = host;
        this.transport = transport;
        this.icons = icons;
        this.diagnostics = diagnostics;
    }

    void run(Socket socket, InputStream input) throws Exception {
        boolean hello = false;
        while (host.isRunning()) {
            JSONObject m = NdjsonCodec.read(input);
            String type = m.getString(ProtocolConstants.KEY_TYPE);
            String id = m.getString(ProtocolConstants.KEY_ID);
            if (!hello) {
                if (!type.equals(ProtocolConstants.TYPE_HELLO)) {
                    throw new IOException("Handshake required");
                }
                transport.write(helloAck(id), socket);
                diagnostics.log("usb.connected", "");
                hello = true;
                host.onSessionStarted(id, socket);
                continue;
            }
            dispatch(type, id, m, socket);
        }
    }

    private void dispatch(String type, String id, JSONObject m, Socket socket) throws Exception {
        if (type.equals(ProtocolConstants.TYPE_DIAGNOSTICS_REQUEST)) {
            transport.write(
                    reply(ProtocolConstants.TYPE_DIAGNOSTICS, id)
                            .put(ProtocolConstants.KEY_TEXT, diagnostics.readTail()),
                    socket);
        } else if (type.equals(ProtocolConstants.TYPE_PING)) {
            transport.write(reply(ProtocolConstants.TYPE_PONG, id), socket);
        } else if (type.equals(ProtocolConstants.TYPE_CONFIG)) {
            host.applyConfiguration(m.getJSONObject(ProtocolConstants.KEY_CONFIG), id, socket);
        } else if (type.equals(ProtocolConstants.TYPE_RESOURCES)) {
            icons.announce(m.getJSONArray(ProtocolConstants.KEY_ICONS));
            host.pruneIcons();
        } else if (type.equals(ProtocolConstants.TYPE_ICON)) {
            boolean ok = icons.store(id, m);
            transport.write(
                    reply(ProtocolConstants.TYPE_ICON_ACK, id)
                            .put(ProtocolConstants.KEY_OK, ok),
                    socket);
        } else if (type.equals(FeatureContract.PROFILE_CATALOG)) {
            host.onProfileCatalog(m);
        } else if (type.equals(ProtocolConstants.TYPE_STATE)) {
            JSONObject values = m.getJSONObject(ProtocolConstants.KEY_VALUES);
            long validMillis =
                    Math.max(
                                    10,
                                    Math.min(
                                            75,
                                            m.optInt(ProtocolConstants.KEY_VALID_FOR_SECONDS, 15)))
                            * 1000L;
            host.onState(
                    values, validMillis, m.optLong(ProtocolConstants.KEY_CONTROL_REVISION, 0));
        } else if (type.equals(ProtocolConstants.TYPE_COMMAND_ACK)) {
            boolean ok = m.getBoolean(ProtocolConstants.KEY_OK);
            if (!ok) {
                diagnostics.log("command.ack", "failed");
            }
            host.onCommandAck(
                    id,
                    ok,
                    m.optString(ProtocolConstants.KEY_ERROR, ""),
                    m.optJSONObject(ProtocolConstants.KEY_STATE),
                    m.optLong(ProtocolConstants.KEY_CONTROL_REVISION, 0));
        } else {
            throw new IOException("Unknown message");
        }
    }

    private JSONObject reply(String type, String id) throws Exception {
        return new JSONObject()
                .put(ProtocolConstants.KEY_VERSION, ProtocolConstants.VERSION)
                .put(ProtocolConstants.KEY_TYPE, type)
                .put(ProtocolConstants.KEY_ID, id);
    }

    private JSONObject helloAck(String id) throws Exception {
        return reply(ProtocolConstants.TYPE_HELLO_ACK, id)
                .put(ProtocolConstants.KEY_API, Build.VERSION.SDK_INT)
                .put(ProtocolConstants.KEY_MODEL, Build.MODEL)
                .put(
                        ProtocolConstants.KEY_CAPABILITIES,
                        new JSONObject()
                                .put(FeatureContract.CAPABILITY, true)
                                .put(ProtocolConstants.CAPABILITY_LAYOUT, true)
                                .put(ProtocolConstants.CAPABILITY_MODULES, true)
                                .put(ProtocolConstants.CAPABILITY_ASSETS, true)
                                .put(ProtocolConstants.CAPABILITY_DIAGNOSTICS, true)
                                .put(
                                        ProtocolConstants.CAPABILITY_MAX_FRAME_BYTES,
                                        ProtocolConstants.LIMIT))
                .put(ProtocolConstants.KEY_ICONS, icons.cachedIds());
    }
}
