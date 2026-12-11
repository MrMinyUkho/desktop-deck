package local.desktopdeck.probe;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.IOException;
import java.util.Arrays;
import java.util.HashSet;

/** Validates a deck configuration against protocol v1 rules. Does not depend on android.*. */
final class ConfigValidator {
    interface IconIndex {
        boolean exists(String iconId);
    }

    private final IconIndex icons;

    ConfigValidator(IconIndex icons) {
        this.icons = icons;
    }

    void validate(JSONObject c) throws Exception {
        if (c.getInt("schemaVersion") != 1
                || c.getLong("revision") < 1
                || c.toString().getBytes("UTF-8").length > 58000)
            throw new IOException("Invalid configuration version/size");
        JSONArray screens = c.getJSONArray("screens");
        if (screens.length() < 1 || screens.length() > 64) throw new IOException("Invalid screens");
        HashSet<String> ids = new HashSet<String>(), screenIds = new HashSet<String>();
        boolean found = false;
        for (int i = 0; i < screens.length(); i++) {
            JSONObject s = screens.getJSONObject(i);
            String id = s.getString("id");
            if (!validId(id) || !screenIds.add(id) || s.getString("name").length() > 80)
                throw new IOException("Invalid screen ID/name");
            if (id.equals(c.getString("defaultScreenId"))) found = true;
            int columns = s.getInt("columns"), rows = s.getInt("rows");
            if (columns < 1 || columns > 24 || rows < 1 || rows > 16)
                throw new IOException("Invalid grid");
            boolean[][] occupied = new boolean[columns][rows];
            JSONArray widgets = s.getJSONArray("widgets");
            if (widgets.length() > 128) throw new IOException("Too many widgets");
            for (int j = 0; j < widgets.length(); j++) {
                JSONObject w = widgets.getJSONObject(j);
                String wid = w.getString("id"), type = w.getString("type");
                if (!validId(wid)
                        || !ids.add(wid)
                        || !Arrays.asList(ProtocolConstants.WIDGET_TYPES).contains(type)
                        || w.getString("label").length() > 80
                        || !w.getString("accent").matches("#[0-9a-fA-F]{6}"))
                    throw new IOException("Invalid widget");
                if (w.optString(NotesContract.TEXT_KEY, "").length() > NotesContract.MAX_LENGTH) {
                    throw new IOException("Notes text too long");
                }
                ChecklistData.validate(w);
                String icon = w.optString("iconId", "");
                if (!icon.equals("")
                        && (!icon.matches("[a-f0-9]{64}") || !icons.exists(icon)))
                    throw new IOException("Missing icon");
                int x = w.getInt("column"),
                        y = w.getInt("row"),
                        cw = w.getInt("columnSpan"),
                        rh = w.getInt("rowSpan");
                if (x < 0
                        || y < 0
                        || cw < 1
                        || rh < 1
                        || cw > columns
                        || rh > rows
                        || x > columns - cw
                        || y > rows - rh) throw new IOException("Out of grid");
                if (!type.equals("system_monitor")
                        && type.endsWith("_monitor")
                        && (cw < 2 || rh < 2)) throw new IOException("Monitor minimum 2x2");
                int minWidth = 96, minHeight = 100;
                if (type.equals("system_monitor") || type.equals("disk_usage")) {
                    minWidth = 280;
                    minHeight = 140;
                } else if (type.equals("media_controls") || type.equals(NotesContract.TYPE) || type.equals(FeatureContract.CHECKLIST)) {
                    minWidth = 240;
                    minHeight = 140;
                } else if (type.endsWith("_monitor")) {
                    minWidth = 140;
                    minHeight = 140;
                } else if (type.equals("master_volume")
                        || type.equals("application_volume")
                        || type.equals("tablet_brightness")) {
                    minWidth = 64;
                    minHeight = 140;
                } else if (type.equals("audio_mixer")) {
                    minWidth = 280;
                    minHeight = 240;
                } else if (type.equals("label")) {
                    minWidth = 48;
                    minHeight = 24;
                } else if (type.equals("clock")) {
                    minWidth = 96;
                    minHeight = 64;
                } else if (type.equals("action_button")) {
                    boolean shown = w.optBoolean("showLabel", true);
                    minWidth = shown ? 72 : 56;
                    minHeight = shown ? 96 : 56;
                }
                if (cw * 1248.0 / columns - 12 < minWidth || rh * 692.0 / rows - 12 < minHeight)
                    throw new IOException("Widget too small for rendering");
                for (int a = x; a < x + cw; a++)
                    for (int b = y; b < y + rh; b++) {
                        if (occupied[a][b]) throw new IOException("Overlapping widgets");
                        occupied[a][b] = true;
                    }
            }
        }
        if (!found) throw new IOException("Missing default screen");
    }

    static boolean validId(String id) {
        return id.matches("[a-zA-Z0-9_-]{1,80}");
    }
}
