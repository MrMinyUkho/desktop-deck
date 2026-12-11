using System.Text.Json;

namespace DesktopDeck;

public sealed record ProfileEntry(string Id, string Name);

public sealed class ProfileLibrary {
    public string ActiveId { get; private set; }
    public List<ProfileEntry> Entries { get; private set; } = [];
    readonly string directory;
    readonly object gate = new();
    string IndexPath => Path.Combine(directory, "index.json");
    public ProfileLibrary(string directory, DeckConfig initial) {
        this.directory = directory;
        Directory.CreateDirectory(directory);
        if (File.Exists(IndexPath)) {
            var saved = JsonSerializer.Deserialize<Index>(File.ReadAllText(IndexPath))
                ?? throw new InvalidDataException(FeatureText.CorruptProfileIndex);
            Entries = saved.Entries;
            ActiveId = saved.ActiveId;
            if (Entries.Count == 0 || Entries.Select(e => e.Id).Distinct().Count() != Entries.Count
                    || Entries.Any(e => !ValidId(e.Id) || !ValidName(e.Name))
                    || !Entries.Any(e => e.Id == ActiveId)) {
                throw new InvalidDataException(FeatureText.InvalidProfileIndex);
            }
        } else {
            ActiveId = Guid.NewGuid().ToString("N");
            Entries.Add(new(ActiveId, FeatureText.PrimaryProfile));
            SaveActive(initial);
            SaveIndex();
        }
    }

    static bool ValidId(string id) => Guid.TryParseExact(id, "N", out _);
    static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) && name.Length <= 80;
    string PathFor(string id) {
        if (!ValidId(id) || !Entries.Any(entry => entry.Id == id)) {
            throw new InvalidDataException(FeatureText.UnknownProfile);
        }
        return Path.Combine(directory, id + ".json");
    }
    static void Atomic(string path, string text) {
        File.WriteAllText(path + ".tmp", text);
        File.Move(path + ".tmp", path, true);
    }
    void SaveIndex() => Atomic(IndexPath, JsonSerializer.Serialize(new Index(ActiveId, Entries)));
    public void SaveActive(DeckConfig config) {
        lock (gate) {
            config.Validate();
            Atomic(PathFor(ActiveId), JsonSerializer.Serialize(config, DeckConfig.Json));
        }
    }
    public DeckConfig Read(string id) {
        lock (gate) {
            var config = ConfigStore.Read(PathFor(id));
            config.Validate();
            return config;
        }
    }
    public void Activate(string id) {
        lock (gate) {
            PathFor(id);
            ActiveId = id;
            SaveIndex();
        }
    }
    public string Add(string name, DeckConfig source) {
        lock (gate) {
            if (!ValidName(name)) {
                throw new InvalidDataException(FeatureText.ProfileNameLength);
            }
            string id = Guid.NewGuid().ToString("N");
            var copy = source.Clone();
            copy.Validate();
            Atomic(Path.Combine(directory, id + ".json"), JsonSerializer.Serialize(copy, DeckConfig.Json));
            Entries.Add(new(id, name.Trim()));
            SaveIndex();
            return id;
        }
    }
    public void Rename(string id, string name) {
        lock (gate) {
            PathFor(id);
            if (!ValidName(name)) {
                throw new InvalidDataException(FeatureText.ProfileNameLength);
            }
            Entries[Entries.FindIndex(e => e.Id == id)] = new(id, name.Trim());
            SaveIndex();
        }
    }
    sealed record Index(string ActiveId, List<ProfileEntry> Entries);
}
