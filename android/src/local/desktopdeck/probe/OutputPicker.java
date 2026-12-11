package local.desktopdeck.probe;

import android.app.AlertDialog;
import android.content.DialogInterface;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.view.MotionEvent;
import org.json.JSONArray;
import org.json.JSONObject;

/** Output selector is limited to IDs advertised by Windows; normal volume gestures remain unchanged. */
final class OutputPicker {
    static void draw(Tile tile, Canvas canvas, int white) {
        JSONArray outputs = tile.control.values.optJSONArray(FeatureContract.AUDIO_OUTPUTS);
        String name = FeatureText.OUTPUT_PICK;
        if (outputs != null) {
            for (int i = 0; i < outputs.length(); i++) {
                JSONObject item = outputs.optJSONObject(i);
                if (item != null && item.optBoolean("selected")) {
                    name = item.optString(FeatureContract.NAME);
                }
            }
        }
        tile.text(canvas, tile.clip(name + " ▾", tile.getWidth() - 32, 16),
                16, 25, 16, white, Paint.Align.LEFT);
    }
    static boolean touch(Tile tile, MotionEvent event) {
        if (event.getActionMasked() == MotionEvent.ACTION_DOWN && event.getY() >= 36) {
            return false;
        }
        if (event.getActionMasked() == MotionEvent.ACTION_DOWN) {
            tile.downX = event.getX();
            tile.downY = event.getY();
            tile.getParent().requestDisallowInterceptTouchEvent(true);
            return true;
        }
        if (tile.downY >= 36) {
            return false;
        }
        if (event.getActionMasked() == MotionEvent.ACTION_UP) {
            if (Math.abs(event.getY() - tile.downY) < 16 && tile.host.isConnected()) {
                show(tile);
            }
            tile.getParent().requestDisallowInterceptTouchEvent(false);
        }
        return true;
    }
    private static void show(final Tile tile) {
        JSONArray outputs = tile.control.values.optJSONArray(FeatureContract.AUDIO_OUTPUTS);
        if (outputs == null || outputs.length() == 0) {
            new AlertDialog.Builder(tile.getContext()).setMessage(FeatureText.NO_OUTPUTS)
                    .setPositiveButton(FeatureText.CLOSE, null).show();
            return;
        }
        int count = Math.min(32, outputs.length());
        final String[] ids = new String[count];
        String[] names = new String[count];
        int selected = -1;
        for (int i = 0; i < count; i++) {
            JSONObject item = outputs.optJSONObject(i);
            ids[i] = item == null ? "" : item.optString(ProtocolConstants.KEY_ID);
            names[i] = item == null ? FeatureText.UNAVAILABLE : item.optString(FeatureContract.NAME);
            if (item != null && item.optBoolean("selected")) {
                selected = i;
            }
        }
        new AlertDialog.Builder(tile.getContext()).setTitle(FeatureText.OUTPUT_TITLE)
                .setSingleChoiceItems(names, selected, new DialogInterface.OnClickListener() {
                    public void onClick(DialogInterface dialog, int which) {
                    tile.host.command(tile, 0, ids[which], FeatureContract.SELECT_OUTPUT);
                    dialog.dismiss();
                    }
                }).setNegativeButton(FeatureText.CLOSE, null).show();
    }
    private OutputPicker() {
    }
}
