using System.Text.Json;

namespace DesktopDeck;

public sealed partial class DeckRuntime {
    readonly object featureGate = new();
    ProfileManager? profiles;
    public ProfileManager Profiles {
        get {
            lock (featureGate) {
                return profiles ??= new(this);
            }
        }
    }
    readonly AudioOutputCatalog audioOutputs = new();
    void EnrichFeatures(Dictionary<string, object?> values, IReadOnlyList<Widget> widgets, bool visible) {
        if (visible && widgets.Any(w => w.Type == "audio_mixer")) {
            values[FeatureContract.AudioOutputs] = audioOutputs.Snapshot();
        }
    }
    Widget HeaderWidget(string id) {
        if (id != FeatureContract.ProfileHeader) {
            throw new InvalidDataException("Unknown active widget");
        }
        return new Widget { Id = FeatureContract.ProfileHeader, Type = FeatureContract.ProfileHeader };
    }
    bool HandleFeature(Widget widget, JsonElement root, Dictionary<string, object?> ack) {
        string operation = root.TryGetProperty(FeatureContract.Operation, out var op) ? op.GetString() ?? "" : "";
        if (widget.Type == FeatureContract.ProfileHeader && operation == FeatureContract.SelectProfile) {
            Profiles.Switch(root.GetProperty(FeatureContract.Application).GetString() ?? "", true);
            return true;
        }
        if (widget.Type == FeatureContract.Checklist && operation == FeatureContract.ToggleTask) {
            var copy = Config.Clone();
            var task = copy.Screens.SelectMany(s => s.Widgets).Single(w => w.Id == widget.Id);
            ChecklistRules.Toggle(task, root.GetProperty(FeatureContract.Value).GetDouble());
            Apply(copy);
            return true;
        }
        if (widget.Type == "audio_mixer" && operation == FeatureContract.SelectOutput) {
            audioOutputs.Select(root.GetProperty(FeatureContract.Application).GetString() ?? "");
            ack[FeatureContract.AudioOutputs] = audioOutputs.Snapshot(true);
            return true;
        }
        return false;
    }
}
