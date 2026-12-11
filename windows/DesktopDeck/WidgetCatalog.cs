namespace DesktopDeck;

internal sealed class WidgetCatalog : Form {
    readonly Action<string> add;
    public WidgetCatalog(Action<string> add) {
        this.add = add;
        Text = FeatureText.CatalogTitle;
        Size = new Size(870, 740);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(19, 19, 19);
        ForeColor = Color.WhiteSmoke;
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new(12) };
        Controls.Add(flow);
        foreach (string type in Widget.Types) {
            flow.Controls.Add(Card(type));
        }
    }
    Control Card(string type) {
        var card = new Panel { Width = 250, Height = 245, Margin = new(8), BackColor = Color.FromArgb(34, 34, 34) };
        var preview = new Panel { Dock = DockStyle.Top, Height = 130 };
        var screen = new DeckScreen { Id = "sample", Name = "Пример" };
        var widget = new Widget {
            Id = "sample_widget", Type = type, Label = WidgetNames.Display(type),
            ColumnSpan = 12, RowSpan = 8, Text = "Первое дело\nВторое дело", Completed = [0]
        };
        screen.Widgets.Add(widget);
        var config = new DeckConfig { DefaultScreenId = screen.Id, Screens = [screen] };
        preview.Paint += (_, args) => {
            using var painter = new PreviewPainter();
            painter.Draw(args.Graphics, new(0, 0, preview.Width, preview.Height), config, screen,
                SampleValues(), true, null, false);
        };
        var title = new Label { Text = WidgetNames.Display(type), Dock = DockStyle.Top, Height = 25, TextAlign = ContentAlignment.MiddleCenter };
        var description = new Label { Text = WidgetDescriptions.For(type), Dock = DockStyle.Fill, Padding = new(8, 4, 8, 0) };
        var button = new Button { Text = FeatureText.AddWidget, Dock = DockStyle.Bottom, Height = 32, BackColor = Color.FromArgb(50, 50, 50), ForeColor = Color.WhiteSmoke, FlatStyle = FlatStyle.Flat };
        button.Click += (_, _) => {
            try {
                add(type);
                Close();
            } catch (InvalidDataException error) {
                MessageBox.Show(this, error.Message, FeatureText.NoSpace);
            }
        };
        card.Controls.Add(description);
        card.Controls.Add(title);
        card.Controls.Add(preview);
        card.Controls.Add(button);
        return card;
    }
    static Dictionary<string, object?> SampleValues() => new() {
        ["cpu"] = 35d, ["gpu"] = 48d, ["ramUsed"] = 8d, ["ramTotal"] = 16d,
        ["volume"] = 60d, ["mediaTitle"] = "Название трека", ["mediaArtist"] = "Исполнитель",
        ["mediaPlaying"] = true, ["micMuted"] = false, ["gameMode"] = false
    };
}
