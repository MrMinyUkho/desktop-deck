package local.desktopdeck.probe;

import android.graphics.Bitmap;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;

import org.json.JSONArray;
import org.json.JSONObject;

import java.util.HashSet;
import java.util.Locale;

/** Draws the audio_mixer tile: master and per-application vertical sliders in a scrollable row. */
final class MixerPainter {
    private static final int TRACK_COLOR = Color.rgb(42, 42, 42);
    private static final int MUTED_COLOR = Color.rgb(110, 110, 110);
    private static final int MUTE_MARK_COLOR = Color.rgb(248, 113, 113);

    private MixerPainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        t.mixer.icons.retain(usedIcons(t));
        OutputPicker.draw(t, c, white);
        MixerLayout layout = t.mixerLayout();
        t.mixer.scroll = layout.clamp(t.mixer.scroll);
        if (t.mixerCount() == 0) {
            t.text(c, FeatureText.NO_APPS, w / 2, h / 2 + MixerLayout.HEADER_PX / 2, 14, gray, Paint.Align.CENTER);
            return;
        }
        c.save();
        c.clipRect(0, MixerLayout.HEADER_PX, w, h);
        int last = layout.lastVisible(t.mixer.scroll);
        for (int i = layout.firstVisible(t.mixer.scroll); i <= last; i++) {
            drawColumn(t, c, layout, i, white, gray);
        }
        c.restore();
        drawScrollbar(t, c, layout, w);
    }

    private static HashSet<String> usedIcons(Tile t) {
        HashSet<String> used = new HashSet<String>();
        JSONArray sessions = t.sessions();
        for (int i = 0; sessions != null && i < sessions.length(); i++) {
            JSONObject item = sessions.optJSONObject(i);
            if (item != null) {
                used.add(item.optString("iconId"));
            }
        }
        return used;
    }

    private static void drawColumn(
            Tile t, Canvas c, MixerLayout layout, int column, int white, int gray) {
        JSONObject item = t.mixerSession(column);
        String target = t.mixerTarget(column);
        float amount = t.mixerVolume(column);
        if (t.dragging && t.mixer.slider && target.equals(t.mixer.target)) {
            amount = t.localVolume;
        }
        if (item == null) {
            return;
        }
        boolean muted = item.optBoolean("muted");
        String iconId = item.optString("iconId");
        Bitmap image = t.mixer.icons.get(t.getContext(), iconId);
        int color = image == null ? t.accent : t.mixer.icons.accent(iconId, image, t.accent);
        float left = layout.columnLeft(column, t.mixer.scroll);
        float cx = left + layout.columnWidth() / 2;
        t.text(c, String.format(Locale.US, "%.0f%%", amount), cx, layout.percentY() + 5, 14, white, Paint.Align.CENTER);
        drawTrack(t, c, layout, cx, amount, muted ? MUTED_COLOR : color);
        drawIcon(t, c, layout, cx, image, item, muted, gray);
    }

    private static void drawTrack(Tile t, Canvas c, MixerLayout layout, float cx, float amount, int color) {
        float half = layout.trackWidth() / 2;
        float top = layout.trackTop();
        float bottom = layout.trackBottom();
        t.p.setStyle(Paint.Style.FILL);
        t.p.setColor(TRACK_COLOR);
        t.rect.set(cx - half, top, cx + half, bottom);
        c.drawRoundRect(t.rect, half, half, t.p);
        t.p.setColor(color);
        t.rect.top = bottom - (bottom - top) * Math.max(0, Math.min(100, amount)) / 100;
        c.drawRoundRect(t.rect, half, half, t.p);
    }

    private static void drawIcon(
            Tile t, Canvas c, MixerLayout layout, float cx, Bitmap image, JSONObject item, boolean muted, int gray) {
        float cy = layout.iconCenterY();
        float size = 14 * t.getResources().getDisplayMetrics().density;
        if (image != null) {
            t.rect.set(cx - size, cy - size, cx + size, cy + size);
            c.drawBitmap(image, null, t.rect, t.p);
        } else {
            String name = MixerLayout.shortName(item.optString("name"));
            t.text(c, t.clip(name, layout.columnWidth() - 4, 12), cx, cy + 4, 12, gray, Paint.Align.CENTER);
        }
        if (muted) {
            t.p.setStyle(Paint.Style.STROKE);
            t.p.setColor(MUTE_MARK_COLOR);
            t.p.setStrokeWidth(3);
            c.drawLine(cx - size, cy + size, cx + size, cy - size, t.p);
            t.p.setStyle(Paint.Style.FILL);
        }
    }

    private static void drawScrollbar(Tile t, Canvas c, MixerLayout layout, float w) {
        float max = layout.maxScroll();
        if (max <= 0) {
            return;
        }
        float barWidth = Math.max(24, w * w / layout.contentWidth());
        float x = (w - barWidth) * t.mixer.scroll / max;
        float y = layout.scrollbarY();
        t.p.setStyle(Paint.Style.FILL);
        t.p.setColor(MUTED_COLOR);
        t.rect.set(x, y - 1.5f, x + barWidth, y + 1.5f);
        c.drawRoundRect(t.rect, 1.5f, 1.5f, t.p);
    }
}
