package local.desktopdeck.probe;

import android.app.AlertDialog;
import android.content.DialogInterface;
import android.view.View;
import android.widget.TextView;
import android.content.Context;
import org.json.JSONArray;
import org.json.JSONObject;
import java.util.ArrayList;

/** Header profile picker: catalogs arrive in bounded ordered batches. */
final class ProfileMenu {
    interface Listener {
        void select(String id);
    }
    private final TextView view;
    private final ArrayList<String> ids = new ArrayList<String>();
    private final ArrayList<String> names = new ArrayList<String>();
    private int nextPart;
    private String active = "";
    Listener listener;

    ProfileMenu(Context context) {
        view = Views.text(context, "", 15, android.graphics.Color.rgb(220, 220, 220));
        view.setPadding(12, 8, 20, 8);
        view.setMaxWidth((int) (220 * context.getResources().getDisplayMetrics().density));
        view.setSingleLine(true);
        view.setEllipsize(android.text.TextUtils.TruncateAt.END);
        view.setVisibility(View.GONE);
        view.setOnClickListener(new View.OnClickListener() {
            public void onClick(View v) {
                show();
            }
        });
    }
    TextView view() {
        return view;
    }
    void accept(JSONObject packet) {
        int part = packet.optInt(FeatureContract.PART, -1);
        JSONArray entries = packet.optJSONArray(FeatureContract.PROFILES);
        if (entries == null || entries.length() > FeatureContract.CATALOG_PAGE_SIZE) {
            return;
        }
        if (part == 0) {
            ids.clear();
            names.clear();
            nextPart = 0;
        }
        if (part != nextPart || ids.size() > 100000) {
            return;
        }
        nextPart++;
        active = packet.optString(FeatureContract.ACTIVE_PROFILE_ID, "");
        for (int i = 0; i < entries.length(); i++) {
            JSONObject entry = entries.optJSONObject(i);
            if (entry != null && entry.optString(FeatureContract.NAME).length() <= 80) {
                ids.add(entry.optString(ProtocolConstants.KEY_ID));
                names.add(entry.optString(FeatureContract.NAME));
            }
        }
        int index = ids.indexOf(active);
        view.setText((index < 0 ? FeatureText.PROFILE : names.get(index)) + " ▾");
        view.setVisibility(ids.size() > 1 ? View.VISIBLE : View.GONE);
    }
    private void show() {
        final ArrayList<String> choices = new ArrayList<String>(ids);
        new AlertDialog.Builder(view.getContext()).setTitle(FeatureText.PROFILE)
                .setSingleChoiceItems(names.toArray(new String[0]), ids.indexOf(active), new DialogInterface.OnClickListener() {
                    public void onClick(DialogInterface dialog, int which) {
                    if (listener != null) {
                        listener.select(choices.get(which));
                    }
                    dialog.dismiss();
                    }
                }).setNegativeButton(FeatureText.CLOSE, null).show();
    }
}
