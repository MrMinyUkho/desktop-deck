package local.desktopdeck.probe;

import org.json.JSONObject;

/** UI boundary between the header picker and the session command sender. */
final class ProfileClient implements ProfileMenu.Listener {
    private final DeckActivity activity;

    ProfileClient(DeckActivity activity) {
        this.activity = activity;
    }
    public void select(String id) {
        if (activity.connected) {
            activity.commands.sendCommand(FeatureContract.PROFILE_HEADER, activity.revision,
                    0, id, FeatureContract.SELECT_PROFILE);
        }
    }
    static void accept(final DeckActivity activity, final JSONObject packet) {
        activity.ui.post(new Runnable() {
            public void run() {
                activity.layout.profiles.accept(packet);
            }
        });
    }
}
