package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;

/** Draws the system_monitor tile: CPU, GPU and RAM rings. */
final class SystemMonitorPainter {
    private SystemMonitorPainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        String[] keys = {"cpu", "gpu", "ramUsed"}, names = {"CPU", "GPU", "RAM"};
        int[] colors = {
            Color.rgb(217, 70, 239), Color.rgb(103, 232, 249), Color.rgb(163, 230, 53)
        };
        float cell = w / 3, d = Math.min(cell - 18, h - 65);
        for (int i = 0; i < 3; i++) {
            float cx = cell * (i + .5f), cy = h / 2;
            Double v = t.number(keys[i]), total = t.number("ramTotal");
            t.text(c, names[i], cx, 26, 15, gray, Paint.Align.CENTER);
            t.rect.set(cx - d / 2, cy - d / 2, cx + d / 2, cy + d / 2);
            t.p.setStyle(Paint.Style.STROKE);
            t.p.setStrokeWidth(6);
            t.p.setStrokeCap(Paint.Cap.ROUND);
            t.p.setColor(Color.rgb(46, 46, 46));
            c.drawOval(t.rect, t.p);
            float fraction =
                    v == null
                            ? 0
                            : (float)
                                    (i == 2
                                            ? (total == null || total <= 0 ? 0 : v / total)
                                            : v / 100);
            t.p.setColor(colors[i]);
            if (v != null)
                c.drawArc(t.rect, -90, Math.max(0, Math.min(360, fraction * 360)), false, t.p);
            t.p.setStyle(Paint.Style.FILL);
            t.text(
                    c,
                    v == null
                            ? "N/A"
                            : t.numeric(keys[i], i == 2 ? 1 : 0) + (i == 2 ? "" : "%"),
                    cx,
                    cy + 7,
                    Math.max(17, Math.min(32, d * .25f)),
                    white,
                    Paint.Align.CENTER);
            t.text(
                    c,
                    i == 2
                            ? "/ " + t.numeric("ramTotal", 1) + " GiB"
                            : i == 0 ? t.numeric("cpuGhz", 2) + " GHz" : "",
                    cx,
                    h - 12,
                    13,
                    gray,
                    Paint.Align.CENTER);
        }
    }
}
