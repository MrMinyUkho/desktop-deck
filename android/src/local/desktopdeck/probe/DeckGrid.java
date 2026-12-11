package local.desktopdeck.probe;

import android.content.Context;
import android.view.MotionEvent;
import android.view.ViewGroup;

import java.util.List;

/** Grid host for tiles: measures and lays them out by cell and detects horizontal swipes. */
final class DeckGrid extends ViewGroup {
    interface SwipeListener {
        void onSwipe(int direction);
    }

    static final int TILE_GAP = 12;

    int columns = 12, rows = 8;
    float downX, downY;
    boolean blockSwipe, swiping;
    private final List<Tile> tiles;
    private final SwipeListener swipeListener;

    DeckGrid(Context context, List<Tile> tiles, SwipeListener swipeListener) {
        super(context);
        this.tiles = tiles;
        this.swipeListener = swipeListener;
        setClipChildren(true);
    }

    protected void onMeasure(int w, int h) {
        int width = MeasureSpec.getSize(w), height = MeasureSpec.getSize(h);
        setMeasuredDimension(width, height);
        for (int i = 0; i < getChildCount(); i++) {
            Tile t = (Tile) getChildAt(i);
            t.measure(
                    MeasureSpec.makeMeasureSpec(
                            Math.max(1, t.cw * width / columns - TILE_GAP), MeasureSpec.EXACTLY),
                    MeasureSpec.makeMeasureSpec(
                            Math.max(1, t.rh * height / rows - TILE_GAP), MeasureSpec.EXACTLY));
        }
    }

    protected void onLayout(boolean changed, int l, int t, int r, int b) {
        int width = r - l, height = b - t;
        for (int i = 0; i < getChildCount(); i++) {
            Tile tile = (Tile) getChildAt(i);
            int x = tile.col * width / columns + TILE_GAP / 2, y = tile.row * height / rows + TILE_GAP / 2;
            tile.layout(x, y, x + tile.getMeasuredWidth(), y + tile.getMeasuredHeight());
        }
    }

    public boolean onInterceptTouchEvent(MotionEvent e) {
        if (e.getAction() == MotionEvent.ACTION_DOWN) {
            downX = e.getX();
            downY = e.getY();
            blockSwipe = false;
            swiping = false;
            for (Tile t : tiles)
                if (t.slider
                        && e.getX() >= t.getLeft()
                        && e.getX() < t.getRight()
                        && e.getY() >= t.getTop()
                        && e.getY() < t.getBottom()) blockSwipe = true;
        }
        if (e.getAction() == MotionEvent.ACTION_MOVE
                && !blockSwipe
                && Math.abs(e.getX() - downX) > 48
                && Math.abs(e.getX() - downX) > Math.abs(e.getY() - downY) * 1.5f) {
            swiping = true;
            return true;
        }
        return false;
    }

    public boolean onTouchEvent(MotionEvent e) {
        if (e.getAction() == MotionEvent.ACTION_DOWN) {
            downX = e.getX();
            downY = e.getY();
            return true;
        }
        if (e.getAction() == MotionEvent.ACTION_UP) {
            float delta = e.getX() - downX;
            if (!blockSwipe
                    && Math.abs(delta) > 64
                    && Math.abs(delta) > Math.abs(e.getY() - downY) * 1.5f)
                swipeListener.onSwipe(delta < 0 ? 1 : -1);
            swiping = false;
            return true;
        }
        return true;
    }
}
