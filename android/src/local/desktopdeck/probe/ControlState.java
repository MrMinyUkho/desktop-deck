package local.desktopdeck.probe;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** Telemetry values received from Windows and the revision of locally confirmed controls. */
final class ControlState {
    JSONObject values = new JSONObject();
    long controlRevision;

    void applyState(JSONObject next, long updateRevision) {
        if (updateRevision < controlRevision) {
            try {
                for (String key : ProtocolConstants.CONTROL_KEYS)
                    if (values.has(key)) next.put(key, values.get(key));
            } catch (JSONException ignored) {
            }
        } else controlRevision = updateRevision;
        values = next;
    }

    /** Returns true when the values were changed and the UI should be repainted. */
    boolean applyAck(JSONObject changes, long ackRevision) {
        if (changes == null || ackRevision < controlRevision) {
            return false;
        }
        try {
            controlRevision = ackRevision;
            for (String name : ProtocolConstants.CONTROL_KEYS)
                if (changes.has(name)) values.put(name, changes.get(name));
            if (changes.has("applicationVolume")) {
                String application = changes.optString("application");
                JSONArray sessions = values.optJSONArray("sessions");
                if (sessions != null)
                    for (int i = 0; i < sessions.length(); i++) {
                        JSONObject session = sessions.getJSONObject(i);
                        if (application.equalsIgnoreCase(session.optString("name"))) {
                            session.put("volume", changes.get("applicationVolume"));
                            session.put("muted", changes.opt("applicationMuted"));
                        }
                    }
            }
            return true;
        } catch (JSONException ignored) {
            return false;
        }
    }

    void resetRevision() {
        controlRevision = 0;
    }

    void clearValues() {
        values = new JSONObject();
    }
}
