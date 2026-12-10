package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;

import java.util.Locale;

/** Draws cpu_monitor, gpu_monitor and ram_monitor tiles: one ring with value and details. */
final class ResourceMonitorPainter {
    private ResourceMonitorPainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        t.text(c, t.label, 14, 28, 17, gray, Paint.Align.LEFT);
        float d = Math.min(w * .76f, h * .62f), cx = w / 2, cy = h * .5f, radius = d / 2;
        t.rect.set(cx - radius, cy - radius, cx + radius, cy + radius);
        t.p.setStyle(Paint.Style.STROKE);
        t.p.setStrokeWidth(Math.max(7, d * .06f));
        t.p.setStrokeCap(Paint.Cap.ROUND);
        t.p.setColor(Color.rgb(46, 46, 46));
        c.drawOval(t.rect, t.p);
        String key =
                t.type.equals("cpu_monitor")
                        ? "cpu"
                        : t.type.equals("gpu_monitor") ? "gpu" : "ramUsed";
        Double value = t.number(key);
        Double total = t.number("ramTotal");
        float fraction =
                value == null
                        ? 0
                        : (float)
                                (t.type.equals("ram_monitor")
                                        ? (total == null || total == 0 ? 0 : value / total)
                                        : value / 100);
        t.p.setColor(t.accent);
        if (value != null)
            c.drawArc(t.rect, -90, Math.max(0, Math.min(360, fraction * 360)), false, t.p);
        t.p.setStyle(Paint.Style.FILL);
        if (t.showUsage)
            t.text(
                    c,
                    value == null
                            ? "N/A"
                            : (t.type.equals("ram_monitor")
                                    ? t.numeric(key, 1)
                                    : t.numeric(key, 0) + "%"),
                    cx,
                    cy + 9,
                    Math.max(25, d * .27f),
                    white,
                    Paint.Align.CENTER);
        String sub =
                t.type.equals("cpu_monitor") && t.showFrequency
                        ? t.numeric("cpuGhz", 2) + " GHz"
                        : t.type.equals("ram_monitor")
                                ? "/ " + t.numeric("ramTotal", 1) + " GiB"
                                : "";
        t.text(c, sub, cx, cy + 38, 19, gray, Paint.Align.CENTER);
        String footer =
                t.type.equals("ram_monitor")
                        ? (value == null || total == null
                                ? "N/A"
                                : String.format(Locale.US, "%.0f%%", value / total * 100))
                        : t.numeric(
                                        t.type.equals("cpu_monitor")
                                                ? "cpuTemperature"
                                                : "gpuTemperature",
                                        0)
                                + " °C";
        if (t.type.equals("ram_monitor") || t.showTemperature)
            t.text(c, footer, cx, h - 22, 18, white, Paint.Align.CENTER);
    }
}
