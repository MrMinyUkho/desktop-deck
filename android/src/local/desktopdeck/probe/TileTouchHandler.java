package local.desktopdeck.probe;

import android.os.SystemClock;
import android.view.MotionEvent;
import android.widget.Toast;

/** Turns touches on a tile into drag state, slider adjustments and host commands. */
final class TileTouchHandler {
    private TileTouchHandler() {
    }

    static boolean onTouch(Tile t, MotionEvent e) {
        if (t.type.equals("audio_mixer")) {
            return OutputPicker.touch(t, e) || MixerTouch.onTouch(t, e);
        }
        switch (e.getAction()) {
            case MotionEvent.ACTION_DOWN:
                t.downX = e.getX();
                t.downY = e.getY();
                t.pressed = true;
                t.dragging = t.slider;
                t.invalidate();
                return true;
            case MotionEvent.ACTION_MOVE:
                if (t.slider) {
                    adjust(t, e.getY(), false);
                    return true;
                }
                if (Math.abs(e.getX() - t.downX) > 24 || Math.abs(e.getY() - t.downY) > 24)
                    t.pressed = false;
                t.invalidate();
                return true;
            case MotionEvent.ACTION_CANCEL:
                t.pressed = false;
                t.dragging = false;
                t.invalidate();
                return true;
            case MotionEvent.ACTION_UP:
                if (t.slider) {
                    adjust(t, e.getY(), true);
                } else if (t.pressed
                        && e.getX() >= 0
                        && e.getY() >= 0
                        && e.getX() < t.getWidth()
                        && e.getY() < t.getHeight()) {
                    if (t.type.equals("media_controls")) {
                        if (e.getY() >= 65) {
                            String[] controls = {"previous", "play_pause", "next"};
                            t.host.command(
                                    t,
                                    0,
                                    controls[Math.min(2, (int) (e.getX() * 3 / t.getWidth()))]);
                        }
                    } else t.performClick();
                }
                t.pressed = false;
                t.dragging = false;
                t.invalidate();
                return true;
        }
        return true;
    }

    static void adjust(Tile t, float y, boolean finalValue) {
        if (!t.type.equals("tablet_brightness") && !t.host.isConnected()) {
            if (finalValue)
                Toast.makeText(t.getContext(), FeatureText.NO_CONNECTION, Toast.LENGTH_SHORT)
                        .show();
            return;
        }
        float top = t.getHeight() * .34f, bottom = t.getHeight() * .84f;
        float amount = Math.max(0, Math.min(100, 100 * (bottom - y) / (bottom - top)));
        if (t.type.equals("tablet_brightness")) {
            t.device.setBrightness(amount / 100);
            if (finalValue) t.device.saveBrightness();
        } else {
            t.localVolume = amount;
            if (finalValue || SystemClock.elapsedRealtime() - t.lastSend >= 100) {
                t.lastSend = SystemClock.elapsedRealtime();
                t.host.command(t, amount);
            }
        }
        t.invalidate();
    }
}
