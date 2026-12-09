package local.desktopdeck.probe;

import android.app.Activity;
import android.content.*;
import android.graphics.*;
import android.os.*;
import android.util.AtomicFile;
import android.util.Base64;
import android.view.*;
import android.widget.*;

import org.json.*;

import java.io.*;
import java.net.*;
import java.nio.*;
import java.nio.charset.*;
import java.security.MessageDigest;
import java.util.*;
import java.util.concurrent.*;

/** Native, declarative tablet terminal. No executable configuration or Windows paths. */
public final class DeckActivity extends Activity {
    static final int LIMIT = 65536;
    static final String[] TYPES = {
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
    volatile boolean running, connected, foreground;
    volatile ServerSocket server;
    volatile Socket client;
    volatile long revision;
    volatile String sessionId = "";
    long sequence;
    OutputStream output;
    JSONObject config, values = new JSONObject();
    String activeId = "";
    final Handler ui = new Handler();
    final ArrayList<Tile> tiles = new ArrayList<Tile>();
    final ThreadPoolExecutor events =
            new ThreadPoolExecutor(
                    1,
                    1,
                    0L,
                    TimeUnit.MILLISECONDS,
                    new ArrayBlockingQueue<Runnable>(8),
                    new ThreadPoolExecutor.AbortPolicy());
    FrameLayout root;
    TextView connectionLabel, addressView;
    LinearLayout navigation;
    DeckGrid grid;
    int battery = -1;
    boolean charging;
    float brightness = .8f;
    long stateReceived;
    long stateValidMillis = 15000;
    long controlRevision;
    static final String[] CONTROL_KEYS = {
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
    final HashSet<String> pending = new HashSet<String>();
    final HashSet<String> resourceIds = new HashSet<String>();

    @Override
    public void onCreate(Bundle saved) {
        super.onCreate(saved);
        journal("activity.start", "0.5.0");
        getWindow()
                .setFlags(
                        WindowManager.LayoutParams.FLAG_FULLSCREEN,
                        WindowManager.LayoutParams.FLAG_FULLSCREEN);
        getWindow().getDecorView().setSystemUiVisibility(5894);
        root = new FrameLayout(this);
        root.setBackgroundColor(Color.rgb(9, 9, 9));
        setContentView(root);
        LinearLayout body = new LinearLayout(this);
        body.setOrientation(LinearLayout.VERTICAL);
        body.setPadding(16, 10, 16, 10);
        root.addView(body, new FrameLayout.LayoutParams(-1, -1));
        LinearLayout header = new LinearLayout(this);
        header.setGravity(Gravity.CENTER_VERTICAL);
        body.addView(header, new LinearLayout.LayoutParams(-1, 40));
        TextView title = text("DESKTOP DECK", 18, Color.rgb(220, 220, 220));
        header.addView(title, new LinearLayout.LayoutParams(0, -1, 1));
        connectionLabel = text("Waiting for USB", 15, Color.rgb(163, 230, 53));
        header.addView(connectionLabel);
        grid = new DeckGrid();
        body.addView(grid, new LinearLayout.LayoutParams(-1, 0, 1));
        navigation = new LinearLayout(this);
        navigation.setGravity(Gravity.CENTER_VERTICAL);
        body.addView(navigation, new LinearLayout.LayoutParams(-1, 48));
        addressView = text("", 26, Color.rgb(242, 242, 242));
        addressView.setGravity(Gravity.CENTER);
        addressView.setPadding(40, 24, 40, 24);
        addressView.setBackgroundColor(Color.argb(220, 9, 9, 9));
        FrameLayout.LayoutParams addressParams = new FrameLayout.LayoutParams(-2, -2);
        addressParams.gravity = Gravity.CENTER;
        root.addView(addressView, addressParams);
        brightness = getPreferences(0).getFloat("brightness", .8f);
        setBrightness(brightness);
        activeId = getPreferences(0).getString("screen", "");
        try {
            config =
                    new JSONObject(
                            new String(
                                    new AtomicFile(new File(getFilesDir(), "config.json"))
                                            .readFully(),
                                    "UTF-8"));
            validate(config);
            revision = config.getLong("revision");
            render();
        } catch (Exception e) {
            config = null;
            connectionLabel.setText("Waiting for Windows configuration");
        }
        registerReceiver(batteryReceiver, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
        running = true;
        new Thread(
                        new Runnable() {
                            public void run() {
                                serve();
                            }
                        },
                        "deck-usb")
                .start();
        ui.post(clock);
    }

    TextView text(String value, int size, int color) {
        TextView v = new TextView(this);
        v.setText(value);
        v.setTextSize(size);
        v.setTextColor(color);
        v.setGravity(Gravity.CENTER_VERTICAL);
        return v;
    }

    void setBrightness(float value) {
        brightness = Math.max(.05f, Math.min(1, value));
        WindowManager.LayoutParams p = getWindow().getAttributes();
        p.screenBrightness = brightness;
        getWindow().setAttributes(p);
    }

    void repaint() {
        if (foreground) {
            for (Tile tile : tiles) tile.refreshIfChanged();
            updateConnection();
        }
    }

    volatile String address;

    static String localAddress() {
        try {
            for (NetworkInterface n : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                if (!n.isUp() || n.isLoopback()) continue;
                for (InetAddress a : Collections.list(n.getInetAddresses()))
                    if (a instanceof Inet4Address && a.isSiteLocalAddress())
                        return a.getHostAddress();
            }
        } catch (Exception ignored) {
        }
        return null;
    }

    void updateConnection() {
        address = localAddress();
        addressView.setVisibility(connected ? View.GONE : View.VISIBLE);
        if (!connected)
            addressView.setText(
                    "Waiting for Windows\n" + (address == null ? "no network" : address + ":8765"));
        String next =
                (connected ? "Connected" : "Disconnected")
                        + "   ·   "
                        + (battery < 0 ? "—" : battery + "%")
                        + (charging ? " +" : "");
        if (!next.contentEquals(connectionLabel.getText())) {
            connectionLabel.setText(next);
            connectionLabel.setTextColor(
                    connected ? Color.rgb(163, 230, 53) : Color.rgb(239, 68, 68));
        }
    }

    final BroadcastReceiver batteryReceiver =
            new BroadcastReceiver() {
                public void onReceive(Context c, Intent i) {
                    int scale = i.getIntExtra(BatteryManager.EXTRA_SCALE, 100);
                    battery =
                            100 * i.getIntExtra(BatteryManager.EXTRA_LEVEL, 0) / Math.max(1, scale);
                    charging = i.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0) != 0;
                    repaint();
                }
            };
    final Runnable clock =
            new Runnable() {
                public void run() {
                    if (!running) return;
                    if (foreground) {
                        updateConnection();
                        for (Tile t : tiles) if (t.type.equals("clock")) t.invalidate();
                    }
                    ui.postDelayed(this, 60000 - System.currentTimeMillis() % 60000);
                }
            };

    void render() throws JSONException {
        JSONArray screens = config.getJSONArray("screens");
        JSONObject selected = null;
        for (int i = 0; i < screens.length(); i++)
            if (screens.getJSONObject(i).getString("id").equals(activeId))
                selected = screens.getJSONObject(i);
        if (selected == null) {
            activeId = config.getString("defaultScreenId");
            for (int i = 0; i < screens.length(); i++)
                if (screens.getJSONObject(i).getString("id").equals(activeId))
                    selected = screens.getJSONObject(i);
        }
        if (selected == null) return;
        grid.removeAllViews();
        for (Tile old : tiles) old.recycle();
        tiles.clear();
        grid.columns = selected.getInt("columns");
        grid.rows = selected.getInt("rows");
        JSONArray widgets = selected.getJSONArray("widgets");
        for (int i = 0; i < widgets.length(); i++) {
            Tile tile = new Tile(widgets.getJSONObject(i));
            tiles.add(tile);
            grid.addView(tile);
        }
        navigation.removeAllViews();
        for (int i = 0; i < screens.length(); i++) {
            final String id = screens.getJSONObject(i).getString("id");
            TextView tab =
                    text(
                            screens.getJSONObject(i).getString("name"),
                            16,
                            id.equals(activeId) ? Color.rgb(192, 132, 252) : Color.GRAY);
            tab.setGravity(Gravity.CENTER);
            android.graphics.drawable.GradientDrawable background =
                    new android.graphics.drawable.GradientDrawable();
            background.setColor(
                    id.equals(activeId) ? Color.rgb(44, 32, 57) : Color.rgb(23, 23, 23));
            background.setCornerRadius(20);
            tab.setBackground(background);
            LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(0, 40, 1);
            lp.setMargins(5, 4, 5, 4);
            navigation.addView(tab, lp);
            tab.setOnClickListener(
                    new View.OnClickListener() {
                        public void onClick(View view) {
                            switchTo(id);
                        }
                    });
        }
        if (config.optBoolean("keepScreenOn", true))
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        else getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        getPreferences(0).edit().putString("screen", activeId).apply();
        announceScreen();
    }

    void switchTo(String id) {
        activeId = id;
        try {
            render();
        } catch (Exception ignored) {
        }
    }

    void swipe(int direction) {
        if (config == null) return;
        try {
            JSONArray s = config.getJSONArray("screens");
            for (int i = 0; i < s.length(); i++)
                if (s.getJSONObject(i).getString("id").equals(activeId)) {
                    int next = (i + direction + s.length()) % s.length();
                    switchTo(s.getJSONObject(next).getString("id"));
                    return;
                }
        } catch (Exception ignored) {
        }
    }

    void announceScreen() {
        if (!connected || config == null) return;
        try {
            enqueue(
                    new JSONObject()
                            .put("v", 1)
                            .put("type", "active_screen")
                            .put("id", UUID.randomUUID().toString().replace("-", ""))
                            .put("screenId", activeId)
                            .put("visible", foreground));
        } catch (Exception ignored) {
        }
    }

    void command(Tile tile, double value) {
        command(tile, value, "");
    }

    void command(Tile tile, double value, String application) {
        command(tile, value, application, "set_volume");
    }

    void command(Tile tile, double value, String application, String operation) {
        if (!connected) {
            Toast.makeText(this, "Нет USB-соединения", Toast.LENGTH_SHORT).show();
            return;
        }
        if (pending.size() >= 8) return;
        try {
            String id = UUID.randomUUID().toString().replace("-", "");
            pending.add(id);
            if (!enqueue(
                    new JSONObject()
                            .put("v", 1)
                            .put("type", "command")
                            .put("id", id)
                            .put("widgetId", tile.id)
                            .put("revision", revision)
                            .put("session", sessionId)
                            .put("sequence", ++sequence)
                            .put("value", value)
                            .put("application", application)
                            .put("operation", operation))) pending.remove(id);
        } catch (Exception ignored) {
        }
    }

    boolean enqueue(final JSONObject message) {
        final Socket target = client;
        if (!connected || target == null) return false;
        try {
            events.execute(
                    new Runnable() {
                        public void run() {
                            try {
                                if (connected && client == target) write(message, target);
                            } catch (Exception e) {
                                close(target);
                            }
                        }
                    });
            return true;
        } catch (RejectedExecutionException e) {
            return false;
        }
    }

    synchronized void journal(String event, String detail) {
        try {
            File file = new File(getFilesDir(), "diagnostics.jsonl"),
                    previous = new File(getFilesDir(), "diagnostics.previous.jsonl");
            if (file.length() > 60000) {
                previous.delete();
                file.renameTo(previous);
            }
            String line =
                    new JSONObject()
                                    .put("time", System.currentTimeMillis())
                                    .put("event", event)
                                    .put(
                                            "detail",
                                            detail.length() > 160
                                                    ? detail.substring(0, 160)
                                                    : detail)
                                    .toString()
                            + "\n";
            FileOutputStream out = new FileOutputStream(file, true);
            try {
                out.write(line.getBytes("UTF-8"));
            } finally {
                out.close();
            }
        } catch (Exception ignored) {
        }
    }

    synchronized String diagnostics() {
        try {
            File file = new File(getFilesDir(), "diagnostics.jsonl");
            RandomAccessFile in = new RandomAccessFile(file, "r");
            try {
                long start = Math.max(0, in.length() - 16000);
                in.seek(start);
                if (start > 0) in.readLine();
                byte[] bytes = new byte[(int) (in.length() - in.getFilePointer())];
                in.readFully(bytes);
                return new String(bytes, "UTF-8");
            } finally {
                in.close();
            }
        } catch (Exception e) {
            return "";
        }
    }

    void serve() {
        try {
            ServerSocket listener = new ServerSocket();
            server = listener;
            listener.setReuseAddress(true);
            listener.bind(new InetSocketAddress(8765), 1);
            if (!running) {
                close(listener);
                return;
            }
            while (running) {
                Socket socket = listener.accept();
                client = socket;
                try {
                    socket.setSoTimeout(15000);
                    socket.setTcpNoDelay(true);
                    synchronized (this) {
                        output = socket.getOutputStream();
                    }
                    InputStream input = new BufferedInputStream(socket.getInputStream());
                    boolean hello = false;
                    while (running) {
                        JSONObject m = read(input);
                        String type = m.getString("type"), id = m.getString("id");
                        if (!hello) {
                            if (!type.equals("hello")) throw new IOException("Handshake required");
                            JSONArray cached = new JSONArray();
                            File[] files = new File(getFilesDir(), "icons").listFiles();
                            if (files != null)
                                for (File f : files)
                                    if (f.getName().matches("[a-f0-9]{64}\\.png"))
                                        cached.put(f.getName().substring(0, 64));
                            write(
                                    new JSONObject()
                                            .put("v", 1)
                                            .put("type", "hello_ack")
                                            .put("id", id)
                                            .put("api", Build.VERSION.SDK_INT)
                                            .put("model", Build.MODEL)
                                            .put(
                                                    "capabilities",
                                                    new JSONObject()
                                                            .put("layout", true)
                                                            .put("modules", true)
                                                            .put("assets", true)
                                                            .put("diagnostics", true)
                                                            .put("maxFrameBytes", LIMIT))
                                            .put("icons", cached),
                                    socket);
                            journal("usb.connected", "");
                            final String newSession = id;
                            final Socket target = socket;
                            hello = true;
                            ui.post(
                                    new Runnable() {
                                        public void run() {
                                            if (client != target || !running) return;
                                            sessionId = newSession;
                                            sequence = 0;
                                            controlRevision = 0;
                                            pending.clear();
                                            connected = true;
                                            repaint();
                                            announceScreen();
                                        }
                                    });
                            continue;
                        }
                        if (type.equals("diagnostics_request"))
                            write(
                                    new JSONObject()
                                            .put("v", 1)
                                            .put("type", "diagnostics")
                                            .put("id", id)
                                            .put("text", diagnostics()),
                                    socket);
                        else if (type.equals("ping"))
                            write(
                                    new JSONObject().put("v", 1).put("type", "pong").put("id", id),
                                    socket);
                        else if (type.equals("config"))
                            applyConfiguration(m.getJSONObject("config"), id, socket);
                        else if (type.equals("resources")) {
                            JSONArray ids = m.getJSONArray("icons");
                            if (ids.length() > 64) throw new IOException("Too many resources");
                            resourceIds.clear();
                            for (int i = 0; i < ids.length(); i++) {
                                String hash = ids.getString(i);
                                if (!hash.matches("[a-f0-9]{64}"))
                                    throw new IOException("Invalid resource ID");
                                resourceIds.add(hash);
                            }
                            pruneIcons();
                        } else if (type.equals("icon")) {
                            boolean ok = false;
                            try {
                                if (!id.matches("[a-f0-9]{64}"))
                                    throw new IOException("Invalid icon ID");
                                byte[] data = Base64.decode(m.getString("data"), Base64.DEFAULT);
                                if (data.length > 24576) throw new IOException("Icon too large");
                                StringBuilder hash = new StringBuilder();
                                for (byte part : MessageDigest.getInstance("SHA-256").digest(data))
                                    hash.append(String.format(Locale.US, "%02x", part & 255));
                                if (!id.equals(hash.toString()))
                                    throw new IOException("Icon hash mismatch");
                                BitmapFactory.Options options = new BitmapFactory.Options();
                                options.inJustDecodeBounds = true;
                                BitmapFactory.decodeByteArray(data, 0, data.length, options);
                                if (options.outWidth < 1
                                        || options.outHeight < 1
                                        || options.outWidth > 128
                                        || options.outHeight > 128
                                        || !"image/png".equals(options.outMimeType))
                                    throw new IOException("Invalid icon bounds/format");
                                if (!resourceIds.contains(id))
                                    throw new IOException("Unannounced icon");
                                File directory = new File(getFilesDir(), "icons");
                                directory.mkdirs();
                                File[] old = directory.listFiles();
                                File destination = new File(directory, id + ".png");
                                if (!destination.exists() && old != null && old.length >= 128)
                                    throw new IOException("Icon cache full");
                                AtomicFile file = new AtomicFile(destination);
                                FileOutputStream out = null;
                                try {
                                    out = file.startWrite();
                                    out.write(data);
                                    file.finishWrite(out);
                                } catch (Exception e) {
                                    if (out != null) file.failWrite(out);
                                    throw e;
                                }
                                ok = true;
                            } catch (Exception e) {
                            }
                            write(
                                    new JSONObject()
                                            .put("v", 1)
                                            .put("type", "icon_ack")
                                            .put("id", id)
                                            .put("ok", ok),
                                    socket);
                        } else if (type.equals("state")) {
                            final JSONObject next = m.getJSONObject("values");
                            final long validMillis =
                                    Math.max(10, Math.min(75, m.optInt("validForSeconds", 15)))
                                            * 1000L;
                            final long updateRevision = m.optLong("controlRevision", 0);
                            ui.post(
                                    new Runnable() {
                                        public void run() {
                                            if (!running) return;
                                            if (updateRevision < controlRevision) {
                                                try {
                                                    for (String key : CONTROL_KEYS)
                                                        if (values.has(key))
                                                            next.put(key, values.get(key));
                                                } catch (JSONException ignored) {
                                                }
                                            } else controlRevision = updateRevision;
                                            values = next;
                                            stateValidMillis = validMillis;
                                            stateReceived = SystemClock.elapsedRealtime();
                                            repaint();
                                        }
                                    });
                        } else if (type.equals("command_ack")) {
                            final String key = id;
                            final boolean ok = m.getBoolean("ok");
                            if (!ok) journal("command.ack", "failed");
                            final String error = m.optString("error", "");
                            final JSONObject changes = m.optJSONObject("state");
                            final long ackRevision = m.optLong("controlRevision", 0);
                            ui.post(
                                    new Runnable() {
                                        public void run() {
                                            pending.remove(key);
                                            if (!ok)
                                                Toast.makeText(
                                                                DeckActivity.this,
                                                                error,
                                                                Toast.LENGTH_LONG)
                                                        .show();
                                            else if (changes != null
                                                    && ackRevision >= controlRevision) {
                                                try {
                                                    controlRevision = ackRevision;
                                                    for (String name : CONTROL_KEYS)
                                                        if (changes.has(name))
                                                            values.put(name, changes.get(name));
                                                    if (changes.has("applicationVolume")) {
                                                        String application =
                                                                changes.optString("application");
                                                        JSONArray sessions =
                                                                values.optJSONArray("sessions");
                                                        if (sessions != null)
                                                            for (int i = 0;
                                                                    i < sessions.length();
                                                                    i++) {
                                                                JSONObject session =
                                                                        sessions.getJSONObject(i);
                                                                if (application.equalsIgnoreCase(
                                                                        session.optString(
                                                                                "name"))) {
                                                                    session.put(
                                                                            "volume",
                                                                            changes.get(
                                                                                    "applicationVolume"));
                                                                    session.put(
                                                                            "muted",
                                                                            changes.opt(
                                                                                    "applicationMuted"));
                                                                }
                                                            }
                                                    }
                                                    repaint();
                                                } catch (JSONException ignored) {
                                                }
                                            }
                                        }
                                    });
                        } else throw new IOException("Unknown message");
                    }
                } catch (Exception e) {
                    journal("usb.disconnected", e.getClass().getSimpleName());
                } finally {
                    connected = false;
                    synchronized (this) {
                        output = null;
                        client = null;
                    }
                    events.getQueue().clear();
                    close(socket);
                    ui.post(
                            new Runnable() {
                                public void run() {
                                    values = new JSONObject();
                                    pending.clear();
                                    repaint();
                                }
                            });
                }
            }
        } catch (final Exception e) {
            if (running)
                ui.post(
                        new Runnable() {
                            public void run() {
                                connectionLabel.setText("USB server: " + e.getMessage());
                            }
                        });
        } finally {
            close(server);
        }
    }

    void applyConfiguration(final JSONObject next, String id, Socket socket) throws Exception {
        boolean ok = false;
        String error = "";
        try {
            validate(next);
            final CountDownLatch done = new CountDownLatch(1);
            final Exception[] failure = new Exception[1];
            ui.post(
                    new Runnable() {
                        public void run() {
                            JSONObject previous = config;
                            long oldRevision = revision;
                            String oldScreen = activeId;
                            if (!running) {
                                failure[0] = new IOException("Activity destroyed");
                                done.countDown();
                                return;
                            }
                            try {
                                config = next;
                                revision = next.getLong("revision");
                                render();
                                // Save only a fully validated document; AtomicFile retains last
                                // good bytes on I/O failure.
                                AtomicFile file =
                                        new AtomicFile(new File(getFilesDir(), "config.json"));
                                FileOutputStream out = null;
                                try {
                                    out = file.startWrite();
                                    out.write(next.toString().getBytes("UTF-8"));
                                    file.finishWrite(out);
                                } catch (Exception e) {
                                    if (out != null) file.failWrite(out);
                                    throw e;
                                }
                            } catch (Exception e) {
                                config = previous;
                                revision = oldRevision;
                                activeId = oldScreen;
                                try {
                                    if (previous != null) render();
                                } catch (Exception ignored) {
                                }
                                failure[0] = e;
                            } finally {
                                done.countDown();
                            }
                        }
                    });
            if (!done.await(8, TimeUnit.SECONDS)) throw new IOException("UI apply timeout");
            if (failure[0] != null) throw failure[0];
            pruneIcons();
            ok = true;
        } catch (Exception e) {
            error = e.getMessage();
            journal("config.error", e.getClass().getSimpleName());
        }
        journal("config.applied", ok ? "ok" : "failed");
        write(
                new JSONObject()
                        .put("v", 1)
                        .put("type", "config_ack")
                        .put("id", id)
                        .put("revision", next.optLong("revision", 0))
                        .put("ok", ok)
                        .put("error", error),
                socket);
    }

    void pruneIcons() throws JSONException {
        HashSet<String> keep = new HashSet<String>(resourceIds);
        JSONObject current = config;
        if (current != null) {
            JSONArray screens = current.getJSONArray("screens");
            for (int i = 0; i < screens.length(); i++) {
                JSONArray widgets = screens.getJSONObject(i).getJSONArray("widgets");
                for (int j = 0; j < widgets.length(); j++)
                    keep.add(widgets.getJSONObject(j).optString("iconId", ""));
            }
        }
        File[] files = new File(getFilesDir(), "icons").listFiles();
        if (files != null)
            for (File file : files) {
                String name = file.getName();
                if (name.matches("[a-f0-9]{64}\\.png") && !keep.contains(name.substring(0, 64)))
                    file.delete();
            }
    }

    void validate(JSONObject c) throws Exception {
        if (c.getInt("schemaVersion") != 1
                || c.getLong("revision") < 1
                || c.toString().getBytes("UTF-8").length > 58000)
            throw new IOException("Invalid configuration version/size");
        JSONArray screens = c.getJSONArray("screens");
        if (screens.length() < 1 || screens.length() > 64) throw new IOException("Invalid screens");
        HashSet<String> ids = new HashSet<String>(), screenIds = new HashSet<String>();
        boolean found = false;
        for (int i = 0; i < screens.length(); i++) {
            JSONObject s = screens.getJSONObject(i);
            String id = s.getString("id");
            if (!validId(id) || !screenIds.add(id) || s.getString("name").length() > 80)
                throw new IOException("Invalid screen ID/name");
            if (id.equals(c.getString("defaultScreenId"))) found = true;
            int columns = s.getInt("columns"), rows = s.getInt("rows");
            if (columns < 1 || columns > 24 || rows < 1 || rows > 16)
                throw new IOException("Invalid grid");
            boolean[][] occupied = new boolean[columns][rows];
            JSONArray widgets = s.getJSONArray("widgets");
            if (widgets.length() > 128) throw new IOException("Too many widgets");
            for (int j = 0; j < widgets.length(); j++) {
                JSONObject w = widgets.getJSONObject(j);
                String wid = w.getString("id"), type = w.getString("type");
                if (!validId(wid)
                        || !ids.add(wid)
                        || !Arrays.asList(TYPES).contains(type)
                        || w.getString("label").length() > 80
                        || !w.getString("accent").matches("#[0-9a-fA-F]{6}"))
                    throw new IOException("Invalid widget");
                String icon = w.optString("iconId", "");
                if (!icon.equals("")
                        && (!icon.matches("[a-f0-9]{64}")
                                || !new File(getFilesDir(), "icons/" + icon + ".png").isFile()))
                    throw new IOException("Missing icon");
                int x = w.getInt("column"),
                        y = w.getInt("row"),
                        cw = w.getInt("columnSpan"),
                        rh = w.getInt("rowSpan");
                if (x < 0
                        || y < 0
                        || cw < 1
                        || rh < 1
                        || cw > columns
                        || rh > rows
                        || x > columns - cw
                        || y > rows - rh) throw new IOException("Out of grid");
                if (!type.equals("system_monitor")
                        && type.endsWith("_monitor")
                        && (cw < 2 || rh < 2)) throw new IOException("Monitor minimum 2x2");
                int minWidth = 96, minHeight = 100;
                if (type.equals("system_monitor") || type.equals("disk_usage")) {
                    minWidth = 280;
                    minHeight = 140;
                } else if (type.equals("media_controls")) {
                    minWidth = 240;
                    minHeight = 140;
                } else if (type.endsWith("_monitor")) {
                    minWidth = 140;
                    minHeight = 140;
                } else if (type.equals("master_volume")
                        || type.equals("application_volume")
                        || type.equals("tablet_brightness")) {
                    minWidth = 64;
                    minHeight = 140;
                } else if (type.equals("audio_mixer")) {
                    minWidth = 280;
                    minHeight = 240;
                } else if (type.equals("label")) {
                    minWidth = 48;
                    minHeight = 24;
                } else if (type.equals("clock")) {
                    minWidth = 96;
                    minHeight = 64;
                } else if (type.equals("action_button")) {
                    boolean shown = w.optBoolean("showLabel", true);
                    minWidth = shown ? 72 : 56;
                    minHeight = shown ? 96 : 56;
                }
                if (cw * 1248.0 / columns - 12 < minWidth || rh * 692.0 / rows - 12 < minHeight)
                    throw new IOException("Widget too small for rendering");
                for (int a = x; a < x + cw; a++)
                    for (int b = y; b < y + rh; b++) {
                        if (occupied[a][b]) throw new IOException("Overlapping widgets");
                        occupied[a][b] = true;
                    }
            }
        }
        if (!found) throw new IOException("Missing default screen");
    }

    static boolean validId(String id) {
        return id.matches("[a-zA-Z0-9_-]{1,80}");
    }

    static JSONObject read(InputStream input) throws Exception {
        ByteArrayOutputStream bytes = new ByteArrayOutputStream();
        int b;
        while ((b = input.read()) != -1) {
            if (b == 10) {
                String text =
                        Charset.forName("UTF-8")
                                .newDecoder()
                                .onMalformedInput(CodingErrorAction.REPORT)
                                .decode(ByteBuffer.wrap(bytes.toByteArray()))
                                .toString();
                int depth = 0;
                boolean quoted = false, escaped = false;
                for (int i = 0; i < text.length(); i++) {
                    char ch = text.charAt(i);
                    if (quoted) {
                        if (escaped) escaped = false;
                        else if (ch == '\\') escaped = true;
                        else if (ch == '"') quoted = false;
                    } else if (ch == '"') quoted = true;
                    else if (ch == '{' || ch == '[') {
                        if (++depth > 16) throw new IOException("JSON too deep");
                    } else if (ch == '}' || ch == ']') depth--;
                }
                JSONObject m = new JSONObject(text);
                if (m.getInt("v") != 1
                        || m.getString("id").length() < 1
                        || m.getString("id").length() > 128)
                    throw new IOException("Invalid envelope");
                return m;
            }
            if (bytes.size() >= LIMIT) throw new IOException("Message too large");
            bytes.write(b);
        }
        throw new EOFException();
    }

    synchronized void write(JSONObject message, Socket target) throws Exception {
        if (target != client || output == null) throw new EOFException();
        byte[] bytes = message.toString().getBytes("UTF-8");
        if (bytes.length > LIMIT) throw new IOException("Message too large");
        output.write(bytes);
        output.write(10);
        output.flush();
    }

    static void close(Closeable c) {
        if (c != null)
            try {
                c.close();
            } catch (Exception ignored) {
            }
    }

    @Override
    protected void onResume() {
        super.onResume();
        foreground = true;
        repaint();
        announceScreen();
        getWindow().getDecorView().setSystemUiVisibility(5894);
    }

    @Override
    public void onConfigurationChanged(android.content.res.Configuration next) {
        super.onConfigurationChanged(next);
        getWindow().getDecorView().setSystemUiVisibility(5894);
        grid.requestLayout();
        repaint();
    }

    @Override
    protected void onPause() {
        foreground = false;
        announceScreen();
        super.onPause();
    }

    @Override
    public void onDestroy() {
        running = false;
        connected = false;
        close(client);
        close(server);
        events.shutdownNow();
        ui.removeCallbacksAndMessages(null);
        for (Tile tile : tiles) tile.recycle();
        unregisterReceiver(batteryReceiver);
        super.onDestroy();
    }

    final class DeckGrid extends ViewGroup {
        int columns = 12, rows = 8;
        float downX, downY;
        boolean blockSwipe, swiping;

        DeckGrid() {
            super(DeckActivity.this);
            setClipChildren(true);
        }

        protected void onMeasure(int w, int h) {
            int width = MeasureSpec.getSize(w), height = MeasureSpec.getSize(h);
            setMeasuredDimension(width, height);
            for (int i = 0; i < getChildCount(); i++) {
                Tile t = (Tile) getChildAt(i);
                t.measure(
                        MeasureSpec.makeMeasureSpec(
                                Math.max(1, t.cw * width / columns - 12), MeasureSpec.EXACTLY),
                        MeasureSpec.makeMeasureSpec(
                                Math.max(1, t.rh * height / rows - 12), MeasureSpec.EXACTLY));
            }
        }

        protected void onLayout(boolean changed, int l, int t, int r, int b) {
            int width = r - l, height = b - t;
            for (int i = 0; i < getChildCount(); i++) {
                Tile tile = (Tile) getChildAt(i);
                int x = tile.col * width / columns + 6, y = tile.row * height / rows + 6;
                tile.layout(x, y, x + tile.getMeasuredWidth(), y + tile.getMeasuredHeight());
            }
        }

        public boolean onInterceptTouchEvent(android.view.MotionEvent e) {
            if (e.getAction() == MotionEvent.ACTION_DOWN) {
                downX = e.getX();
                downY = e.getY();
                blockSwipe = false;
                swiping = false;
                for (Tile t : tiles)
                    if (t.slider
                            && e.getX() >= t.getLeft()
                            && e.getX() < t.getRight()
                            && e.getY() >= t.getTop()
                            && e.getY() < t.getBottom()) blockSwipe = true;
            }
            if (e.getAction() == MotionEvent.ACTION_MOVE
                    && !blockSwipe
                    && Math.abs(e.getX() - downX) > 48
                    && Math.abs(e.getX() - downX) > Math.abs(e.getY() - downY) * 1.5f) {
                swiping = true;
                return true;
            }
            return false;
        }

        public boolean onTouchEvent(MotionEvent e) {
            if (e.getAction() == MotionEvent.ACTION_DOWN) {
                downX = e.getX();
                downY = e.getY();
                return true;
            }
            if (e.getAction() == MotionEvent.ACTION_UP) {
                float delta = e.getX() - downX;
                if (!blockSwipe
                        && Math.abs(delta) > 64
                        && Math.abs(delta) > Math.abs(e.getY() - downY) * 1.5f)
                    swipe(delta < 0 ? 1 : -1);
                swiping = false;
                return true;
            }
            return true;
        }
    }

    final class Tile extends View {
        final String id, type, label, application, builtin;
        final int col, row, cw, rh, accent;
        final boolean slider, showUsage, showTemperature, showFrequency, showLabel;
        final Bitmap icon;
        String lastFingerprint = "";
        final HashMap<String, Bitmap> mixerIcons = new HashMap<String, Bitmap>();
        int mixerPage;
        String mixerTarget = "";
        boolean mixerIcon;

        void recycle() {
            if (icon != null && !icon.isRecycled()) icon.recycle();
            for (Bitmap image : mixerIcons.values()) if (!image.isRecycled()) image.recycle();
            mixerIcons.clear();
        }

        int mixerPageSize() {
            return Math.max(4, Math.min(8, (getHeight() - 60) / 44)) - 1;
        }

        int mixerCount() {
            JSONArray list = sessions();
            return list == null ? 0 : list.length();
        }

        int mixerShown() {
            return Math.min(
                    mixerPageSize(), Math.max(0, mixerCount() - mixerPage * mixerPageSize()));
        }

        float mixerRowHeight() {
            return Math.min(48, (getHeight() - 60f) / Math.max(4, mixerShown() + 1));
        }

        JSONObject mixerSession(int row) {
            JSONArray list = sessions();
            int index = mixerPage * mixerPageSize() + row - 1;
            return row < 1 || list == null ? null : list.optJSONObject(index);
        }

        String mixerHit(float y) {
            if (y < 36 || y >= getHeight() - 24) return "";
            int row = (int) ((y - 36) / mixerRowHeight());
            if (row == 0) return "__master__";
            JSONObject item = mixerSession(row);
            return item == null ? "" : item.optString("name");
        }

        final Paint p = new Paint(3);
        final RectF rect = new RectF();
        boolean pressed, dragging;
        float downX, downY;
        long lastSend;
        float localVolume = 50;

        Tile(JSONObject w) throws JSONException {
            super(DeckActivity.this);
            id = w.getString("id");
            type = w.getString("type");
            label = w.getString("label");
            application = w.optString("application", "");
            builtin = w.optString("builtinIcon", "app");
            showUsage = w.optBoolean("showUsage", true);
            showTemperature = w.optBoolean("showTemperature", true);
            showFrequency = w.optBoolean("showFrequency", true);
            showLabel = w.optBoolean("showLabel", true);
            col = w.getInt("column");
            row = w.getInt("row");
            cw = w.getInt("columnSpan");
            rh = w.getInt("rowSpan");
            accent = Color.parseColor(w.getString("accent"));
            slider =
                    type.equals("master_volume")
                            || type.equals("tablet_brightness")
                            || type.equals("application_volume")
                            || type.equals("audio_mixer");
            String image = w.optString("iconId", "");
            icon =
                    image.equals("")
                            ? null
                            : BitmapFactory.decodeFile(
                                    new File(getFilesDir(), "icons/" + image + ".png").getPath());
            setContentDescription(label);
            setFocusable(true);
            setClickable(true);
        }

        void drawSymbol(Canvas canvas, float cx, float cy, String name, int color) {
            if (name.equals("auto")) {
                String lower = label.toLowerCase(Locale.US);
                name =
                        lower.contains("discord") || lower.contains("chat")
                                ? "chat"
                                : lower.contains("browser")
                                        ? "globe"
                                        : lower.contains("explor") || lower.contains("document")
                                                ? "folder"
                                                : lower.contains("code")
                                                        ? "code"
                                                        : lower.contains("terminal")
                                                                ? "terminal"
                                                                : lower.contains("steam")
                                                                        ? "gamepad"
                                                                        : "app";
            }
            canvas.save();
            canvas.translate(cx, cy);
            p.setColor(color);
            p.setStyle(Paint.Style.STROKE);
            p.setStrokeWidth(2);
            p.setStrokeCap(Paint.Cap.ROUND);
            rect.set(-13, -11, 13, 11);
            if (name.equals("folder")) {
                Path path = new Path();
                path.moveTo(-13, -8);
                path.lineTo(-13, 10);
                path.lineTo(13, 10);
                path.lineTo(13, -7);
                path.lineTo(0, -7);
                path.lineTo(-4, -12);
                path.lineTo(-13, -12);
                path.close();
                canvas.drawPath(path, p);
                canvas.drawLine(-12, -4, 12, -4, p);
            } else if (name.equals("globe")) {
                canvas.drawCircle(0, 0, 13, p);
                rect.set(-6, -13, 6, 13);
                canvas.drawOval(rect, p);
                canvas.drawLine(-13, 0, 13, 0, p);
                canvas.drawLine(-11, -6, 11, -6, p);
                canvas.drawLine(-11, 6, 11, 6, p);
            } else if (name.equals("code")) {
                canvas.drawLine(-6, -8, -13, 0, p);
                canvas.drawLine(-13, 0, -6, 8, p);
                canvas.drawLine(6, -8, 13, 0, p);
                canvas.drawLine(13, 0, 6, 8, p);
                canvas.drawLine(3, -11, -3, 11, p);
            } else if (name.equals("terminal")) {
                canvas.drawRoundRect(rect, 3, 3, p);
                canvas.drawLine(-8, -5, -3, 0, p);
                canvas.drawLine(-3, 0, -8, 5, p);
                canvas.drawLine(1, 5, 8, 5, p);
            } else if (name.equals("chat")) {
                canvas.drawRoundRect(rect, 9, 9, p);
                canvas.drawLine(-8, 9, -11, 14, p);
                canvas.drawLine(-11, 14, -3, 11, p);
                canvas.drawCircle(-4, 0, 1, p);
                canvas.drawCircle(4, 0, 1, p);
            } else if (name.equals("gamepad")) {
                canvas.drawRoundRect(rect, 7, 7, p);
                canvas.drawLine(-9, 0, -2, 0, p);
                canvas.drawLine(-5, -4, -5, 4, p);
                canvas.drawCircle(6, -3, 1, p);
                canvas.drawCircle(9, 2, 1, p);
            } else {
                canvas.drawRoundRect(rect, 3, 3, p);
                canvas.drawLine(-12, -5, 12, -5, p);
            }
            p.setStyle(Paint.Style.FILL);
            canvas.restore();
        }

        JSONArray sessions() {
            return fresh() ? values.optJSONArray("sessions") : null;
        }

        Double appVolume() {
            JSONArray sessions = sessions();
            if (sessions != null)
                for (int i = 0; i < sessions.length(); i++) {
                    JSONObject s = sessions.optJSONObject(i);
                    if (s != null && application.equalsIgnoreCase(s.optString("name")))
                        return s.isNull("volume") ? null : s.optDouble("volume", 0);
                }
            return null;
        }

        void text(
                Canvas c,
                String value,
                float x,
                float y,
                float size,
                int color,
                Paint.Align align) {
            p.setStyle(Paint.Style.FILL);
            p.setColor(color);
            p.setTextSize(size);
            p.setTextAlign(align);
            p.setTypeface(Typeface.create("sans-serif", Typeface.NORMAL));
            c.drawText(value, x, y, p);
        }

        String clip(String value, float width, float size) {
            p.setTextSize(size);
            if (p.measureText(value) <= width) return value;
            int n = p.breakText(value, true, Math.max(0, width - p.measureText("…")), null);
            return value.substring(0, n) + "…";
        }

        boolean fresh() {
            return connected && SystemClock.elapsedRealtime() - stateReceived < stateValidMillis;
        }

        void refreshIfChanged() {
            String key = fingerprint();
            if (!key.equals(lastFingerprint)) {
                lastFingerprint = key;
                invalidate();
            }
        }

        String fingerprint() {
            if (type.equals("tablet_brightness")) return "brightness:" + brightness;
            if (type.equals("battery")) return "battery:" + battery + ":" + charging;
            if (type.equals("clock")) return "clock:" + (System.currentTimeMillis() / 60000);
            if (type.equals("connection_status")) return "connection:" + connected;
            if (type.equals("label") || type.equals("action_button")) return "static";
            if (!fresh()) return "unavailable";
            if (type.equals("disk_usage")) return "disks:" + values.opt("disks");
            if (type.equals("system_monitor"))
                return "system:"
                        + values.opt("cpu")
                        + ":"
                        + values.opt("gpu")
                        + ":"
                        + values.opt("ramUsed")
                        + ":"
                        + values.opt("ramTotal")
                        + ":"
                        + values.opt("cpuGhz");
            if (type.equals("media_controls"))
                return "media:"
                        + values.opt("mediaTitle")
                        + ":"
                        + values.opt("mediaArtist")
                        + ":"
                        + values.opt("mediaPlaying");
            if (type.equals("cpu_monitor"))
                return "cpu:"
                        + (showUsage ? values.opt("cpu") : "")
                        + ":"
                        + (showFrequency ? values.opt("cpuGhz") : "")
                        + ":"
                        + (showTemperature ? values.opt("cpuTemperature") : "");
            if (type.equals("gpu_monitor"))
                return "gpu:"
                        + (showUsage ? values.opt("gpu") : "")
                        + ":"
                        + (showTemperature ? values.opt("gpuTemperature") : "");
            if (type.equals("ram_monitor"))
                return "ram:" + values.opt("ramUsed") + ":" + values.opt("ramTotal");
            if (type.equals("master_volume"))
                return "volume:" + values.opt("volume") + ":" + values.opt("muted");
            if (type.equals("application_volume")) return "app:" + appVolume();
            if (type.equals("audio_mixer"))
                return "mixer:"
                        + values.opt("sessions")
                        + ":"
                        + values.opt("volume")
                        + ":"
                        + values.opt("muted");
            if (type.equals("microphone")) return "mic:" + values.opt("micMuted");
            if (type.equals("mute")) return "mute:" + values.opt("muted");
            if (type.equals("game_mode")) return "game:" + values.opt("gameMode");
            return "monitoring:" + values.opt("monitoring");
        }

        Double number(String key) {
            if (!fresh() || values.isNull(key) || !values.has(key)) return null;
            double d = values.optDouble(key, Double.NaN);
            return Double.isNaN(d) || Double.isInfinite(d) ? null : d;
        }

        String numeric(String key, int digits) {
            Double n = number(key);
            return n == null ? "N/A" : String.format(Locale.US, "%." + digits + "f", n);
        }

        protected void onDraw(Canvas c) {
            super.onDraw(c);
            float w = getWidth(), h = getHeight(), scale = Math.min(w / 160f, h / 180f);
            scale = Math.max(.65f, Math.min(1.5f, scale));
            p.setStyle(Paint.Style.FILL);
            p.setColor(pressed ? Color.rgb(45, 45, 45) : Color.rgb(23, 23, 23));
            rect.set(0, 0, w, h);
            c.drawRoundRect(rect, 24, 24, p);
            int white = Color.rgb(242, 242, 242), gray = Color.rgb(153, 153, 153);
            if (type.equals("system_monitor")) {
                String[] keys = {"cpu", "gpu", "ramUsed"}, names = {"CPU", "GPU", "RAM"};
                int[] colors = {
                    Color.rgb(217, 70, 239), Color.rgb(103, 232, 249), Color.rgb(163, 230, 53)
                };
                float cell = w / 3, d = Math.min(cell - 18, h - 65);
                for (int i = 0; i < 3; i++) {
                    float cx = cell * (i + .5f), cy = h / 2;
                    Double v = number(keys[i]), total = number("ramTotal");
                    text(c, names[i], cx, 26, 15, gray, Paint.Align.CENTER);
                    rect.set(cx - d / 2, cy - d / 2, cx + d / 2, cy + d / 2);
                    p.setStyle(Paint.Style.STROKE);
                    p.setStrokeWidth(6);
                    p.setStrokeCap(Paint.Cap.ROUND);
                    p.setColor(Color.rgb(46, 46, 46));
                    c.drawOval(rect, p);
                    float fraction =
                            v == null
                                    ? 0
                                    : (float)
                                            (i == 2
                                                    ? (total == null || total <= 0 ? 0 : v / total)
                                                    : v / 100);
                    p.setColor(colors[i]);
                    if (v != null)
                        c.drawArc(rect, -90, Math.max(0, Math.min(360, fraction * 360)), false, p);
                    p.setStyle(Paint.Style.FILL);
                    text(
                            c,
                            v == null
                                    ? "N/A"
                                    : numeric(keys[i], i == 2 ? 1 : 0) + (i == 2 ? "" : "%"),
                            cx,
                            cy + 7,
                            Math.max(17, Math.min(32, d * .25f)),
                            white,
                            Paint.Align.CENTER);
                    text(
                            c,
                            i == 2
                                    ? "/ " + numeric("ramTotal", 1) + " GiB"
                                    : i == 0 ? numeric("cpuGhz", 2) + " GHz" : "",
                            cx,
                            h - 12,
                            13,
                            gray,
                            Paint.Align.CENTER);
                }
                return;
            }
            if (type.equals("disk_usage")) {
                JSONArray disks = fresh() ? values.optJSONArray("disks") : null;
                int total = disks == null ? 0 : disks.length(),
                        capacity = Math.max(1, (int) ((h - 12) / 44)),
                        count = Math.min(total, capacity);
                boolean more = total > capacity;
                if (more) count = Math.max(0, capacity - 1);
                if (total == 0) {
                    text(c, "Диски недоступны", w / 2, h / 2, 17, gray, Paint.Align.CENTER);
                    return;
                }
                float rowHeight = (h - 12) / Math.max(1, count + (more ? 1 : 0));
                for (int i = 0; i < count; i++) {
                    JSONObject disk = disks.optJSONObject(i);
                    if (disk == null) continue;
                    float y = 6 + i * rowHeight;
                    text(c, disk.optString("name"), 12, y + 19, 16, white, Paint.Align.LEFT);
                    String info =
                            String.format(
                                    Locale.US,
                                    "%.1f / %.1f GiB свободно",
                                    disk.optDouble("freeGiB"),
                                    disk.optDouble("totalGiB"));
                    text(c, clip(info, w - 65, 14), w - 12, y + 19, 14, gray, Paint.Align.RIGHT);
                    p.setColor(Color.rgb(46, 46, 46));
                    rect.set(12, y + 29, w - 12, y + 36);
                    c.drawRoundRect(rect, 3, 3, p);
                    double used = disk.optDouble("usedPercent", 0);
                    p.setColor(used >= 90 ? Color.rgb(248, 113, 113) : accent);
                    rect.right = 12 + (w - 24) * (float) Math.max(0, Math.min(1, used / 100));
                    c.drawRoundRect(rect, 3, 3, p);
                }
                if (more)
                    text(
                            c,
                            "Ещё " + (total - count) + ": увеличь высоту",
                            w / 2,
                            h - 16,
                            13,
                            gray,
                            Paint.Align.CENTER);
                return;
            }
            if (type.equals("media_controls")) {
                text(
                        c,
                        clip(
                                fresh()
                                        ? values.optString("mediaTitle", "Нет активного плеера")
                                        : "Медиа недоступно",
                                w - 20,
                                18),
                        w / 2,
                        30,
                        18,
                        white,
                        Paint.Align.CENTER);
                text(
                        c,
                        clip(fresh() ? values.optString("mediaArtist", "") : "", w - 20, 14),
                        w / 2,
                        55,
                        14,
                        gray,
                        Paint.Align.CENTER);
                boolean playing = fresh() && values.optBoolean("mediaPlaying");
                for (int i = 0; i < 3; i++) mediaButton(c, w * (i + .5f) / 3, h - 40, i, playing);
                return;
            }
            if (type.endsWith("_monitor")) {
                text(c, label, 14, 28, 17, gray, Paint.Align.LEFT);
                float d = Math.min(w * .76f, h * .62f), cx = w / 2, cy = h * .5f, radius = d / 2;
                rect.set(cx - radius, cy - radius, cx + radius, cy + radius);
                p.setStyle(Paint.Style.STROKE);
                p.setStrokeWidth(Math.max(7, d * .06f));
                p.setStrokeCap(Paint.Cap.ROUND);
                p.setColor(Color.rgb(46, 46, 46));
                c.drawOval(rect, p);
                String key =
                        type.equals("cpu_monitor")
                                ? "cpu"
                                : type.equals("gpu_monitor") ? "gpu" : "ramUsed";
                Double value = number(key);
                Double total = number("ramTotal");
                float fraction =
                        value == null
                                ? 0
                                : (float)
                                        (type.equals("ram_monitor")
                                                ? (total == null || total == 0 ? 0 : value / total)
                                                : value / 100);
                p.setColor(accent);
                if (value != null)
                    c.drawArc(rect, -90, Math.max(0, Math.min(360, fraction * 360)), false, p);
                p.setStyle(Paint.Style.FILL);
                if (showUsage)
                    text(
                            c,
                            value == null
                                    ? "N/A"
                                    : (type.equals("ram_monitor")
                                            ? numeric(key, 1)
                                            : numeric(key, 0) + "%"),
                            cx,
                            cy + 9,
                            Math.max(25, d * .27f),
                            white,
                            Paint.Align.CENTER);
                String sub =
                        type.equals("cpu_monitor") && showFrequency
                                ? numeric("cpuGhz", 2) + " GHz"
                                : type.equals("ram_monitor")
                                        ? "/ " + numeric("ramTotal", 1) + " GiB"
                                        : "";
                text(c, sub, cx, cy + 38, 19, gray, Paint.Align.CENTER);
                String footer =
                        type.equals("ram_monitor")
                                ? (value == null || total == null
                                        ? "N/A"
                                        : String.format(Locale.US, "%.0f%%", value / total * 100))
                                : numeric(
                                                type.equals("cpu_monitor")
                                                        ? "cpuTemperature"
                                                        : "gpuTemperature",
                                                0)
                                        + " °C";
                if (type.equals("ram_monitor") || showTemperature)
                    text(c, footer, cx, h - 22, 18, white, Paint.Align.CENTER);
                return;
            }
            if (type.equals("audio_mixer")) {
                HashSet<String> usedIcons = new HashSet<String>();
                JSONArray currentSessions = sessions();
                if (currentSessions != null)
                    for (int i = 0; i < currentSessions.length(); i++) {
                        JSONObject item = currentSessions.optJSONObject(i);
                        if (item != null) usedIcons.add(item.optString("iconId"));
                    }
                for (String key : new ArrayList<String>(mixerIcons.keySet()))
                    if (!usedIcons.contains(key)) {
                        mixerIcons.remove(key).recycle();
                    }
                text(c, label, 16, 25, 18, white, Paint.Align.LEFT);
                int count = mixerCount(), pageSize = mixerPageSize();
                mixerPage = Math.max(0, Math.min(mixerPage, Math.max(0, (count - 1) / pageSize)));
                int shown = mixerShown();
                float rowHeight = mixerRowHeight();
                for (int row = 0; row <= shown; row++) {
                    JSONObject item = mixerSession(row);
                    String name = row == 0 ? "__master__" : item.optString("name");
                    float y = 36 + row * rowHeight, cy = y + rowHeight * .67f;
                    double amount =
                            row == 0
                                    ? (number("volume") == null ? 0 : number("volume"))
                                    : item.optDouble("volume", 0);
                    boolean muted =
                            row == 0 ? values.optBoolean("muted") : item.optBoolean("muted");
                    if (dragging && !mixerIcon && name.equals(mixerTarget)) amount = localVolume;
                    Bitmap image = null;
                    String imageId = row == 0 ? "" : item.optString("iconId");
                    if (imageId.matches("[a-f0-9]{64}")) {
                        image = mixerIcons.get(imageId);
                        if (image == null && mixerIcons.size() < 16) {
                            image =
                                    BitmapFactory.decodeFile(
                                            new File(getFilesDir(), "icons/" + imageId + ".png")
                                                    .getPath());
                            if (image != null) mixerIcons.put(imageId, image);
                        }
                    }
                    if (image != null) {
                        rect.set(15, cy - 12, 39, cy + 12);
                        c.drawBitmap(image, null, rect, p);
                    } else {
                        p.setColor(gray);
                        p.setStyle(Paint.Style.STROKE);
                        p.setStrokeWidth(2);
                        c.drawRect(21, cy - 7, 28, cy + 7, p);
                        Path speaker = new Path();
                        speaker.moveTo(28, cy - 7);
                        speaker.lineTo(37, cy - 13);
                        speaker.lineTo(37, cy + 13);
                        speaker.lineTo(28, cy + 7);
                        speaker.close();
                        c.drawPath(speaker, p);
                        p.setStyle(Paint.Style.FILL);
                    }
                    if (muted) {
                        p.setColor(Color.rgb(248, 113, 113));
                        p.setStrokeWidth(3);
                        c.drawLine(15, cy + 15, 45, cy - 15, p);
                    }
                    text(
                            c,
                            clip(row == 0 ? "Общая громкость" : name, w - 120, 13),
                            54,
                            y + 12,
                            13,
                            white,
                            Paint.Align.LEFT);
                    text(
                            c,
                            String.format(Locale.US, "%.0f%%", amount),
                            w - 16,
                            y + 12,
                            12,
                            gray,
                            Paint.Align.RIGHT);
                    float left = 54,
                            right = w - 20,
                            trackY = y + rowHeight * .67f,
                            thumb =
                                    left
                                            + (right - left)
                                                    * (float)
                                                            Math.max(0, Math.min(1, amount / 100));
                    p.setColor(Color.rgb(110, 110, 110));
                    rect.set(left, trackY - 2, right, trackY + 2);
                    c.drawRoundRect(rect, 2, 2, p);
                    p.setColor(accent);
                    rect.right = thumb;
                    c.drawRoundRect(rect, 2, 2, p);
                    p.setColor(Color.rgb(75, 75, 75));
                    c.drawCircle(thumb, trackY, 9, p);
                    p.setColor(muted ? gray : accent);
                    c.drawCircle(thumb, trackY, 4, p);
                }
                text(
                        c,
                        count == 0
                                ? "Приложения появятся при воспроизведении"
                                : "‹     "
                                        + (mixerPage + 1)
                                        + " / "
                                        + Math.max(1, (count + pageSize - 1) / pageSize)
                                        + "     ›",
                        w / 2,
                        h - 9,
                        12,
                        gray,
                        Paint.Align.CENTER);
                return;
            }
            if (slider) {
                text(
                        c,
                        clip(label, w - 8, Math.min(17, w * .18f)),
                        w / 2,
                        h * .11f,
                        Math.min(17, w * .18f),
                        white,
                        Paint.Align.CENTER);
                boolean local = type.equals("tablet_brightness");
                Double current = type.equals("application_volume") ? appVolume() : number("volume");
                float amount =
                        local
                                ? brightness * 100
                                : (dragging
                                        ? localVolume
                                        : (current == null ? 0 : current.floatValue()));
                text(
                        c,
                        local || current != null
                                ? String.format(Locale.US, "%.0f%%", amount)
                                : "N/A",
                        w / 2,
                        h * .24f,
                        Math.min(18, w * .21f),
                        white,
                        Paint.Align.CENTER);
                float sw = Math.min(42, w * .24f), top = h * .34f, bottom = h * .84f;
                p.setColor(Color.rgb(42, 42, 42));
                rect.set(w / 2 - sw / 2, top, w / 2 + sw / 2, bottom);
                c.drawRoundRect(rect, sw / 2, sw / 2, p);
                p.setColor(Color.rgb(212, 212, 212));
                rect.top = bottom - (bottom - top) * amount / 100;
                c.drawRoundRect(rect, sw / 2, sw / 2, p);
                text(
                        c,
                        local ? "☀" : "VOL",
                        w / 2,
                        h * .96f,
                        Math.min(16, w * .18f),
                        white,
                        Paint.Align.CENTER);
                return;
            }
            if (type.equals("clock")) {
                text(
                        c,
                        new java.text.SimpleDateFormat("HH:mm", Locale.getDefault())
                                .format(new Date()),
                        w / 2,
                        h * .58f,
                        Math.min(70, w * .2f),
                        white,
                        Paint.Align.CENTER);
                return;
            }
            if (type.equals("label")) {
                text(c, label, w / 2, h / 2 + 7, 22, white, Paint.Align.CENTER);
                return;
            }
            String sub = "",
                    symbol =
                            label.length() > 0
                                    ? label.substring(0, Math.min(2, label.length()))
                                            .toUpperCase(Locale.US)
                                    : "•";
            if (type.equals("game_mode")) {
                symbol = "◈";
                sub = fresh() ? (values.optBoolean("gameMode") ? "ON" : "OFF") : "N/A";
            } else if (type.equals("microphone")) {
                symbol = "MIC";
                sub =
                        !fresh() || values.isNull("micMuted")
                                ? "N/A"
                                : values.optBoolean("micMuted") ? "MUTED" : "ON";
            } else if (type.equals("mute")) {
                symbol = "VOL";
                sub =
                        !fresh() || values.isNull("muted")
                                ? "N/A"
                                : values.optBoolean("muted") ? "MUTED" : "ON";
            } else if (type.equals("monitoring")) {
                symbol = "MON";
                sub = fresh() ? (values.optBoolean("monitoring") ? "ON" : "PAUSED") : "N/A";
            } else if (type.equals("connection_status")) {
                symbol = "USB";
                sub = connected ? "Connected" : "Disconnected";
            } else if (type.equals("battery")) {
                symbol = battery < 0 ? "—" : battery + "%";
                sub = charging ? "Charging" : "Battery";
            }
            float cy = h * .36f;
            p.setColor(Color.rgb(40, 40, 40));
            c.drawCircle(w / 2, cy, 26, p);
            if (icon != null) {
                rect.set(w / 2 - 24, cy - 24, w / 2 + 24, cy + 24);
                c.drawBitmap(icon, null, rect, p);
            } else if (type.equals("action_button")) drawSymbol(c, w / 2, cy, builtin, accent);
            else text(c, symbol, w / 2, cy + 7, 18, accent, Paint.Align.CENTER);
            if (showLabel) text(c, label, w / 2, h * .68f, 17, white, Paint.Align.CENTER);
            if (!sub.equals("")) text(c, sub, w / 2, h * .87f, 16, gray, Paint.Align.CENTER);
        }

        void mediaButton(Canvas c, float cx, float cy, int index, boolean playing) {
            p.setStyle(Paint.Style.FILL);
            p.setColor(Color.rgb(40, 40, 40));
            c.drawCircle(cx, cy, 24, p);
            p.setColor(Color.rgb(242, 242, 242));
            if (index == 1 && playing) {
                c.drawRect(cx - 7, cy - 9, cx - 2, cy + 9, p);
                c.drawRect(cx + 2, cy - 9, cx + 7, cy + 9, p);
                return;
            }
            float dx = index == 0 ? -1 : 1;
            Path triangle = new Path();
            triangle.moveTo(cx + dx * 8, cy);
            triangle.lineTo(cx - dx * 5, cy - 9);
            triangle.lineTo(cx - dx * 5, cy + 9);
            triangle.close();
            c.drawPath(triangle, p);
            if (index != 1) {
                float x = index == 0 ? cx - 12 : cx + 10;
                c.drawRect(x, cy - 9, x + 3, cy + 9, p);
            }
        }

        public boolean onTouchEvent(MotionEvent e) {
            switch (e.getAction()) {
                case MotionEvent.ACTION_DOWN:
                    downX = e.getX();
                    downY = e.getY();
                    pressed = true;
                    dragging = slider;
                    if (type.equals("audio_mixer")) {
                        mixerTarget = mixerHit(e.getY());
                        mixerIcon = e.getX() < 54;
                        JSONObject current = null;
                        JSONArray list = sessions();
                        if (list != null)
                            for (int i = 0; i < list.length(); i++)
                                if (list.optJSONObject(i) != null
                                        && list.optJSONObject(i)
                                                .optString("name")
                                                .equals(mixerTarget))
                                    current = list.optJSONObject(i);
                        localVolume =
                                mixerTarget.equals("__master__")
                                        ? (number("volume") == null
                                                ? 0
                                                : number("volume").floatValue())
                                        : current == null
                                                ? 0
                                                : (float) current.optDouble("volume", 0);
                    }
                    invalidate();
                    return true;
                case MotionEvent.ACTION_MOVE:
                    if (slider) {
                        if (type.equals("audio_mixer")) adjustMixer(e.getX(), e.getY(), false);
                        else adjust(e.getY(), false);
                        return true;
                    }
                    if (Math.abs(e.getX() - downX) > 24 || Math.abs(e.getY() - downY) > 24)
                        pressed = false;
                    invalidate();
                    return true;
                case MotionEvent.ACTION_CANCEL:
                    pressed = false;
                    dragging = false;
                    invalidate();
                    return true;
                case MotionEvent.ACTION_UP:
                    if (slider) {
                        if (type.equals("audio_mixer")) adjustMixer(e.getX(), e.getY(), true);
                        else adjust(e.getY(), true);
                    } else if (pressed
                            && e.getX() >= 0
                            && e.getY() >= 0
                            && e.getX() < getWidth()
                            && e.getY() < getHeight()) {
                        if (type.equals("media_controls")) {
                            if (e.getY() >= 65) {
                                String[] controls = {"previous", "play_pause", "next"};
                                command(
                                        this,
                                        0,
                                        controls[Math.min(2, (int) (e.getX() * 3 / getWidth()))]);
                            }
                        } else performClick();
                    }
                    pressed = false;
                    dragging = false;
                    invalidate();
                    return true;
            }
            return true;
        }

        void adjust(float y, boolean finalValue) {
            if (!type.equals("tablet_brightness") && !connected) {
                if (finalValue)
                    Toast.makeText(DeckActivity.this, "Нет USB-соединения", Toast.LENGTH_SHORT)
                            .show();
                return;
            }
            float top = getHeight() * .34f, bottom = getHeight() * .84f;
            float amount = Math.max(0, Math.min(100, 100 * (bottom - y) / (bottom - top)));
            if (type.equals("tablet_brightness")) {
                setBrightness(amount / 100);
                if (finalValue) getPreferences(0).edit().putFloat("brightness", brightness).apply();
            } else {
                localVolume = amount;
                if (finalValue || SystemClock.elapsedRealtime() - lastSend >= 100) {
                    lastSend = SystemClock.elapsedRealtime();
                    command(this, amount);
                }
            }
            invalidate();
        }

        void adjustMixer(float x, float y, boolean finalValue) {
            if (downY >= getHeight() - 24) {
                if (finalValue && Math.abs(y - downY) < 24) {
                    int pages = Math.max(1, (mixerCount() + mixerPageSize() - 1) / mixerPageSize());
                    mixerPage =
                            Math.max(
                                    0,
                                    Math.min(pages - 1, mixerPage + (x < getWidth() / 2 ? -1 : 1)));
                    invalidate();
                }
                return;
            }
            if (mixerTarget.equals("")) return;
            if (mixerIcon) {
                if (finalValue && Math.abs(x - downX) < 24 && Math.abs(y - downY) < 24)
                    command(this, 0, mixerTarget, "toggle_mute");
                return;
            }
            localVolume = Math.max(0, Math.min(100, 100 * (x - 54) / (getWidth() - 74)));
            if (finalValue || SystemClock.elapsedRealtime() - lastSend >= 100) {
                lastSend = SystemClock.elapsedRealtime();
                command(this, localVolume, mixerTarget);
            }
            invalidate();
        }

        public boolean performClick() {
            super.performClick();
            if (type.equals("action_button")
                    || type.equals("microphone")
                    || type.equals("game_mode")
                    || type.equals("mute")
                    || type.equals("monitoring")) command(this, 0);
            return true;
        }
    }
}
