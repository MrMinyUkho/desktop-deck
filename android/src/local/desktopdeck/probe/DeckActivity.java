package local.desktopdeck.probe;

import android.app.Activity;
import android.content.*;
import android.graphics.*;
import android.os.*;
import android.view.*;
import android.widget.*;

import org.json.*;

import java.io.*;
import java.net.*;
import java.util.*;
import java.util.concurrent.*;

/** Native, declarative tablet terminal. No executable configuration or Windows paths. */
public final class DeckActivity extends Activity implements TcpDeckTransport.Listener, TileHost, SessionController.Host {
    volatile boolean running, connected, foreground;
    volatile long revision;
    JSONObject config;
    String activeId = "";
    final ConfigValidator validator =
            new ConfigValidator(
                    new ConfigValidator.IconIndex() {
                        public boolean exists(String iconId) {
                            return new File(getFilesDir(), "icons/" + iconId + ".png").isFile();
                        }
                    });
    final ConfigApplier.Target applyTarget =
            new ConfigApplier.Target() {
                public boolean isRunning() {
                    return running;
                }

                public void postToUi(Runnable action) {
                    ui.post(action);
                }

                public ConfigApplier.Snapshot snapshot() {
                    return new ConfigApplier.Snapshot(config, revision, activeId);
                }

                public void install(JSONObject next) throws Exception {
                    config = next;
                    revision = next.getLong("revision");
                    render();
                }

                public void restore(ConfigApplier.Snapshot previous) {
                    config = previous.config;
                    revision = previous.revision;
                    activeId = previous.activeId;
                    try {
                        if (previous.config != null) {
                            render();
                        }
                    } catch (Exception ignored) {
                    }
                }
            };
    final Handler ui = new Handler();
    final ArrayList<Tile> tiles = new ArrayList<Tile>();
    final TcpDeckTransport transport = new TcpDeckTransport(this);
    DeckLayout layout;
    long stateReceived;
    long stateValidMillis = 15000;
    final ControlState control = new ControlState();
    IconStore icons;
    DiagnosticsJournal diagnostics;
    ConfigStore configStore;
    ConfigApplier applier;
    SessionController session;
    ScreenNavigator navigator;
    StatusPanel status;
    DeviceState device;
    CommandSender commands;

    @Override
    public void onCreate(Bundle saved) {
        super.onCreate(saved);
        device =
                new DeviceState(
                        getWindow(),
                        getPreferences(0),
                        new DeviceState.Listener() {
                            public void onBatteryChanged() {
                                repaint();
                            }
                        });
        commands = new CommandSender(transport);
        icons = new IconStore(getFilesDir());
        diagnostics = new DiagnosticsJournal(getFilesDir());
        configStore = new ConfigStore(getFilesDir());
        applier = new ConfigApplier(validator, configStore, applyTarget);
        session = new SessionController(this, transport, icons, diagnostics);
        diagnostics.log("activity.start", "0.5.0");
        getWindow()
                .setFlags(
                        WindowManager.LayoutParams.FLAG_FULLSCREEN,
                        WindowManager.LayoutParams.FLAG_FULLSCREEN);
        getWindow().getDecorView().setSystemUiVisibility(5894);
        layout =
                new DeckLayout(
                        this,
                        tiles,
                        new DeckGrid.SwipeListener() {
                            public void onSwipe(int direction) {
                                swipe(direction);
                            }
                        });
        setContentView(layout.root);
        layout.profiles.listener = new ProfileClient(this);
        navigator =
                new ScreenNavigator(
                        this,
                        layout.grid,
                        layout.navigation,
                        tiles,
                        this,
                        device,
                        control,
                        new ScreenNavigator.Listener() {
                            public void onScreenSelected(String id) {
                                switchTo(id);
                            }
                        });
        status = new StatusPanel(layout.connectionLabel, layout.addressView);
        device.loadBrightness();
        activeId = getPreferences(0).getString("screen", "");
        try {
            config = configStore.load();
            validator.validate(config);
            revision = config.getLong("revision");
            render();
        } catch (Exception e) {
            config = null;
            layout.connectionLabel.setText("Waiting for Windows configuration");
        }
        registerReceiver(device.batteryReceiver, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
        running = true;
        new Thread(
                        new Runnable() {
                            public void run() {
                                transport.serve();
                            }
                        },
                        "deck-usb")
                .start();
        ui.post(clock);
    }

    void repaint() {
        if (foreground) {
            for (Tile tile : tiles) tile.refreshIfChanged();
            updateConnection();
        }
    }

    void updateConnection() {
        status.update(connected, device.battery, device.charging);
    }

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
        activeId = ScreenNavigator.resolve(config, activeId);
        if (!navigator.show(config, activeId)) {
            return;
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
            String next = ScreenNavigator.neighbour(config, activeId, direction);
            if (next != null) {
                switchTo(next);
            }
        } catch (Exception ignored) {
        }
    }
    void announceScreen() {
        if (!connected || config == null) {
            return;
        }
        commands.announceScreen(activeId, foreground);
    }

    public void command(Tile tile, double value) {
        command(tile, value, "");
    }

    public void command(Tile tile, double value, String application) {
        command(tile, value, application, "set_volume");
    }

    public void command(Tile tile, double value, String application, String operation) {
        if (!connected) {
            Toast.makeText(this, FeatureText.NO_CONNECTION, Toast.LENGTH_SHORT).show();
            return;
        }
        commands.sendCommand(tile.id, revision, value, application, operation);
    }

    public void onProfileCatalog(final JSONObject packet) {
        ProfileClient.accept(this, packet);
    }

    public void onSession(Socket socket, InputStream input) throws Exception {
        session.run(socket, input);
    }

    public void onSessionStarted(final String newSession, final Socket target) {
        ui.post(
                new Runnable() {
                    public void run() {
                        if (transport.client != target || !running) {
                            return;
                        }
                        commands.beginSession(newSession);
                        control.resetRevision();
                        connected = true;
                        repaint();
                        announceScreen();
                    }
                });
    }

    public void onState(
            final JSONObject next, final long validMillis, final long updateRevision) {
        ui.post(
                new Runnable() {
                    public void run() {
                        if (!running) {
                            return;
                        }
                        control.applyState(next, updateRevision);
                        stateValidMillis = validMillis;
                        stateReceived = SystemClock.elapsedRealtime();
                        repaint();
                    }
                });
    }

    public void onCommandAck(
            final String key,
            final boolean ok,
            final String error,
            final JSONObject changes,
            final long ackRevision) {
        ui.post(
                new Runnable() {
                    public void run() {
                        commands.acknowledge(key);
                        if (!ok) {
                            Toast.makeText(DeckActivity.this, error, Toast.LENGTH_LONG).show();
                        } else if (control.applyAck(changes, ackRevision)) {
                            repaint();
                        }
                    }
                });
    }
    public void onSessionFailed(Exception e) {
        diagnostics.log("usb.disconnected", e.getClass().getSimpleName());
    }

    public void onDisconnecting() {
        connected = false;
    }

    public void onDisconnected() {
        ui.post(
                new Runnable() {
                    public void run() {
                        control.clearValues();
                        commands.clearPending();
                        repaint();
                    }
                });
    }

    public void onServerFailed(final Exception e) {
        ui.post(
                new Runnable() {
                    public void run() {
                        layout.connectionLabel.setText("USB server: " + e.getMessage());
                    }
                });
    }

    public boolean isRunning() {
        return running;
    }

    public long stateReceived() {
        return stateReceived;
    }

    public long stateValidMillis() {
        return stateValidMillis;
    }

    public boolean isConnected() {
        return connected;
    }

    public void applyConfiguration(JSONObject next, String id, Socket socket) throws Exception {
        boolean ok = false;
        String error = "";
        try {
            applier.apply(next);
            pruneIcons();
            ok = true;
        } catch (Exception e) {
            error = e.getMessage();
            diagnostics.log("config.error", e.getClass().getSimpleName());
        }
        diagnostics.log("config.applied", ok ? "ok" : "failed");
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

    public void pruneIcons() throws JSONException {
        HashSet<String> keep = icons.announcedIds();
        JSONObject current = config;
        if (current != null) {
            JSONArray screens = current.getJSONArray("screens");
            for (int i = 0; i < screens.length(); i++) {
                JSONArray widgets = screens.getJSONObject(i).getJSONArray("widgets");
                for (int j = 0; j < widgets.length(); j++)
                    keep.add(widgets.getJSONObject(j).optString("iconId", ""));
            }
        }
        icons.prune(keep);
    }

    void write(JSONObject message, Socket target) throws Exception {
        transport.write(message, target);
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
        layout.grid.requestLayout();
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
        transport.shutdown();
        ui.removeCallbacksAndMessages(null);
        for (Tile tile : tiles) tile.recycle();
        unregisterReceiver(device.batteryReceiver);
        super.onDestroy();
    }
}
