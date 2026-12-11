package local.desktopdeck.probe;

import android.content.*;
import android.graphics.*;
import android.os.*;
import android.view.*;
import android.widget.*;

import org.json.*;

import java.io.*;
import java.util.*;

/** Single deck widget view: draws one tile and turns touches into commands via the host. */
final class Tile extends View {
    final ChecklistPainter checklist;
    final NotesPainter notes;
    final TileHost host;
    final DeviceState device;
    final ControlState control;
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

    Tile(
            Context context,
            TileHost host,
            DeviceState device,
            ControlState control,
            JSONObject w)
            throws JSONException {
        super(context);
        this.host = host;
        this.device = device;
        this.control = control;
        id = w.getString("id");
        type = w.getString("type");
        label = w.getString("label");
        checklist = type.equals(FeatureContract.CHECKLIST) ? new ChecklistPainter(w) : null;
        notes = type.equals(NotesContract.TYPE) ? new NotesPainter(w.optString(NotesContract.TEXT_KEY, "")) : null;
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
                                new File(getContext().getFilesDir(), "icons/" + image + ".png").getPath());
        setContentDescription(label);
        setFocusable(true);
        setClickable(true);
    }

    JSONArray sessions() {
        return fresh() ? control.values.optJSONArray("sessions") : null;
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
        return host.isConnected() && SystemClock.elapsedRealtime() - host.stateReceived() < host.stateValidMillis();
    }

    void refreshIfChanged() {
        String key = fingerprint();
        if (!key.equals(lastFingerprint)) {
            lastFingerprint = key;
            invalidate();
        }
    }

    String fingerprint() {
        if (type.equals("tablet_brightness")) return "brightness:" + device.brightness;
        if (type.equals("battery")) return "battery:" + device.battery + ":" + device.charging;
        if (type.equals("clock")) return "clock:" + (System.currentTimeMillis() / 60000);
        if (type.equals("connection_status")) return "connection:" + host.isConnected();
        if (checklist != null || notes != null || type.equals("label") || type.equals("action_button")) return "static";
        if (!fresh()) return "unavailable";
        if (type.equals("disk_usage")) return "disks:" + control.values.opt("disks");
        if (type.equals("system_monitor"))
            return "system:"
                    + control.values.opt("cpu")
                    + ":"
                    + control.values.opt("gpu")
                    + ":"
                    + control.values.opt("ramUsed")
                    + ":"
                    + control.values.opt("ramTotal")
                    + ":"
                    + control.values.opt("cpuGhz");
        if (type.equals("media_controls"))
            return "media:"
                    + control.values.opt("mediaTitle")
                    + ":"
                    + control.values.opt("mediaArtist")
                    + ":"
                    + control.values.opt("mediaPlaying");
        if (type.equals("cpu_monitor"))
            return "cpu:"
                    + (showUsage ? control.values.opt("cpu") : "")
                    + ":"
                    + (showFrequency ? control.values.opt("cpuGhz") : "")
                    + ":"
                    + (showTemperature ? control.values.opt("cpuTemperature") : "");
        if (type.equals("gpu_monitor"))
            return "gpu:"
                    + (showUsage ? control.values.opt("gpu") : "")
                    + ":"
                    + (showTemperature ? control.values.opt("gpuTemperature") : "");
        if (type.equals("ram_monitor"))
            return "ram:" + control.values.opt("ramUsed") + ":" + control.values.opt("ramTotal");
        if (type.equals("master_volume"))
            return "volume:" + control.values.opt("volume") + ":" + control.values.opt("muted");
        if (type.equals("application_volume")) return "app:" + appVolume();
        if (type.equals("audio_mixer"))
            return "mixer:"
                    + control.values.opt(FeatureContract.AUDIO_OUTPUTS)
                    + control.values.opt("sessions")
                    + ":"
                    + control.values.opt("volume")
                    + ":"
                    + control.values.opt("muted");
        if (type.equals("microphone")) return "mic:" + control.values.opt("micMuted");
        if (type.equals("mute")) return "mute:" + control.values.opt("muted");
        if (type.equals("game_mode")) return "game:" + control.values.opt("gameMode");
        return "monitoring:" + control.values.opt("monitoring");
    }

    Double number(String key) {
        if (!fresh() || control.values.isNull(key) || !control.values.has(key)) return null;
        double d = control.values.optDouble(key, Double.NaN);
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
        if (checklist != null) {
            checklist.draw(this, c, white, gray);
            return;
        }
        if (notes != null) {
            notes.draw(this, c, w, h, white);
            return;
        }
        if (type.equals("system_monitor")) {
            SystemMonitorPainter.draw(this, c, w, h, white, gray);
            return;
        }
        if (type.equals("disk_usage")) {
            DiskUsagePainter.draw(this, c, w, h, white, gray);
            return;
        }
        if (type.equals("media_controls")) {
            MediaControlsPainter.draw(this, c, w, h, white, gray);
            return;
        }
        if (type.endsWith("_monitor")) {
            ResourceMonitorPainter.draw(this, c, w, h, white, gray);
            return;
        }
        if (type.equals("audio_mixer")) {
            MixerPainter.draw(this, c, w, h, white, gray);
            return;
        }
        if (slider) {
            VerticalSliderPainter.draw(this, c, w, h, white, gray);
            return;
        }
        SimpleTilePainter.draw(this, c, w, h, white, gray);
    }

    public boolean onTouchEvent(MotionEvent e) {
        if (checklist != null) {
            return checklist.touch(this, e);
        }
        return notes != null ? notes.onTouch(this, e) : TileTouchHandler.onTouch(this, e);
    }

    public boolean performClick() {
        super.performClick();
        if (type.equals("action_button")
                || type.equals("microphone")
                || type.equals("game_mode")
                || type.equals("mute")
                || type.equals("monitoring")) host.command(this, 0);
        return true;
    }
}
