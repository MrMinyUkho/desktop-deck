package local.desktopdeck.probe;

import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Path;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.File;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.Locale;

/** Draws the audio_mixer tile: master and per-application volume rows with paging. */
final class MixerPainter {
    private MixerPainter() {
    }

    static void draw(Tile t, Canvas c, float w, float h, int white, int gray) {
        HashSet<String> usedIcons = new HashSet<String>();
        JSONArray currentSessions = t.sessions();
        if (currentSessions != null)
            for (int i = 0; i < currentSessions.length(); i++) {
                JSONObject item = currentSessions.optJSONObject(i);
                if (item != null) usedIcons.add(item.optString("iconId"));
            }
        for (String key : new ArrayList<String>(t.mixerIcons.keySet()))
            if (!usedIcons.contains(key)) {
                t.mixerIcons.remove(key).recycle();
            }
        t.text(c, t.label, 16, 25, 18, white, Paint.Align.LEFT);
        int count = t.mixerCount(), pageSize = t.mixerPageSize();
        t.mixerPage = Math.max(0, Math.min(t.mixerPage, Math.max(0, (count - 1) / pageSize)));
        int shown = t.mixerShown();
        float rowHeight = t.mixerRowHeight();
        for (int row = 0; row <= shown; row++) {
            JSONObject item = t.mixerSession(row);
            String name = row == 0 ? "__master__" : item.optString("name");
            float y = 36 + row * rowHeight, cy = y + rowHeight * .67f;
            double amount =
                    row == 0
                            ? (t.number("volume") == null ? 0 : t.number("volume"))
                            : item.optDouble("volume", 0);
            boolean muted =
                    row == 0 ? t.control.values.optBoolean("muted") : item.optBoolean("muted");
            if (t.dragging && !t.mixerIcon && name.equals(t.mixerTarget)) amount = t.localVolume;
            Bitmap image = null;
            String imageId = row == 0 ? "" : item.optString("iconId");
            if (imageId.matches("[a-f0-9]{64}")) {
                image = t.mixerIcons.get(imageId);
                if (image == null && t.mixerIcons.size() < 16) {
                    image =
                            BitmapFactory.decodeFile(
                                    new File(t.getContext().getFilesDir(), "icons/" + imageId + ".png")
                                            .getPath());
                    if (image != null) t.mixerIcons.put(imageId, image);
                }
            }
            if (image != null) {
                t.rect.set(15, cy - 12, 39, cy + 12);
                c.drawBitmap(image, null, t.rect, t.p);
            } else {
                t.p.setColor(gray);
                t.p.setStyle(Paint.Style.STROKE);
                t.p.setStrokeWidth(2);
                c.drawRect(21, cy - 7, 28, cy + 7, t.p);
                Path speaker = new Path();
                speaker.moveTo(28, cy - 7);
                speaker.lineTo(37, cy - 13);
                speaker.lineTo(37, cy + 13);
                speaker.lineTo(28, cy + 7);
                speaker.close();
                c.drawPath(speaker, t.p);
                t.p.setStyle(Paint.Style.FILL);
            }
            if (muted) {
                t.p.setColor(Color.rgb(248, 113, 113));
                t.p.setStrokeWidth(3);
                c.drawLine(15, cy + 15, 45, cy - 15, t.p);
            }
            t.text(
                    c,
                    t.clip(row == 0 ? "Общая громкость" : name, w - 120, 13),
                    54,
                    y + 12,
                    13,
                    white,
                    Paint.Align.LEFT);
            t.text(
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
            t.p.setColor(Color.rgb(110, 110, 110));
            t.rect.set(left, trackY - 2, right, trackY + 2);
            c.drawRoundRect(t.rect, 2, 2, t.p);
            t.p.setColor(t.accent);
            t.rect.right = thumb;
            c.drawRoundRect(t.rect, 2, 2, t.p);
            t.p.setColor(Color.rgb(75, 75, 75));
            c.drawCircle(thumb, trackY, 9, t.p);
            t.p.setColor(muted ? gray : t.accent);
            c.drawCircle(thumb, trackY, 4, t.p);
        }
        t.text(
                c,
                count == 0
                        ? "Приложения появятся при воспроизведении"
                        : "‹     "
                                + (t.mixerPage + 1)
                                + " / "
                                + Math.max(1, (count + pageSize - 1) / pageSize)
                                + "     ›",
                w / 2,
                h - 9,
                12,
                gray,
                Paint.Align.CENTER);
    }
}
