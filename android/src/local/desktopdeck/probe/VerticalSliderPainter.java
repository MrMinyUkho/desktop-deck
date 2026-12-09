package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;

import java.util.Locale;

/** Draws vertical slider tiles: master volume, application volume and tablet brightness. */
final class VerticalSliderPainter {
    private VerticalSliderPainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        t.text(
                c,
                t.clip(t.label, w - 8, Math.min(17, w * .18f)),
                w / 2,
                h * .11f,
                Math.min(17, w * .18f),
                white,
                Paint.Align.CENTER);
        boolean local = t.type.equals("tablet_brightness");
        Double current = t.type.equals("application_volume") ? t.appVolume() : t.number("volume");
        float amount =
                local
                        ? t.device.brightness * 100
                        : (t.dragging
                                ? t.localVolume
                                : (current == null ? 0 : current.floatValue()));
        t.text(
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
        t.p.setColor(Color.rgb(42, 42, 42));
        t.rect.set(w / 2 - sw / 2, top, w / 2 + sw / 2, bottom);
        c.drawRoundRect(t.rect, sw / 2, sw / 2, t.p);
        t.p.setColor(Color.rgb(212, 212, 212));
        t.rect.top = bottom - (bottom - top) * amount / 100;
        c.drawRoundRect(t.rect, sw / 2, sw / 2, t.p);
        t.text(
                c,
                local ? "☀" : "VOL",
                w / 2,
                h * .96f,
                Math.min(16, w * .18f),
                white,
                Paint.Align.CENTER);
    }
}
