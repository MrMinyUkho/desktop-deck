package local.desktopdeck.probe;

import android.content.Context;
import android.graphics.Color;
import android.view.Gravity;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.TextView;

import java.util.List;

/** Builds the deck view hierarchy: header, tile grid, screen tabs and the address overlay. */
final class DeckLayout {
    final FrameLayout root;
    final ProfileMenu profiles;
    final TextView connectionLabel;
    final TextView addressView;
    final LinearLayout navigation;
    final DeckGrid grid;

    DeckLayout(Context context, List<Tile> tiles, DeckGrid.SwipeListener swipeListener) {
        root = new FrameLayout(context);
        root.setBackgroundColor(Color.rgb(9, 9, 9));
        LinearLayout body = new LinearLayout(context);
        body.setOrientation(LinearLayout.VERTICAL);
        body.setPadding(16, 10, 16, 10);
        root.addView(body, new FrameLayout.LayoutParams(-1, -1));
        LinearLayout header = new LinearLayout(context);
        header.setGravity(Gravity.CENTER_VERTICAL);
        body.addView(header, new LinearLayout.LayoutParams(-1, 40));
        TextView title = Views.text(context, "DESKTOP DECK", 18, Color.rgb(220, 220, 220));
        header.addView(title, new LinearLayout.LayoutParams(0, -1, 1));
        connectionLabel = Views.text(context, "Waiting for USB", 15, Color.rgb(163, 230, 53));
        profiles = new ProfileMenu(context);
        header.addView(profiles.view());
        header.addView(connectionLabel);
        grid = new DeckGrid(context, tiles, swipeListener);
        body.addView(grid, new LinearLayout.LayoutParams(-1, 0, 1));
        navigation = new LinearLayout(context);
        navigation.setGravity(Gravity.CENTER_VERTICAL);
        body.addView(navigation, new LinearLayout.LayoutParams(-1, 48));
        addressView = Views.text(context, "", 26, Color.rgb(242, 242, 242));
        addressView.setGravity(Gravity.CENTER);
        addressView.setPadding(40, 24, 40, 24);
        addressView.setBackgroundColor(Color.argb(220, 9, 9, 9));
        FrameLayout.LayoutParams addressParams = new FrameLayout.LayoutParams(-2, -2);
        addressParams.gravity = Gravity.CENTER;
        root.addView(addressView, addressParams);
    }
}
