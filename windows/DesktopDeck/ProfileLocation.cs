namespace DesktopDeck;

/// <summary>Keep one portable profile outside MSIX-virtualized AppData.</summary>
public static class ProfileLocation {
    public static string DirectoryPath => Path.Combine(AppContext.BaseDirectory, "data", Environment.UserName);
    public static ConfigStore Open() {
        var store = new ConfigStore(DirectoryPath);
        if (File.Exists(store.PathFor("config.json")))
            return store;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var sources = new[] { Path.Combine(local, "DesktopDeck"), Path.Combine(local, "Packages", "OpenAI.Codex_2p2nqsd0c76g0", "LocalCache", "Local", "DesktopDeck") };
        Migrate(store, sources);
        return store;
    }
    public static void Migrate(ConfigStore destination, IEnumerable<string> sources) {
        if (File.Exists(destination.PathFor("config.json")))
            return;
        var candidates = new List<(DeckConfig Config, DateTime Time)>();
        int index = 0;
        foreach (var source in sources.Distinct(StringComparer.OrdinalIgnoreCase)) {
            foreach (var name in new[] { "config.json", "config.backup.json", "draft.json" }) {
                var path = Path.Combine(source, name);
                if (!File.Exists(path))
                    continue;
                // Preserve all source bytes, including drafts that should not silently replace live data.
                Directory.CreateDirectory(destination.PathFor("migration-backup"));
                File.Copy(path, Path.Combine(destination.PathFor("migration-backup"), $"{index}-{name}"), true);
                if (name == "draft.json")
                    continue;
                try {
                    var config = ConfigStore.Read(path);
                    config.Validate();
                    candidates.Add((config, File.GetLastWriteTimeUtc(path)));
                } catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidDataException or ArgumentException or NullReferenceException) { }
            }
            index++;
        }
        var chosen = candidates.OrderByDescending(c => c.Config.Revision).ThenByDescending(c => c.Time).FirstOrDefault();
        if (chosen.Config != null)
            destination.Save(chosen.Config);
    }
}
