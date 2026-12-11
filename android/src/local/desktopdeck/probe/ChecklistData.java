package local.desktopdeck.probe;

import org.json.JSONArray;
import org.json.JSONObject;

/** Platform-independent checklist limits and parsing. */
final class ChecklistData {
    static String[] items(String text) {
        return text.replace("\r", "").split("\n", -1);
    }

    static void validate(JSONObject widget) throws Exception {
        if (!widget.optString(ProtocolConstants.KEY_TYPE).equals(FeatureContract.CHECKLIST)) {
            return;
        }
        int count = items(widget.optString(NotesContract.TEXT_KEY, "")).length;
        if (count > FeatureContract.MAX_TASKS) {
            throw new Exception("Checklist has more than 128 items");
        }
        boolean[] seen = new boolean[count];
        JSONArray done = widget.optJSONArray(FeatureContract.COMPLETED);
        if (done == null) {
            return;
        }
        for (int i = 0; i < done.length(); i++) {
            double value = done.getDouble(i);
            int index = (int) value;
            if (value != index || index < 0 || index >= count || seen[index]) {
                throw new Exception("Invalid checklist completion index");
            }
            seen[index] = true;
        }
    }
}
