package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.Locale;

/** Draws the disk_usage tile: per-disk free space bars. */
final class DiskUsagePainter {
    private DiskUsagePainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        JSONArray disks = t.fresh() ? t.control.values.optJSONArray("disks") : null;
        int total = disks == null ? 0 : disks.length(),
                capacity = Math.max(1, (int) ((h - 12) / 44)),
                count = Math.min(total, capacity);
        boolean more = total > capacity;
        if (more) count = Math.max(0, capacity - 1);
        if (total == 0) {
            t.text(c, "Диски недоступны", w / 2, h / 2, 17, gray, Paint.Align.CENTER);
            return;
        }
        float rowHeight = (h - 12) / Math.max(1, count + (more ? 1 : 0));
        for (int i = 0; i < count; i++) {
            JSONObject disk = disks.optJSONObject(i);
            if (disk == null) continue;
            float y = 6 + i * rowHeight;
            t.text(c, disk.optString("name"), 12, y + 19, 16, white, Paint.Align.LEFT);
            String info =
                    String.format(
                            Locale.US,
                            "%.1f / %.1f GiB свободно",
                            disk.optDouble("freeGiB"),
                            disk.optDouble("totalGiB"));
            t.text(c, t.clip(info, w - 65, 14), w - 12, y + 19, 14, gray, Paint.Align.RIGHT);
            t.p.setColor(Color.rgb(46, 46, 46));
            t.rect.set(12, y + 29, w - 12, y + 36);
            c.drawRoundRect(t.rect, 3, 3, t.p);
            double used = disk.optDouble("usedPercent", 0);
            t.p.setColor(used >= 90 ? Color.rgb(248, 113, 113) : t.accent);
            t.rect.right = 12 + (w - 24) * (float) Math.max(0, Math.min(1, used / 100));
            c.drawRoundRect(t.rect, 3, 3, t.p);
        }
        if (more)
            t.text(
                    c,
                    "Ещё " + (total - count) + ": увеличь высоту",
                    w / 2,
                    h - 16,
                    13,
                    gray,
                    Paint.Align.CENTER);
    }
}
