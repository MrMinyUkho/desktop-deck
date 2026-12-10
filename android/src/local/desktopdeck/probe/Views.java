package local.desktopdeck.probe;

import android.content.Context;
import android.view.Gravity;
import android.widget.TextView;

/** Small view factories shared by the deck screens. */
final class Views {
    private Views() {
    }

    static TextView text(Context context, String value, int size, int color) {
        TextView v = new TextView(context);
        v.setText(value);
        v.setTextSize(size);
        v.setTextColor(color);
        v.setGravity(Gravity.CENTER_VERTICAL);
        return v;
    }
}
