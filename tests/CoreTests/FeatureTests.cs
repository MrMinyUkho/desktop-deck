using DesktopDeck;
using System.Text.Json;

internal static class FeatureTests {
    static void Check(bool condition) {
        if (!condition) {
            throw new Exception("Feature regression failed");
        }
    }
    static DeckConfig Example() => new() {
        DefaultScreenId = "main", Screens = [new DeckScreen { Id = "main", Name = "Главный" }]
    };
    public static void Run() {
        var config = Example();
        var history = new EditHistory();
        history.Record(config);
        config.Screens[0].Name = "Второй";
        history.Record(config);
        Check(history.Move(-1)!.Screens[0].Name == "Главный");
        Check(history.Move(1)!.Screens[0].Name == "Второй");
        history.Move(-1);
        config.Screens[0].Name = "Другая ветка";
        history.Record(config);
        Check(!history.CanRedo);
        history.Reset(config);
        Check(!history.CanUndo && !history.CanRedo);

        var task = WidgetRules.Create(FeatureContract.Checklist, config.Screens[0]);
        task.Text = "Работа\nПроверка\n";
        WidgetRules.Place(config.Screens[0], task, 0, 0);
        ChecklistRules.Toggle(task, 1);
        config.Validate();
        Check(config.Clone().Screens[0].Widgets[0].Completed.SequenceEqual([1]));
        ChecklistRules.Toggle(task, 1);
        Check(task.Completed.Count == 0);
        foreach (double invalid in new[] { -1d, .5, 3, double.NaN, 2 }) {
            bool rejected = false;
            try {
                ChecklistRules.Toggle(task, invalid);
            } catch (InvalidDataException) {
                rejected = true;
            }
            Check(rejected);
        }
        using var oldHello = JsonDocument.Parse("{\"capabilities\":{\"layout\":true}}");
        Check(!PeerCapabilities.Read(oldHello.RootElement, false).Features);
        using var newHello = JsonDocument.Parse("{\"capabilities\":{\"deckFeatures\":true}}");
        Check(PeerCapabilities.Read(newHello.RootElement, false).Features);
        Profiles(config);
        Console.WriteLine("PASS history undo/redo/branch/reset, checklist persistence/indices, profile isolation/reload and feature negotiation");
    }
    static void Profiles(DeckConfig initial) {
        string temporary = Path.GetFullPath(Path.GetTempPath());
        string directory = Path.Combine(temporary, "deck-feature-test-" + Guid.NewGuid().ToString("N"));
        try {
            var library = new ProfileLibrary(directory, initial);
            string first = library.ActiveId;
            string second = library.Add("Игры", initial);
            var changed = library.Read(second);
            changed.Screens[0].Name = "Изменено отдельно";
            library.Activate(second);
            library.SaveActive(changed);
            library.Rename(second, "Мои игры");
            var reopened = new ProfileLibrary(directory, initial);
            Check(reopened.ActiveId == second && reopened.Entries.Count == 2);
            Check(reopened.Read(first).Screens[0].Name != reopened.Read(second).Screens[0].Name);
            Check(reopened.Entries.Single(e => e.Id == second).Name == "Мои игры");
        } finally {
            if (Path.GetFullPath(directory).StartsWith(temporary, StringComparison.OrdinalIgnoreCase)
                    && Directory.Exists(directory)) {
                Directory.Delete(directory, true);
            }
        }
    }
}
