package local.desktopdeck.probe;

/**
 * Protocol constants of the deck server. Values must stay in sync with Windows:
 * LIMIT with Ndjson.MaxBytes (windows/TransportProbe/Ndjson.cs), WIDGET_TYPES with
 * Types and PORT with TcpPort in windows/DesktopDeck/Configuration.cs, SOCKET_TIMEOUT_MILLIS
 * with the receive watchdog in windows/DesktopDeck/DeckRuntime.cs.
 */
final class ProtocolConstants {
    static final int LIMIT = 65536;
    static final int PORT = 8765;
    static final int SOCKET_TIMEOUT_MILLIS = 15000;
    static final int VERSION = 1;
    static final String TYPE_HELLO = "hello";
    static final String TYPE_HELLO_ACK = "hello_ack";
    static final String TYPE_DIAGNOSTICS_REQUEST = "diagnostics_request";
    static final String TYPE_DIAGNOSTICS = "diagnostics";
    static final String TYPE_PING = "ping";
    static final String TYPE_PONG = "pong";
    static final String TYPE_CONFIG = "config";
    static final String TYPE_RESOURCES = "resources";
    static final String TYPE_ICON = "icon";
    static final String TYPE_ICON_ACK = "icon_ack";
    static final String TYPE_STATE = "state";
    static final String TYPE_COMMAND_ACK = "command_ack";
    static final String TYPE_COMMAND = "command";
    static final String TYPE_ACTIVE_SCREEN = "active_screen";
    static final int MAX_PENDING_COMMANDS = 8;
    static final String KEY_WIDGET_ID = "widgetId";
    static final String KEY_REVISION = "revision";
    static final String KEY_SESSION = "session";
    static final String KEY_SEQUENCE = "sequence";
    static final String KEY_VALUE = "value";
    static final String KEY_APPLICATION = "application";
    static final String KEY_OPERATION = "operation";
    static final String KEY_SCREEN_ID = "screenId";
    static final String KEY_VISIBLE = "visible";
    static final String KEY_VERSION = "v";
    static final String KEY_TYPE = "type";
    static final String KEY_ID = "id";
    static final String KEY_API = "api";
    static final String KEY_MODEL = "model";
    static final String KEY_CAPABILITIES = "capabilities";
    static final String KEY_ICONS = "icons";
    static final String KEY_TEXT = "text";
    static final String KEY_OK = "ok";
    static final String KEY_ERROR = "error";
    static final String KEY_CONFIG = "config";
    static final String KEY_VALUES = "values";
    static final String KEY_STATE = "state";
    static final String KEY_VALID_FOR_SECONDS = "validForSeconds";
    static final String KEY_CONTROL_REVISION = "controlRevision";
    static final String CAPABILITY_LAYOUT = "layout";
    static final String CAPABILITY_MODULES = "modules";
    static final String CAPABILITY_ASSETS = "assets";
    static final String CAPABILITY_DIAGNOSTICS = "diagnostics";
    static final String CAPABILITY_MAX_FRAME_BYTES = "maxFrameBytes";
    static final String[] WIDGET_TYPES = {
        FeatureContract.CHECKLIST,
        NotesContract.TYPE,
        "disk_usage",
        "system_monitor",
        "media_controls",
        "action_button",
        "master_volume",
        "application_volume",
        "audio_mixer",
        "tablet_brightness",
        "microphone",
        "mute",
        "cpu_monitor",
        "gpu_monitor",
        "ram_monitor",
        "game_mode",
        "monitoring",
        "connection_status",
        "clock",
        "label",
        "battery"
    };
    static final String[] CONTROL_KEYS = {
        FeatureContract.AUDIO_OUTPUTS,
        "volume",
        "muted",
        "micMuted",
        "gameMode",
        "monitoring",
        "sessions",
        "mediaPlaying",
        "mediaTitle",
        "mediaArtist",
        "mediaSource"
    };

    private ProtocolConstants() {
    }
}
