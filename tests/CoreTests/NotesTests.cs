using DesktopDeck;
using System.Text.Json;

internal static class NotesTests {
    public static void Run() {
        var config = DeckConfig.Defaults();
        var screen = new DeckScreen { Id = "notes_test", Name = "Notes" };
        config.Screens.Add(screen);
        var widget = WidgetRules.Create(NotesContract.Type, screen);
        widget.Text = "План на день\n• Работа\n\nВторая строка 😀";
        WidgetRules.Place(screen, widget, 0, 0);
        config.Validate();
        var clone = config.Clone();
        string actual = clone.Screens.Last().Widgets.Single().Text;
        if (actual != widget.Text) {
            throw new Exception("Notes text did not survive profile round trip");
        }
        string tablet = JsonSerializer.Serialize(config.Tablet(), DeckConfig.Json);
        using var document = JsonDocument.Parse(tablet);
        string? transferred = document.RootElement.GetProperty("screens")[1]
            .GetProperty("widgets")[0].GetProperty(NotesContract.TextKey).GetString();
        if (transferred != widget.Text || !WidgetRules.TryResize(screen, widget, 6, 8)) {
            throw new Exception("Notes transfer or resize failed");
        }
        widget.Text = new string('a', NotesContract.MaxLength);
        config.Validate();
        widget.Text += "a";
        bool rejected = false;
        try {
            config.Validate();
        } catch (InvalidDataException) {
            rejected = true;
        }
        if (!rejected) {
            throw new Exception("Notes length limit not enforced");
        }
        Console.WriteLine("Notes round trip, transfer, resize and length limit passed");
    }
}
