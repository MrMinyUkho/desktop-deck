namespace DesktopDeck;

// Mirrored by Android FeatureContract.java; see protocol/v1.md.
public static class FeatureContract {
    public const string Operation = "operation";
    public const string Application = "application";
    public const string Value = "value";
    public const string Capability = "deckFeatures";
    public const string Checklist = "checklist";
    public const string ProfileHeader = "__profile__";
    public const string ProfileCatalog = "profile_catalog";
    public const string SelectProfile = "select_profile";
    public const string ToggleTask = "toggle_task";
    public const string SelectOutput = "select_output";
    public const string AudioOutputs = "audioOutputs";
    public const int CatalogPageSize = 32;
    public const int MaxTasks = 128;
}

public sealed partial class Widget {
    public List<int> Completed { get; set; } = [];
}
