namespace DesktopDeck;

public sealed class ProfileManager {
    readonly DeckRuntime runtime;
    readonly object gate = new();
    public ProfileLibrary Library { get; }
    public bool EditorOpen { get; set; }
    public ProfileManager(DeckRuntime runtime) {
        this.runtime = runtime;
        Library = new(Path.Combine(runtime.Store.DirectoryPath, "profiles"), runtime.Config);
    }
    public void Switch(string id, bool fromTablet = false) {
        lock (gate) {
            if (fromTablet && EditorOpen) {
                throw new InvalidOperationException(FeatureText.CloseEditorBeforeSwitch);
            }
            if (id == Library.ActiveId) {
                Library.SaveActive(runtime.Config);
                return;
            }
            var next = Library.Read(id);
            Library.SaveActive(runtime.Config);
            next.Settings = runtime.Config.Clone().Settings;
            runtime.Apply(next);
            Library.Activate(id);
        }
    }
    public async Task SendCatalogue(Ndjson wire, CancellationToken token) {
        ProfileEntry[] entries;
        string active;
        lock (gate) {
            entries = Library.Entries.ToArray();
            active = Library.ActiveId;
        }
        int parts = (entries.Length + FeatureContract.CatalogPageSize - 1) / FeatureContract.CatalogPageSize;
        for (int part = 0; part < parts; part++) {
            await wire.WriteAsync(new {
                v = 1, type = FeatureContract.ProfileCatalog, id = Guid.NewGuid().ToString("N"),
                part, parts, activeProfileId = active,
                profiles = entries.Skip(part * FeatureContract.CatalogPageSize)
                    .Take(FeatureContract.CatalogPageSize).Select(e => new { id = e.Id, name = e.Name })
            }, token);
        }
    }
}
