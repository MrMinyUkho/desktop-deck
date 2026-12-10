package local.desktopdeck.probe;

import android.content.Context;
import android.graphics.Color;
import android.graphics.drawable.GradientDrawable;
import android.view.Gravity;
import android.view.View;
import android.widget.LinearLayout;
import android.widget.TextView;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.util.List;

/** Chooses the active screen and fills the tile grid and the screen tabs for it. */
final class ScreenNavigator {
    interface Listener {
        void onScreenSelected(String id);
    }

    private final Context context;
    private final DeckGrid grid;
    private final LinearLayout navigation;
    private final List<Tile> tiles;
    private final TileHost host;
    private final DeviceState device;
    private final ControlState control;
    private final Listener listener;

    ScreenNavigator(
            Context context,
            DeckGrid grid,
            LinearLayout navigation,
            List<Tile> tiles,
            TileHost host,
            DeviceState device,
            ControlState control,
            Listener listener) {
        this.context = context;
        this.grid = grid;
        this.navigation = navigation;
        this.tiles = tiles;
        this.host = host;
        this.device = device;
        this.control = control;
        this.listener = listener;
    }

    /** Returns activeId when such a screen exists, otherwise the default screen id. */
    static String resolve(JSONObject config, String activeId) throws JSONException {
        JSONArray screens = config.getJSONArray("screens");
        for (int i = 0; i < screens.length(); i++) {
            if (screens.getJSONObject(i).getString("id").equals(activeId)) {
                return activeId;
            }
        }
        return config.getString("defaultScreenId");
    }

    /** Returns the id of the screen next to activeId, or null when activeId is unknown. */
    static String neighbour(JSONObject config, String activeId, int direction)
            throws JSONException {
        JSONArray screens = config.getJSONArray("screens");
        for (int i = 0; i < screens.length(); i++) {
            if (screens.getJSONObject(i).getString("id").equals(activeId)) {
                int next = (i + direction + screens.length()) % screens.length();
                return screens.getJSONObject(next).getString("id");
            }
        }
        return null;
    }

    /** Returns false when no screen matches activeId and nothing was changed. */
    boolean show(JSONObject config, String activeId) throws JSONException {
        JSONArray screens = config.getJSONArray("screens");
        JSONObject selected = null;
        for (int i = 0; i < screens.length(); i++) {
            if (screens.getJSONObject(i).getString("id").equals(activeId)) {
                selected = screens.getJSONObject(i);
            }
        }
        if (selected == null) {
            return false;
        }
        grid.removeAllViews();
        for (Tile old : tiles) {
            old.recycle();
        }
        tiles.clear();
        grid.columns = selected.getInt("columns");
        grid.rows = selected.getInt("rows");
        JSONArray widgets = selected.getJSONArray("widgets");
        for (int i = 0; i < widgets.length(); i++) {
            Tile tile = new Tile(context, host, device, control, widgets.getJSONObject(i));
            tiles.add(tile);
            grid.addView(tile);
        }
        navigation.removeAllViews();
        for (int i = 0; i < screens.length(); i++) {
            addTab(screens.getJSONObject(i), activeId);
        }
        return true;
    }

    private void addTab(JSONObject screen, String activeId) throws JSONException {
        final String id = screen.getString("id");
        TextView tab =
                Views.text(
                        context,
                        screen.getString("name"),
                        16,
                        id.equals(activeId) ? Color.rgb(192, 132, 252) : Color.GRAY);
        tab.setGravity(Gravity.CENTER);
        GradientDrawable background = new GradientDrawable();
        background.setColor(id.equals(activeId) ? Color.rgb(44, 32, 57) : Color.rgb(23, 23, 23));
        background.setCornerRadius(20);
        tab.setBackground(background);
        LinearLayout.LayoutParams lp = new LinearLayout.LayoutParams(0, 40, 1);
        lp.setMargins(5, 4, 5, 4);
        navigation.addView(tab, lp);
        tab.setOnClickListener(
                new View.OnClickListener() {
                    public void onClick(View view) {
                        listener.onScreenSelected(id);
                    }
                });
    }
}
