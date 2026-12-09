package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;

import java.util.Date;
import java.util.Locale;

/** Draws simple tiles: clock, label and icon buttons with a status line. */
final class SimpleTilePainter {
    private SimpleTilePainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        if (t.type.equals("clock")) {
            t.text(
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
        if (t.type.equals("label")) {
            t.text(c, t.label, w / 2, h / 2 + 7, 22, white, Paint.Align.CENTER);
            return;
        }
        String sub = "",
                symbol =
                        t.label.length() > 0
                                ? t.label.substring(0, Math.min(2, t.label.length()))
                                        .toUpperCase(Locale.US)
                                : "•";
        if (t.type.equals("game_mode")) {
            symbol = "◈";
            sub = t.fresh() ? (t.control.values.optBoolean("gameMode") ? "ON" : "OFF") : "N/A";
        } else if (t.type.equals("microphone")) {
            symbol = "MIC";
            sub =
                    !t.fresh() || t.control.values.isNull("micMuted")
                            ? "N/A"
                            : t.control.values.optBoolean("micMuted") ? "MUTED" : "ON";
        } else if (t.type.equals("mute")) {
            symbol = "VOL";
            sub =
                    !t.fresh() || t.control.values.isNull("muted")
                            ? "N/A"
                            : t.control.values.optBoolean("muted") ? "MUTED" : "ON";
        } else if (t.type.equals("monitoring")) {
            symbol = "MON";
            sub = t.fresh() ? (t.control.values.optBoolean("monitoring") ? "ON" : "PAUSED") : "N/A";
        } else if (t.type.equals("connection_status")) {
            symbol = "USB";
            sub = t.host.isConnected() ? "Connected" : "Disconnected";
        } else if (t.type.equals("battery")) {
            symbol = t.device.battery < 0 ? "—" : t.device.battery + "%";
            sub = t.device.charging ? "Charging" : "Battery";
        }
        float cy = h * .36f;
        t.p.setColor(Color.rgb(40, 40, 40));
        c.drawCircle(w / 2, cy, 26, t.p);
        if (t.icon != null) {
            t.rect.set(w / 2 - 24, cy - 24, w / 2 + 24, cy + 24);
            c.drawBitmap(t.icon, null, t.rect, t.p);
        } else if (t.type.equals("action_button")) {
            SymbolPainter.draw(c, t.p, t.rect, t.label, w / 2, cy, t.builtin, t.accent);
        } else {
            t.text(c, symbol, w / 2, cy + 7, 18, t.accent, Paint.Align.CENTER);
        }
        if (t.showLabel) {
            t.text(c, t.label, w / 2, h * .68f, 17, white, Paint.Align.CENTER);
        }
        if (!sub.equals("")) {
            t.text(c, sub, w / 2, h * .87f, 16, gray, Paint.Align.CENTER);
        }
    }
}
