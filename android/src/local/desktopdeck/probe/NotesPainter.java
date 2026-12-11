package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.text.Layout;
import android.text.StaticLayout;
import android.text.TextPaint;
import android.view.MotionEvent;

/** Static PC-authored text; no keyboard, commands or background work on the tablet. */
final class NotesPainter {
    private final String text;
    private final TextPaint paint = new TextPaint(Paint.ANTI_ALIAS_FLAG);
    private StaticLayout layout;
    private int layoutWidth;
    private float offset;
    private float previousY;

    NotesPainter(String text) {
        this.text = text;
    }

    void draw(Tile tile, Canvas canvas, float width, float height, int white) {
        tile.text(canvas, tile.clip(tile.label, width - 36, 21), 18, 36,
                21, tile.accent, Paint.Align.LEFT);
        int available = Math.max(1, (int) width - 36);
        if (layout == null || layoutWidth != available) {
            paint.setColor(white);
            paint.setTextSize(22);
            String body = text.length() == 0 ? "Добавь текст в настройках виджета" : text;
            layout = new StaticLayout(body, paint, available, Layout.Alignment.ALIGN_NORMAL,
                    1.15f, 3, false);
            layoutWidth = available;
        }
        offset = Math.max(0, Math.min(offset, maximumOffset(tile)));
        int saved = canvas.save();
        canvas.clipRect(18, 56, width - 18, height - 16);
        canvas.translate(18, 56 - offset);
        layout.draw(canvas);
        canvas.restoreToCount(saved);
        if (maximumOffset(tile) > 0) {
            tile.p.setColor(tile.accent);
            float track = height - 72;
            float thumb = Math.max(18, track * track / layout.getHeight());
            float y = 56 + (track - thumb) * offset / maximumOffset(tile);
            canvas.drawRect(width - 8, y, width - 5, y + thumb, tile.p);
        }
    }

    private float maximumOffset(Tile tile) {
        return layout == null ? 0 : Math.max(0, layout.getHeight() - tile.getHeight() + 72);
    }

    boolean onTouch(Tile tile, MotionEvent event) {
        if (event.getActionMasked() == MotionEvent.ACTION_DOWN) {
            previousY = event.getY();
            tile.getParent().requestDisallowInterceptTouchEvent(true);
        } else if (event.getActionMasked() == MotionEvent.ACTION_MOVE) {
            offset = Math.max(0, Math.min(maximumOffset(tile), offset + previousY - event.getY()));
            previousY = event.getY();
            tile.invalidate();
        } else if (event.getActionMasked() == MotionEvent.ACTION_UP
                || event.getActionMasked() == MotionEvent.ACTION_CANCEL) {
            tile.getParent().requestDisallowInterceptTouchEvent(false);
        }
        return true;
    }
}
