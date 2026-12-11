package local.desktopdeck.probe;

import android.os.SystemClock;
import android.view.MotionEvent;
import android.widget.Toast;

import org.json.JSONArray;
import org.json.JSONObject;

/** Turns touches on a tile into drag state, slider adjustments and host commands. */
final class TileTouchHandler {
    private TileTouchHandler() {
    }

    static boolean onTouch(Tile t, MotionEvent e) {
        if (t.type.equals("audio_mixer") && OutputPicker.touch(t, e)) {
            return true;
        }
        switch (e.getAction()) {
            case MotionEvent.ACTION_DOWN:
                t.downX = e.getX();
                t.downY = e.getY();
                t.pressed = true;
                t.dragging = t.slider;
                if (t.type.equals("audio_mixer")) {
                    t.mixerTarget = t.mixerHit(e.getY());
                    t.mixerIcon = e.getX() < 54;
                    JSONObject current = null;
                    JSONArray list = t.sessions();
                    if (list != null)
                        for (int i = 0; i < list.length(); i++)
                            if (list.optJSONObject(i) != null
                                    && list.optJSONObject(i)
                                            .optString("name")
                                            .equals(t.mixerTarget))
                                current = list.optJSONObject(i);
                    t.localVolume =
                            t.mixerTarget.equals("__master__")
                                    ? (t.number("volume") == null
                                            ? 0
                                            : t.number("volume").floatValue())
                                    : current == null
                                            ? 0
                                            : (float) current.optDouble("volume", 0);
                }
                t.invalidate();
                return true;
            case MotionEvent.ACTION_MOVE:
                if (t.slider) {
                    if (t.type.equals("audio_mixer")) adjustMixer(t, e.getX(), e.getY(), false);
                    else adjust(t, e.getY(), false);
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
                    if (t.type.equals("audio_mixer")) adjustMixer(t, e.getX(), e.getY(), true);
                    else adjust(t, e.getY(), true);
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

    static void adjustMixer(Tile t, float x, float y, boolean finalValue) {
        if (t.downY >= t.getHeight() - 24) {
            if (finalValue && Math.abs(y - t.downY) < 24) {
                int pages = Math.max(1, (t.mixerCount() + t.mixerPageSize() - 1) / t.mixerPageSize());
                t.mixerPage =
                        Math.max(
                                0,
                                Math.min(pages - 1, t.mixerPage + (x < t.getWidth() / 2 ? -1 : 1)));
                t.invalidate();
            }
            return;
        }
        if (t.mixerTarget.equals("")) return;
        if (t.mixerIcon) {
            if (finalValue && Math.abs(x - t.downX) < 24 && Math.abs(y - t.downY) < 24)
                t.host.command(t, 0, t.mixerTarget, "toggle_mute");
            return;
        }
        t.localVolume = Math.max(0, Math.min(100, 100 * (x - 54) / (t.getWidth() - 74)));
        if (finalValue || SystemClock.elapsedRealtime() - t.lastSend >= 100) {
            t.lastSend = SystemClock.elapsedRealtime();
            t.host.command(t, t.localVolume, t.mixerTarget);
        }
        t.invalidate();
    }
}
