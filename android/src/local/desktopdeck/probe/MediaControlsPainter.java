package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Path;

/** Draws the media_controls tile: track title, artist and previous/play/next buttons. */
final class MediaControlsPainter {
    private MediaControlsPainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        t.text(
                c,
                t.clip(
                        t.fresh()
                                ? t.control.values.optString("mediaTitle", "Нет активного плеера")
                                : "Медиа недоступно",
                        w - 20,
                        18),
                w / 2,
                30,
                18,
                white,
                Paint.Align.CENTER);
        t.text(
                c,
                t.clip(
                        t.fresh() ? t.control.values.optString("mediaArtist", "") : "",
                        w - 20,
                        14),
                w / 2,
                55,
                14,
                gray,
                Paint.Align.CENTER);
        boolean playing = t.fresh() && t.control.values.optBoolean("mediaPlaying");
        for (int i = 0; i < 3; i++) {
            button(t.p, c, w * (i + .5f) / 3, h - 40, i, playing);
        }
    }

    private static void button(
            Paint p, Canvas c, float cx, float cy, int index, boolean playing) {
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
}
