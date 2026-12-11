package local.desktopdeck.probe;

/** Mirrored by Windows FeatureContract.cs; protocol/v1.md. */
final class FeatureContract {
    static final String COMPLETED = "completed";
    static final String PART = "part";
    static final String PROFILES = "profiles";
    static final String ACTIVE_PROFILE_ID = "activeProfileId";
    static final String NAME = "name";
    static final String CAPABILITY = "deckFeatures";
    static final String CHECKLIST = "checklist";
    static final String PROFILE_HEADER = "__profile__";
    static final String PROFILE_CATALOG = "profile_catalog";
    static final String SELECT_PROFILE = "select_profile";
    static final String TOGGLE_TASK = "toggle_task";
    static final String SELECT_OUTPUT = "select_output";
    static final String AUDIO_OUTPUTS = "audioOutputs";
    static final int CATALOG_PAGE_SIZE = 32;
    static final int MAX_TASKS = 128;

    private FeatureContract() {
    }
}
