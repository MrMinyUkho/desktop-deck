package local.desktopdeck.probe;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.text.Layout;
import android.text.StaticLayout;
import android.text.TextPaint;
import android.view.MotionEvent;
import org.json.JSONArray;
import org.json.JSONObject;

/** Wrapped tasks with touch-sized rows and local scrolling. */
final class ChecklistPainter {
    private final String[] items;
    private final boolean[] completed;
    private final TextPaint paint = new TextPaint(Paint.ANTI_ALIAS_FLAG);
    private StaticLayout[] layouts;
    private float[] tops;
    private int width;
    private float density = 1;
    private float total;
    private float offset;
    private float downY;
    private float previousY;
    private boolean moved;
    private int pendingGeneration;
    private boolean[] confirmed;

    ChecklistPainter(JSONObject widget) {
        items = ChecklistData.items(widget.optString(NotesContract.TEXT_KEY, ""));
        completed = new boolean[items.length];
        JSONArray done = widget.optJSONArray(FeatureContract.COMPLETED);
        if (done != null) {
            for (int i = 0; i < done.length(); i++) {
                int index = done.optInt(i, -1);
                if (index >= 0 && index < completed.length) {
                    completed[index] = true;
                }
            }
        }
        confirmed = completed.clone();
    }
    private void prepare(Tile tile) {
        density = tile.getResources().getDisplayMetrics().density;
        int available = Math.max(1, (int) (tile.getWidth() / density) - 80);
        if (layouts != null && width == available) {
            return;
        }
        width = available;
        paint.setTextSize(22);
        layouts = new StaticLayout[items.length];
        tops = new float[items.length];
        total = 0;
        for (int i = 0; i < items.length; i++) {
            tops[i] = total;
            layouts[i] = new StaticLayout(items[i], paint, width,
                    Layout.Alignment.ALIGN_NORMAL, 1.1f, 2, false);
            total += Math.max(48, layouts[i].getHeight() + 16);
        }
    }
    void draw(Tile tile, Canvas canvas, int white, int gray) {
        prepare(tile);
        int root = canvas.save();
        canvas.scale(density, density);
        tile.text(canvas, tile.clip(tile.label, tile.getWidth() / density - 36, 21),
                18, 36, 21, tile.accent, Paint.Align.LEFT);
        int saved = canvas.save();
        canvas.clipRect(12, 50, tile.getWidth() / density - 12, (tile.getHeight() / density) - 12);
        for (int i = 0; i < items.length; i++) {
            float y = 56 + tops[i] - offset;
            if (y + layouts[i].getHeight() < 50 || y > (tile.getHeight() / density)) {
                continue;
            }
            tile.p.setColor(completed[i] ? tile.accent : gray);
            tile.p.setStyle(Paint.Style.STROKE);
            tile.p.setStrokeWidth(2);
            canvas.drawRect(20, y + 3, 42, y + 25, tile.p);
            if (completed[i]) {
                canvas.drawLine(24, y + 14, 30, y + 20, tile.p);
                canvas.drawLine(30, y + 20, 39, y + 7, tile.p);
            }
            tile.p.setStyle(Paint.Style.FILL);
            paint.setColor(completed[i] ? gray : white);
            paint.setStrikeThruText(completed[i]);
            int row = canvas.save();
            canvas.translate(56, y);
            layouts[i].draw(canvas);
            canvas.restoreToCount(row);
        }
        canvas.restoreToCount(saved);
        canvas.restoreToCount(root);
    }
    boolean touch(final Tile tile, MotionEvent event) {
        prepare(tile);
        float y = event.getY() / density;
        if (event.getActionMasked() == MotionEvent.ACTION_DOWN) {
            previousY = downY = y;
            moved = false;
            tile.getParent().requestDisallowInterceptTouchEvent(true);
        } else if (event.getActionMasked() == MotionEvent.ACTION_MOVE) {
            moved |= Math.abs(y - downY) > 12;
            offset = Math.max(0, Math.min(Math.max(0, total - (tile.getHeight() / density) + 68), offset + previousY - y));
            previousY = y;
            tile.invalidate();
        } else if (event.getActionMasked() == MotionEvent.ACTION_UP) {
            if (!moved && y >= 56 && y - 56 + offset < total && tile.host.isConnected()) {
                int index = items.length - 1;
                while (index > 0 && tops[index] > y - 56 + offset) {
                    index--;
                }
                if (!items[index].trim().equals("")) {
                    toggle(tile, index);
                }
            }
            tile.getParent().requestDisallowInterceptTouchEvent(false);
        } else if (event.getActionMasked() == MotionEvent.ACTION_CANCEL) {
            tile.getParent().requestDisallowInterceptTouchEvent(false);
        }
        return true;
    }
    private void toggle(final Tile tile, int index) {
        completed[index] = !completed[index];
        tile.host.command(tile, index, "", FeatureContract.TOGGLE_TASK);
        tile.invalidate();
        final int generation = ++pendingGeneration;
        tile.postDelayed(new Runnable() {
            public void run() {
                if (generation == pendingGeneration) {
                    System.arraycopy(confirmed, 0, completed, 0, completed.length);
                    tile.invalidate();
                }
            }
        }, 3000);
    }
}
