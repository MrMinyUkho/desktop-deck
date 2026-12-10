package local.desktopdeck.probe;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.BatteryManager;
import android.view.Window;
import android.view.WindowManager;

/** Tablet battery level and screen brightness, with brightness persisted in preferences. */
final class DeviceState {
    interface Listener {
        void onBatteryChanged();
    }

    int battery = -1;
    boolean charging;
    float brightness = .8f;
    private final Window window;
    private final SharedPreferences preferences;

    final BroadcastReceiver batteryReceiver;

    DeviceState(Window window, SharedPreferences preferences, final Listener listener) {
        this.window = window;
        this.preferences = preferences;
        batteryReceiver =
                new BroadcastReceiver() {
                    public void onReceive(Context c, Intent i) {
                        int scale = i.getIntExtra(BatteryManager.EXTRA_SCALE, 100);
                        battery =
                                100
                                        * i.getIntExtra(BatteryManager.EXTRA_LEVEL, 0)
                                        / Math.max(1, scale);
                        charging = i.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0) != 0;
                        listener.onBatteryChanged();
                    }
                };
    }

    void loadBrightness() {
        brightness = preferences.getFloat("brightness", .8f);
        setBrightness(brightness);
    }

    void setBrightness(float value) {
        brightness = Math.max(.05f, Math.min(1, value));
        WindowManager.LayoutParams p = window.getAttributes();
        p.screenBrightness = brightness;
        window.setAttributes(p);
    }

    void saveBrightness() {
        preferences.edit().putFloat("brightness", brightness).apply();
    }
}
