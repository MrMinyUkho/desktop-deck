package local.desktopdeck.probe;

import android.os.SystemClock;
import android.view.MotionEvent;

/** Mixer gestures: drag a column's track to set volume, tap its icon to mute, drag elsewhere to scroll. */
final class MixerTouch {
    private static final float SLOP_DP = 8;
    private static final long SEND_INTERVAL_MS = 100;

    private MixerTouch() {
    }

    static boolean onTouch(Tile t, MotionEvent e) {
        switch (e.getActionMasked()) {
            case MotionEvent.ACTION_DOWN:
                down(t, e);
                break;
            case MotionEvent.ACTION_MOVE:
                move(t, e);
                break;
            case MotionEvent.ACTION_UP:
                up(t, e);
                break;
            case MotionEvent.ACTION_CANCEL:
                finish(t);
                break;
            default:
                break;
        }
        return true;
    }

    private static void down(Tile t, MotionEvent e) {
        MixerState m = t.mixer;
        t.downX = e.getX();
        t.downY = e.getY();
        t.pressed = false;
        m.moved = false;
        m.startScroll = m.scroll;
        m.slider = false;
        m.iconTap = false;
        MixerLayout layout = t.mixerLayout();
        int column = layout.columnAt(e.getX(), m.scroll);
        int zone = layout.zoneAt(e.getY());
        m.target = column < 0 ? "" : t.mixerTarget(column);
        if (zone == MixerLayout.ZONE_TRACK && !m.target.equals("")) {
            m.slider = true;
            t.dragging = true;
            t.localVolume = t.mixerVolume(column);
        } else {
            m.iconTap = zone == MixerLayout.ZONE_ICON && !m.target.equals("");
        }
        if ((m.slider || layout.maxScroll() > 0) && t.getParent() != null) {
            t.getParent().requestDisallowInterceptTouchEvent(true);
        }
        t.invalidate();
    }

    private static void move(Tile t, MotionEvent e) {
        MixerState m = t.mixer;
        if (m.slider) {
            send(t, e.getY(), false);
            return;
        }
        float slop = SLOP_DP * t.getResources().getDisplayMetrics().density;
        float dx = e.getX() - t.downX;
        if (Math.abs(dx) > slop || Math.abs(e.getY() - t.downY) > slop) {
            m.moved = true;
        }
        if (m.moved) {
            m.scroll = t.mixerLayout().clamp(m.startScroll - dx);
            t.invalidate();
        }
    }

    private static void up(Tile t, MotionEvent e) {
        MixerState m = t.mixer;
        if (m.slider) {
            send(t, e.getY(), true);
        } else if (m.iconTap && !m.moved) {
            t.host.command(t, 0, m.target, "toggle_mute");
        }
        finish(t);
    }

    private static void finish(Tile t) {
        t.dragging = false;
        t.mixer.slider = false;
        if (t.getParent() != null) {
            t.getParent().requestDisallowInterceptTouchEvent(false);
        }
        t.invalidate();
    }

    private static void send(Tile t, float y, boolean finalValue) {
        t.localVolume = t.mixerLayout().volumeAt(y);
        if (finalValue || SystemClock.elapsedRealtime() - t.lastSend >= SEND_INTERVAL_MS) {
            t.lastSend = SystemClock.elapsedRealtime();
            t.host.command(t, t.localVolume, t.mixer.target);
        }
        t.invalidate();
    }
}
