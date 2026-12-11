package local.desktopdeck.probe;

import android.app.Dialog;
import android.content.Context;
import android.graphics.Color;
import android.graphics.drawable.ColorDrawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.StateListDrawable;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowManager;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;

/** Single-choice popup drawn entirely by the app, so it looks the same on every Android version. */
final class ChoiceDialog {
    interface Listener {
        void onChoice(int index);
    }

    private static final int SCRIM = Color.argb(160, 0, 0, 0);
    private static final int CARD = Color.rgb(30, 30, 30);
    private static final int ROW_PRESSED = Color.rgb(58, 58, 58);
    private static final int ROW_SELECTED = Color.rgb(44, 44, 44);
    private static final int TEXT = Color.rgb(242, 242, 242);
    private static final int TEXT_DIM = Color.rgb(153, 153, 153);
    private static final float CARD_WIDTH_DP = 420;
    private static final float ROW_HEIGHT_DP = 52;
    private static final float MARGIN_DP = 16;
    private static final float MAX_HEIGHT_RATIO = .8f;

    private ChoiceDialog() {
    }

    static void show(
            Context context,
            String title,
            String[] names,
            int selected,
            int accent,
            final Listener listener) {
        final Dialog dialog = new Dialog(context, android.R.style.Theme_Translucent_NoTitleBar);
        final float density = context.getResources().getDisplayMetrics().density;
        int screenWidth = context.getResources().getDisplayMetrics().widthPixels;
        int screenHeight = context.getResources().getDisplayMetrics().heightPixels;

        LinearLayout card = new LinearLayout(context);
        card.setOrientation(LinearLayout.VERTICAL);
        card.setBackground(rounded(CARD, 16 * density));
        card.setClickable(true);
        card.addView(label(context, title, 18, TEXT, density, true));

        LinearLayout rows = new LinearLayout(context);
        rows.setOrientation(LinearLayout.VERTICAL);
        for (int i = 0; i < names.length; i++) {
            rows.addView(row(context, dialog, names[i], i, i == selected, accent, density, listener));
        }
        card.addView(scroller(context, rows, (int) (screenHeight * MAX_HEIGHT_RATIO)));
        TextView close = label(context, FeatureText.CLOSE, 16, TEXT_DIM, density, false);
        close.setGravity(Gravity.CENTER);
        close.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) {
                dialog.dismiss();
            }
        });
        card.addView(close);

        FrameLayout root = new FrameLayout(context);
        root.setBackgroundColor(SCRIM);
        root.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) {
                dialog.dismiss();
            }
        });
        int cardWidth = (int) Math.min(CARD_WIDTH_DP * density, screenWidth - 2 * MARGIN_DP * density);
        root.addView(card, new FrameLayout.LayoutParams(cardWidth, ViewGroup.LayoutParams.WRAP_CONTENT, Gravity.CENTER));
        dialog.setContentView(root);
        dialog.getWindow().setLayout(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT);
        dialog.getWindow().addFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN);
        dialog.show();
    }

    private static ScrollView scroller(Context context, View content, final int maxHeight) {
        ScrollView scroll = new ScrollView(context) {
            protected void onMeasure(int widthSpec, int heightSpec) {
                super.onMeasure(widthSpec, View.MeasureSpec.makeMeasureSpec(maxHeight, View.MeasureSpec.AT_MOST));
            }
        };
        scroll.addView(content);
        return scroll;
    }

    private static View row(
            Context context,
            final Dialog dialog,
            String name,
            final int index,
            boolean selected,
            int accent,
            float density,
            final Listener listener) {
        TextView view = label(context, (selected ? "● " : "    ") + name, 16, selected ? accent : TEXT, density, false);
        view.setMinHeight((int) (ROW_HEIGHT_DP * density));
        view.setGravity(Gravity.CENTER_VERTICAL);
        view.setSingleLine(true);
        view.setEllipsize(android.text.TextUtils.TruncateAt.END);
        StateListDrawable background = new StateListDrawable();
        background.addState(new int[] {android.R.attr.state_pressed}, new ColorDrawable(ROW_PRESSED));
        background.addState(new int[0], new ColorDrawable(selected ? ROW_SELECTED : Color.TRANSPARENT));
        view.setBackground(background);
        view.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) {
                dialog.dismiss();
                listener.onChoice(index);
            }
        });
        return view;
    }

    private static TextView label(Context context, String text, float size, int color, float density, boolean title) {
        TextView view = new TextView(context);
        view.setText(text);
        view.setTextSize(size);
        view.setTextColor(color);
        int pad = (int) (16 * density);
        view.setPadding(pad, title ? pad : (int) (12 * density), pad, title ? (int) (8 * density) : (int) (12 * density));
        return view;
    }

    private static GradientDrawable rounded(int color, float radius) {
        GradientDrawable drawable = new GradientDrawable();
        drawable.setColor(color);
        drawable.setCornerRadius(radius);
        return drawable;
    }
}
