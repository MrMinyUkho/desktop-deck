namespace DesktopDeck;

internal sealed class ProfilesDialog : Form {
    readonly DeckRuntime runtime;
    readonly ListBox list = new() { Dock = DockStyle.Fill };
    readonly TextBox name = new() { Width = 330, MaxLength = 80, BackColor = Color.FromArgb(30, 30, 30), ForeColor = Color.WhiteSmoke };
    readonly Label active = new() { AutoSize = true };
    readonly FlowLayoutPanel controls = new() { Dock = DockStyle.Bottom, Height = 140, Padding = new(12) };
    public ProfilesDialog(DeckRuntime runtime) {
        this.runtime = runtime;
        Text = FeatureText.ProfileTitle;
        Size = new Size(650, 560);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.FromArgb(23, 23, 23);
        ForeColor = Color.WhiteSmoke;
        list.BackColor = BackColor;
        list.ForeColor = ForeColor;
        list.Font = new Font("Segoe UI", 12);
        list.DisplayMember = nameof(ProfileEntry.Name);
        Controls.Add(list);
        Controls.Add(controls);
        controls.Controls.Add(active);
        controls.SetFlowBreak(active, true);
        controls.Controls.Add(name);
        AddButton(FeatureText.Rename, Rename);
        AddButton(FeatureText.DuplicateProfile, () => Add(false));
        AddButton(FeatureText.EmptyProfile, () => Add(true));
        var activate = AddButton(FeatureText.OpenProfile, SwitchProfile);
        list.SelectedIndexChanged += (_, _) => name.Text = (list.SelectedItem as ProfileEntry)?.Name ?? "";
        list.DoubleClick += (_, _) => activate.PerformClick();
        FormClosing += (_, args) => args.Cancel = !controls.Enabled;
        Reload();
    }
    Button AddButton(string text, Func<Task> action) {
        var button = new Button { Text = text, AutoSize = true, Height = 34, BackColor = Color.FromArgb(40, 40, 40), ForeColor = Color.WhiteSmoke, FlatStyle = FlatStyle.Flat };
        button.Click += async (_, _) => {
            controls.Enabled = list.Enabled = false;
            try {
                await action();
                Reload();
            } catch (Exception error) {
                MessageBox.Show(this, error.Message, FeatureText.ProfilesErrorTitle);
            } finally {
                controls.Enabled = list.Enabled = true;
            }
        };
        controls.Controls.Add(button);
        return button;
    }
    void Reload() {
        list.Items.Clear();
        list.Items.AddRange(runtime.Profiles.Library.Entries.Cast<object>().ToArray());
        list.SelectedItem = runtime.Profiles.Library.Entries.First(e => e.Id == runtime.Profiles.Library.ActiveId);
        active.Text = FeatureText.CurrentProfile + ((ProfileEntry)list.SelectedItem!).Name + FeatureText.ProfileHint;
    }
    Task Rename() {
        var entry = list.SelectedItem as ProfileEntry;
        string title = name.Text;
        return Task.Run(() => {
            if (entry != null) {
                runtime.Profiles.Library.Rename(entry.Id, title);
                runtime.Apply(runtime.Config);
            }
        });
    }
    Task Add(bool empty) {
        string title = name.Text;
        return Task.Run(() => {
            var source = runtime.Config.Clone();
            if (empty) {
                source.Screens = [new DeckScreen { Id = Guid.NewGuid().ToString("N"), Name = FeatureText.MainScreen }];
                source.DefaultScreenId = source.Screens[0].Id;
                source.Actions.Clear();
                source.Icons.Clear();
            }
            string id = runtime.Profiles.Library.Add(title, source);
            runtime.Profiles.Switch(id);
        });
    }
    Task SwitchProfile() {
        var entry = list.SelectedItem as ProfileEntry;
        return Task.Run(() => {
            if (entry != null) {
                runtime.Profiles.Switch(entry.Id);
            }
        });
    }
}
