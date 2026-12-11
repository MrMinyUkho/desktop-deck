using System.Drawing.Drawing2D;
using System.Text.Json;

namespace DesktopDeck;

public sealed class Configurator : Form {
    readonly DeckRuntime runtime;
    DeckConfig draft;
    readonly ListBox screens = new() { Dock = DockStyle.Fill };
    readonly ListBox widgets = new() { Dock = DockStyle.Fill };
    readonly ComboBox library = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    readonly PropertyGrid properties = new() { Dock = DockStyle.Fill, HelpVisible = true, ToolbarVisible = false, PropertySort = PropertySort.Categorized };
    readonly Preview preview = new() { Dock = DockStyle.Fill };
    readonly System.Windows.Forms.Timer previewTimer = new() { Interval = 2000 };
    IReadOnlyDictionary<string, object?>? lastPreviewState;
    long lastPreviewMinute;
    readonly Label status = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(6) };
    readonly Label result = new() { AutoSize = true, Padding = new Padding(6), ForeColor = Color.FromArgb(163, 230, 53) };
    DeckScreen? Screen => screens.SelectedItem as DeckScreen;
    Widget? Selected => widgets.SelectedItem as Widget;
    Widget? clipboard;
    bool dirty;
    public Configurator(DeckRuntime runtime) {
        this.runtime = runtime;
        draft = runtime.Config.Clone();
        try {
            var saved = ConfigStore.Read(runtime.Store.PathFor("draft.json"));
            saved.Validate();
            draft = saved;
        } catch (Exception e) when (e is IOException or JsonException or InvalidDataException or NullReferenceException) { }
        bool migratedDraft = draft.MigrateCompactWidgets();
        preview.AssetSource = runtime.Asset;
        preview.ConfigSource = () => draft;
        preview.StateSource = () => runtime.LatestState;
        preview.ConnectionSource = () => runtime.IsConnected;
        Text = "Desktop Deck — Настройка планшета";
        Width = 1380;
        Height = 900;
        MinimumSize = new Size(1120, 730);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(19, 19, 19);
        ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 10);
        var outer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(16) };
        outer.RowStyles.Add(new(SizeType.Absolute, 42));
        outer.RowStyles.Add(new(SizeType.Absolute, 56));
        outer.RowStyles.Add(new(SizeType.Percent, 100));
        outer.RowStyles.Add(new(SizeType.Absolute, 66));
        Controls.Add(outer);
        outer.Controls.Add(status, 0, 0);
        var toolbar = Buttons(("Настройки подключения", ConnectionSettings), ("Выбрать видеокарту…", ChooseGpu), ("Импорт…", Import), ("Экспорт…", Export), ("Журналы", () => { runtime.CollectTabletLogs(); result.Text = "Журналы собраны в папке DesktopDeck / logs"; }
        ));
        outer.Controls.Add(toolbar, 0, 1);
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        body.ColumnStyles.Add(new(SizeType.Absolute, 230));
        body.ColumnStyles.Add(new(SizeType.Percent, 100));
        body.ColumnStyles.Add(new(SizeType.Absolute, 290));
        outer.Controls.Add(body, 0, 2);
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7 };
        left.RowStyles.Add(new(SizeType.Absolute, 30));
        left.RowStyles.Add(new(SizeType.Absolute, 85));
        left.RowStyles.Add(new(SizeType.Absolute, 48));
        left.RowStyles.Add(new(SizeType.Absolute, 30));
        left.RowStyles.Add(new(SizeType.Percent, 100));
        left.RowStyles.Add(new(SizeType.Absolute, 108));
        left.RowStyles.Add(new(SizeType.Absolute, 45));
        left.Controls.Add(Caption("ЭКРАНЫ"), 0, 0);
        left.Controls.Add(screens, 0, 1);
        left.Controls.Add(Buttons(("+ Экран", AddScreen), ("Настроить", () => { widgets.ClearSelected(); ShowSelection(); }
        )), 0, 2);
        left.Controls.Add(Caption("ВИДЖЕТЫ НА ЭКРАНЕ"), 0, 3);
        left.Controls.Add(widgets, 0, 4);
        var add = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var addWidget = Button("+ Добавить виджет…", AddWidget);
        addWidget.Width = 216;
        var addApp = Button("+ Добавить приложение…", AddApplication);
        addApp.Width = 216;
        add.Controls.Add(addWidget);
        add.Controls.Add(addApp);
        left.Controls.Add(add, 0, 5);
        undoDelete = Button("↶ Вернуть удалённый", UndoDelete);
        undoDelete.Enabled = false;
        left.Controls.Add(undoDelete, 0, 6);
        body.Controls.Add(left, 0, 0);
        var center = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        center.RowStyles.Add(new(SizeType.Absolute, 52));
        center.RowStyles.Add(new(SizeType.Percent, 100));
        center.Controls.Add(new Label { Text = "1. Добавь виджет   2. Выбери его на планшете ниже\nПеретащи для перемещения · тяни за фиолетовый угол для размера", Dock = DockStyle.Fill, ForeColor = Color.Silver, TextAlign = ContentAlignment.MiddleCenter }, 0, 0);
        center.Controls.Add(preview, 0, 1);
        body.Controls.Add(center, 1, 0);
        editor.Dock = DockStyle.Fill;
        editor.AutoScroll = true;
        editor.FlowDirection = FlowDirection.TopDown;
        editor.WrapContents = false;
        editor.Padding = new Padding(12, 4, 0, 0);
        body.Controls.Add(editor, 2, 0);
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        footer.ColumnStyles.Add(new(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new(SizeType.Absolute, 170));
        var footerButtons = Buttons(("Отменить изменения", Revert), ("Сохранить черновик", SaveDraft));
        footerButtons.Controls.Add(result);
        footer.Controls.Add(footerButtons, 0, 0);
        var apply = Button("✓ Сохранить на планшет", Apply);
        apply.Dock = DockStyle.Fill;
        apply.BackColor = Color.FromArgb(91, 45, 148);
        footer.Controls.Add(apply, 1, 0);
        outer.Controls.Add(footer, 0, 3);
        foreach (var list in new[] { screens, widgets }) {
            list.DrawMode = DrawMode.OwnerDrawFixed;
            list.ItemHeight = 26;
            list.DrawItem += (_, e) => { if (e.Index < 0) return; e.DrawBackground(); TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, e.Bounds, e.ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis); e.DrawFocusRectangle(); };
        }
        screens.SelectedIndexChanged += (_, _) => SelectScreen();
        widgets.SelectedIndexChanged += (_, _) => { properties.SelectedObject = Selected == null ? null : new WidgetProperties(Selected); preview.Selected = Selected; preview.Invalidate(); ShowSelection(); };
        preview.ResizedWidget += () => { Changed(); ShowSelection(); };
        preview.Picked += w => { widgets.SelectedItem = w; if (w == null) widgets.ClearSelected(); ShowSelection(); };
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.Z && ActiveControl is not TextBox) { UndoDelete(); e.SuppressKeyPress = true; } };
        FormClosing += (_, e) => { if (dirty && MessageBox.Show(this, "Сохранить изменения перед закрытием?", "Desktop Deck", MessageBoxButtons.YesNoCancel) is var answer) { if (answer == DialogResult.Cancel) e.Cancel = true; else if (answer == DialogResult.Yes) { SaveDraft(); if (dirty) e.Cancel = true; } } };
        ApplyTheme(this);
        ReloadLists();
        if (migratedDraft)
            Changed();
        RefreshConnection();
        previewTimer.Tick += (_, _) => { var state = runtime.LatestState; long minute = DateTime.Now.Ticks / TimeSpan.TicksPerMinute; if (!ReferenceEquals(state, lastPreviewState) || minute != lastPreviewMinute) { lastPreviewState = state; lastPreviewMinute = minute; preview.Invalidate(); } };
        previewTimer.Start();
    }
    readonly FlowLayoutPanel editor = new();
    readonly Button undoDelete = null!;
    readonly Stack<(string ScreenId, Widget Widget)> deleted = new();
    static Label Caption(string text) => new() { Text = text, AutoSize = true, MaximumSize = new Size(250, 0), ForeColor = Color.Silver, Padding = new Padding(0, 6, 0, 6) };
    void ConnectionSettings() {
        using var dialog = new Form { Text = "Подключение панели", Width = 560, Height = 740, StartPosition = FormStartPosition.CenterParent };
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(16) };
        dialog.Controls.Add(panel);
        var kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 450 };
        kind.Items.AddRange(new object[] { "Планшет по USB (ADB)", "Физический контроллер по COM / UART", "Планшет по Wi-Fi (TCP)" });
        kind.SelectedIndex = draft.Settings.ConnectionKind == "serial" ? 1 : draft.Settings.ConnectionKind == "wifi" ? 2 : 0;
        panel.Controls.Add(kind);
        panel.Controls.Add(Caption("Путь к adb.exe (из Android Platform Tools)"));
        var adb = new TextBox { Text = draft.Settings.AdbPath, Width = 490 };
        panel.Controls.Add(adb);
        panel.Controls.Add(Button("Найти adb.exe…", () => { using var file = new OpenFileDialog { Filter = "Android Debug Bridge|adb.exe", Title = "Выберите adb.exe" }; if (file.ShowDialog(dialog) == DialogResult.OK) adb.Text = file.FileName; }));
        panel.Controls.Add(Caption("ADB serial планшета (из команды adb devices)"));
        var serial = new TextBox { Text = draft.Settings.Serial, Width = 490 };
        panel.Controls.Add(serial);
        panel.Controls.Add(Caption("IP-адрес планшета в Wi-Fi сети (приложение на планшете должно быть запущено)"));
        var host = new TextBox { Text = draft.Settings.Host, Width = 490 };
        panel.Controls.Add(host);
        panel.Controls.Add(Caption("TCP-порт планшета"));
        var tcpPort = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = Math.Clamp(draft.Settings.TcpPort, 1, 65535), Width = 200 };
        panel.Controls.Add(tcpPort);
        panel.Controls.Add(Caption("COM-порт контроллера"));
        var port = new ComboBox { Width = 200, Text = draft.Settings.ComPort };
        port.Items.AddRange(System.IO.Ports.SerialPort.GetPortNames());
        panel.Controls.Add(port);
        panel.Controls.Add(Caption("Скорость UART"));
        var baud = new NumericUpDown { Minimum = 9600, Maximum = 2000000, Value = draft.Settings.BaudRate, Width = 200 };
        panel.Controls.Add(baud);
        panel.Controls.Add(Caption("Интервал обновления мониторинга, мс (100–5000)"));
        var telemetry = new NumericUpDown { Minimum = 100, Maximum = 5000, Increment = 100, Value = Math.Clamp(draft.Settings.TelemetryMilliseconds, 100, 5000), Width = 200 };
        panel.Controls.Add(telemetry);
        panel.Controls.Add(Caption("Интервал мониторинга в игровом режиме, мс (100–5000)"));
        var gameTelemetry = new NumericUpDown { Minimum = 100, Maximum = 5000, Increment = 100, Value = Math.Clamp(draft.Settings.GameTelemetryMilliseconds, 100, 5000), Width = 200 };
        panel.Controls.Add(gameTelemetry);
        var images = new CheckBox { Text = "Передавать иконки (не нужны для крутилок)", Checked = draft.Settings.TransmitAssets, AutoSize = true };
        panel.Controls.Add(images);
        void Toggle() {
            port.Enabled = baud.Enabled = kind.SelectedIndex == 1;
            host.Enabled = tcpPort.Enabled = kind.SelectedIndex == 2;
            adb.Enabled = serial.Enabled = kind.SelectedIndex == 0;
        }
        kind.SelectedIndexChanged += (_, _) => { images.Checked = kind.SelectedIndex != 1; Toggle(); };
        Toggle();
        panel.Controls.Add(Button("Готово — сохранить в черновик", () => Guard(() => { var settings = draft.Clone().Settings; settings.AdbPath = adb.Text.Trim(); settings.Serial = serial.Text.Trim(); settings.ConnectionKind = kind.SelectedIndex == 0 ? "usb_adb" : kind.SelectedIndex == 2 ? "wifi" : "serial"; settings.Host = host.Text.Trim(); settings.TcpPort = (int)tcpPort.Value; settings.ComPort = port.Text.Trim().ToUpperInvariant(); settings.BaudRate = (int)baud.Value; settings.TransmitAssets = images.Checked; settings.TelemetryMilliseconds = (int)telemetry.Value; settings.GameTelemetryMilliseconds = (int)gameTelemetry.Value; settings.Validate(); draft.Settings = settings; Changed(); dialog.Close(); })));
        panel.Controls.Add(Button("Дополнительные настройки…", () => ShowAdvanced(draft.Settings)));
        ApplyTheme(dialog);
        dialog.ShowDialog(this);
    }
    void ShowAdvanced(object value) {
        using var dialog = new Form { Text = "Дополнительные настройки", Width = 650, Height = 640, StartPosition = FormStartPosition.CenterParent };
        var grid = new PropertyGrid { Dock = DockStyle.Fill, SelectedObject = value, ToolbarVisible = false };
        grid.PropertyValueChanged += (_, _) => { Changed(); preview.Invalidate(); };
        dialog.Controls.Add(grid);
        ApplyTheme(dialog);
        dialog.ShowDialog(this);
        ShowSelection();
    }
    void ShowSelection() {
        editor.SuspendLayout();
        foreach (Control control in editor.Controls.Cast<Control>().ToArray())
            control.Dispose();
        editor.Controls.Clear();
        void Hint(string text) => editor.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(250, 0), Margin = new Padding(3, 7, 3, 10), ForeColor = Color.Silver });
        void Action(string text, Action action) {
            var b = Button(text, () => { action(); ShowSelection(); });
            b.Width = 250;
            editor.Controls.Add(b);
        }
        void TextField(string caption, string value, Action<string> save) {
            editor.Controls.Add(Caption(caption));
            var box = new TextBox { Text = value, Width = 250, MaxLength = 80, BackColor = Color.FromArgb(30, 30, 30), ForeColor = Color.White };
            box.TextChanged += (_, _) => { save(box.Text); Changed(); widgets.Refresh(); screens.Refresh(); preview.Invalidate(); };
            editor.Controls.Add(box);
        }
        void Number(string caption, int value, int maximum, Func<int, bool> save) {
            var row = new FlowLayoutPanel { AutoSize = true, Width = 250, WrapContents = false };
            row.Controls.Add(new Label { Text = caption, Width = 165, Height = 30, TextAlign = ContentAlignment.MiddleLeft });
            var input = new NumericUpDown { Minimum = 1, Maximum = Math.Max(maximum, value), Value = value, Width = 76, BackColor = Color.FromArgb(30, 30, 30), ForeColor = Color.White };
            int accepted = value;
            bool restoring = false;
            input.ValueChanged += (_, _) => { if (restoring) return; if (save((int)input.Value)) accepted = (int)input.Value; else { restoring = true; input.Value = accepted; restoring = false; } };
            row.Controls.Add(input);
            editor.Controls.Add(row);
        }
        if (Selected is Widget w && Screen is DeckScreen screen) {
            editor.Controls.Add(Caption(WidgetNames.Display(w.Type)));
            TextField("Название", w.Label, x => w.Label = x);
            NotesEditor.Add(editor, w, () => { Changed(); preview.Invalidate(); });
            Hint("Размер — в клетках сетки. Можно также тянуть за угол виджета.");
            Number("Ширина (клеток)", w.ColumnSpan, screen.Columns, x => ResizeTo(x, w.RowSpan));
            Number("Высота (клеток)", w.RowSpan, screen.Rows, y => ResizeTo(w.ColumnSpan, y));
            Number("Столбец слева", w.Column + 1, screen.Columns, x => MoveTo(x - 1, w.Row));
            Number("Строка сверху", w.Row + 1, screen.Rows, y => MoveTo(w.Column, y - 1));
            if (w.Type == "action_button") {
                var action = draft.Actions.FirstOrDefault(a => a.Id == w.ActionId);
                Hint("Запускает: " + (action?.Name ?? "ещё не выбрано"));
                Action("Выбрать приложение / ярлык…", () => ChooseApplicationFor(w));
                Action("Выбрать другое действие…", ChooseAction);
                Action("Сменить иконку…", ChooseIcon);
                var show = new CheckBox { Text = "Показывать название", Checked = w.ShowLabel, AutoSize = true };
                show.CheckedChanged += (_, _) => { bool old = w.ShowLabel; w.ShowLabel = show.Checked; try { WidgetRules.ValidateMinimum(screen, w); Changed(); preview.Invalidate(); } catch (InvalidDataException) { w.ShowLabel = old; show.Checked = old; result.Text = "Сначала увеличь размер кнопки"; } };
                editor.Controls.Add(show);
            }
            if (w.Type == "application_volume") {
                Hint("Приложение: " + w.Application);
                Action("Выбрать источник звука…", ChooseAudioApplication);
            }
            if (w.Type == "audio_mixer")
                Hint("Нажми на иконку, чтобы выключить звук. Тяни ползунок для громкости. Внизу — страницы приложений.");
            if (w.Type == "disk_usage")
                Hint("Локальные диски: свободное место и заполнение. Обновляются раз в 30 секунд. Для большого списка увеличь высоту виджета.");
            if (w.Type == "media_controls")
                Hint("Текущий плеер Windows. Три кнопки: назад, пауза / запуск, вперёд.");
            if (w.Type == "tablet_brightness")
                Hint("Меняет яркость только планшета. Работает и без USB.");
            Action("Цвет…", ChooseColor);
            Action("Создать копию", () => { clipboard = CloneWidget(w); PasteWidget(); });
            Action("Удалить виджет", DeleteWidget);
            Action("Дополнительные параметры…", () => ShowAdvanced(new WidgetProperties(w)));
        } else if (Screen is DeckScreen page) {
            editor.Controls.Add(Caption("НАСТРОЙКИ ЭКРАНА"));
            TextField("Название экрана", page.Name, x => page.Name = x);
            Hint("Нажми «Добавить виджет», затем выбери, что нужно. Удалённый виджет можно вернуть кнопкой слева.");
            Action("Плотность сетки…", () => ShowAdvanced(page));
            Action("Открывать этот экран первым", () => { draft.DefaultScreenId = page.Id; Changed(); });
            Action("Создать копию экрана", DuplicateScreen);
            if (draft.Screens.Count > 1)
                Action("Удалить экран…", () => { if (MessageBox.Show(this, "Удалить экран со всеми его виджетами?", "Desktop Deck", MessageBoxButtons.YesNo) == DialogResult.Yes) DeleteScreen(); });
            Action("Порядок: раньше", () => MoveScreen(-1));
            Action("Порядок: позже", () => MoveScreen(1));
            Action("Все действия…", EditActions);
        }
        editor.ResumeLayout();
    }
    bool ResizeTo(int width, int height) {
        if (Screen == null || Selected == null)
            return false;
        if (WidgetRules.TryResize(Screen, Selected, width, height)) {
            Changed();
            preview.Invalidate();
            return true;
        }
        result.Text = "Не помещается: рядом виджет или размер слишком мал";
        return false;
    }
    bool MoveTo(int column, int row) {
        if (Screen == null || Selected == null)
            return false;
        if (WidgetRules.TryMove(Screen, Selected, column, row)) {
            Changed();
            preview.Invalidate();
            return true;
        }
        result.Text = "Здесь занято или виджет выходит за край";
        return false;
    }
    void UndoDelete() => Guard(() => { if (!deleted.TryPeek(out var item)) return; var page = draft.Screens.FirstOrDefault(s => s.Id == item.ScreenId); if (page == null) return; WidgetRules.Place(page, item.Widget, item.Widget.Column, item.Widget.Row); deleted.Pop(); undoDelete.Enabled = deleted.Count > 0; ReloadLists(page.Id); widgets.SelectedItem = item.Widget; Changed(); result.Text = "Виджет возвращён. Сохрани на планшет."; });
    void ChooseApplicationFor(Widget widget) => Guard(() => { using var file = new OpenFileDialog { Title = "Выбери приложение или ярлык", Filter = "Ярлыки и приложения|*.lnk;*.exe;*.url;*.rdp", DereferenceLinks = false }; if (file.ShowDialog(this) != DialogResult.OK) return; var bytes = IconProcessor.ConvertFile(file.FileName); var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(); if (!draft.Icons.ContainsKey(hash) && draft.Icons.Count >= 64) throw new InvalidDataException("Лимит: 64 иконки"); var action = new DeckAction { Name = Path.GetFileNameWithoutExtension(file.FileName), Target = file.FileName }; if (action.Name.Length > 80) action.Name = action.Name[..80]; draft.Actions.Add(action); draft.Icons[hash] = Convert.ToBase64String(bytes); widget.ActionId = action.Id; widget.IconId = hash; widget.Label = action.Name; Changed(); widgets.Refresh(); preview.Invalidate(); });
    static FlowLayoutPanel Buttons(params (string Text, Action Action)[] actions) {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Margin = new Padding(0) };
        foreach (var a in actions)
            panel.Controls.Add(Button(a.Text, a.Action));
        return panel;
    }
    static Button Button(string text, Action action) {
        var b = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, Margin = new Padding(3), Padding = new Padding(4), BackColor = Color.FromArgb(36, 36, 36) };
        b.FlatAppearance.BorderColor = Color.FromArgb(65, 65, 65);
        b.Click += (_, _) => action();
        return b;
    }
    static void ApplyTheme(Control c) {
        c.ForeColor = Color.FromArgb(242, 242, 242);
        if (c is Form or Panel)
            c.BackColor = Color.FromArgb(19, 19, 19);
        if (c is ListBox list) {
            list.BackColor = Color.FromArgb(27, 27, 27);
            list.BorderStyle = BorderStyle.None;
        }
        if (c is ComboBox combo) {
            combo.BackColor = Color.FromArgb(27, 27, 27);
            combo.FlatStyle = FlatStyle.Flat;
        }
        if (c is TextBox or NumericUpDown)
            c.BackColor = Color.FromArgb(30, 30, 30);
        foreach (Control child in c.Controls)
            ApplyTheme(child);
        if (c is PropertyGrid p) {
            p.ViewBackColor = Color.FromArgb(27, 27, 27);
            p.ViewForeColor = Color.White;
            p.LineColor = Color.FromArgb(48, 48, 48);
            p.HelpBackColor = Color.FromArgb(24, 24, 24);
            p.HelpForeColor = Color.Silver;
            p.CategoryForeColor = Color.Silver;
        }
    }
    public void RefreshConnection() {
        status.Text = "DESKTOP DECK   /   " + runtime.Status;
        if (!dirty)
            result.Text = runtime.Status;
        preview.Invalidate();
    }
    void Changed() {
        dirty = true;
        result.Text = "Есть изменения — нажми «Сохранить на планшет»";
    }
    void ReloadLists(string? selectedId = null) {
        screens.Items.Clear();
        screens.Items.AddRange(draft.Screens.Cast<object>().ToArray());
        screens.SelectedItem = draft.Screens.FirstOrDefault(s => s.Id == selectedId) ?? draft.Screens.FirstOrDefault();
    }
    void SelectScreen() {
        widgets.Items.Clear();
        if (Screen != null)
            widgets.Items.AddRange(Screen.Widgets.Cast<object>().ToArray());
        preview.Screen = Screen;
        preview.Selected = null;
        properties.SelectedObject = Screen;
        preview.Invalidate();
        ShowSelection();
    }
    void AddScreen() {
        var s = new DeckScreen { Name = "Screen " + (draft.Screens.Count + 1) };
        draft.Screens.Add(s);
        Changed();
        ReloadLists(s.Id);
    }
    void DeleteScreen() {
        if (Screen == null || draft.Screens.Count == 1)
            return;
        draft.Screens.Remove(Screen);
        if (!draft.Screens.Any(s => s.Id == draft.DefaultScreenId))
            draft.DefaultScreenId = draft.Screens[0].Id;
        Changed();
        ReloadLists();
    }
    void DuplicateScreen() {
        if (Screen == null)
            return;
        var s = JsonSerializer.Deserialize<DeckScreen>(JsonSerializer.Serialize(Screen, DeckConfig.Json), DeckConfig.Json)!;
        s.Id = Guid.NewGuid().ToString("N");
        s.Name += " Copy";
        foreach (var w in s.Widgets)
            w.Id = Guid.NewGuid().ToString("N");
        draft.Screens.Add(s);
        Changed();
        ReloadLists(s.Id);
    }
    void MoveScreen(int delta) {
        if (Screen == null)
            return;
        int index = draft.Screens.IndexOf(Screen), target = index + delta;
        if (target < 0 || target >= draft.Screens.Count)
            return;
        var s = Screen;
        draft.Screens.RemoveAt(index);
        draft.Screens.Insert(target, s);
        Changed();
        ReloadLists(s.Id);
    }
    void AddWidget() {
        if (Screen == null)
            return;
        using var dialog = new Form { Text = "Что добавить на планшет?", Width = 620, Height = 600, StartPosition = FormStartPosition.CenterParent };
        var list = new ListBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 12), ItemHeight = 36 };
        string[] types = [NotesContract.Type, "tablet_brightness", "master_volume", "action_button", "system_monitor", "disk_usage", "media_controls", "microphone", "game_mode", "application_volume", "audio_mixer", "mute", "clock", "battery", "connection_status", "monitoring", "label", "cpu_monitor", "gpu_monitor", "ram_monitor"];
        list.Items.AddRange(types.Select(t => (object)new WidgetNames.Choice(t)).ToArray());
        list.SelectedIndex = 0;
        dialog.Controls.Add(list);
        var add = Button("+ Добавить выбранный виджет", () => Guard(() => { var w = WidgetRules.Create(((WidgetNames.Choice)list.SelectedItem!).Type, Screen); Place(w); dialog.Close(); }));
        add.Dock = DockStyle.Bottom;
        dialog.Controls.Add(add);
        list.DoubleClick += (_, _) => add.PerformClick();
        ApplyTheme(dialog);
        dialog.ShowDialog(this);
    }
    void Place(Widget w) {
        if (Screen == null)
            return;
        WidgetRules.Place(Screen, w, preview.LastColumn, preview.LastRow);
        widgets.Items.Add(w);
        widgets.SelectedItem = w;
        Changed();
        preview.Invalidate();
    }
    void DeleteWidget() {
        if (Screen == null || Selected == null)
            return;
        deleted.Push((Screen.Id, Selected));
        undoDelete.Enabled = true;
        Screen.Widgets.Remove(Selected);
        widgets.Items.Remove(Selected);
        preview.Selected = null;
        properties.SelectedObject = Screen;
        Changed();
        preview.Invalidate();
        ShowSelection();
    }
    static Widget CloneWidget(Widget w) {
        var copy = JsonSerializer.Deserialize<Widget>(JsonSerializer.Serialize(w, DeckConfig.Json), DeckConfig.Json)!;
        copy.Id = Guid.NewGuid().ToString("N");
        return copy;
    }
    void PasteWidget() => Guard(() => { if (clipboard != null) Place(CloneWidget(clipboard)); });
    void ChooseColor() {
        if (Selected == null)
            return;
        using var dialog = new ColorDialog();
        if (dialog.ShowDialog(this) == DialogResult.OK) {
            Selected.Accent = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            Changed();
            properties.Refresh();
            preview.Invalidate();
        }
    }
    void ChooseIcon() => Guard(() => {
        if (Selected == null)
            return;
        using var file = new OpenFileDialog { Filter = "Images / application icons|*.png;*.jpg;*.jpeg;*.ico;*.exe;*.lnk;*.url" };
        if (file.ShowDialog(this) != DialogResult.OK)
            return;
        var bytes = IconProcessor.ConvertFile(file.FileName);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        draft.Icons[hash] = Convert.ToBase64String(bytes);
        Selected.IconId = hash;
        Changed();
        properties.Refresh();
        preview.Invalidate();
    });
    void AddApplication() => Guard(() => {
        if (Screen == null)
            return;
        using var file = new OpenFileDialog { Title = "Выберите ярлык или приложение", Filter = "Ярлык / приложение|*.lnk;*.exe;*.url;*.rdp", CheckFileExists = true, DereferenceLinks = false };
        if (file.ShowDialog(this) != DialogResult.OK)
            return;
        var bytes = IconProcessor.ConvertFile(file.FileName);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        if (!draft.Icons.ContainsKey(hash) && draft.Icons.Count >= 64)
            throw new InvalidDataException("Не более 64 иконок в профиле.");
        var name = Path.GetFileNameWithoutExtension(file.FileName);
        if (name.Length > 80)
            name = name[..80];
        var action = new DeckAction { Name = name, Kind = "open", Target = file.FileName };
        var widget = WidgetRules.Create("action_button", Screen);
        widget.Label = name;
        widget.ActionId = action.Id;
        widget.IconId = hash;
        // Launch the original shortcut: its arguments and working directory stay intact.
        WidgetRules.Place(Screen, widget, preview.LastColumn, preview.LastRow);
        draft.Actions.Add(action);
        draft.Icons[hash] = Convert.ToBase64String(bytes);
        widgets.Items.Add(widget);
        widgets.SelectedItem = widget;
        Changed();
        preview.Invalidate();
    });
    void ChooseAction() {
        if (Selected == null)
            return;
        using var dialog = new Form { Text = "Выбрать действие", Width = 600, Height = 400, StartPosition = FormStartPosition.CenterParent };
        var list = new ListBox { Dock = DockStyle.Fill };
        list.Items.AddRange(draft.Actions.Cast<object>().ToArray());
        dialog.Controls.Add(list);
        var select = Button("Выбрать", () => { if (list.SelectedItem is DeckAction a) { Selected.ActionId = a.Id; Changed(); properties.Refresh(); dialog.Close(); } });
        select.Dock = DockStyle.Bottom;
        dialog.Controls.Add(select);
        ApplyTheme(dialog);
        dialog.ShowDialog(this);
    }
    void ChooseAudioApplication() => Guard(() => {
        if (Selected == null)
            return;
        using var sessions = new AudioSessions();
        using var dialog = new Form { Text = "Активные аудиосессии", Width = 500, Height = 400, StartPosition = FormStartPosition.CenterParent };
        var list = new ListBox { Dock = DockStyle.Fill };
        list.Items.AddRange(sessions.Snapshot().Select(s => s.Name).Cast<object>().ToArray());
        dialog.Controls.Add(list);
        var choose = Button("Выбрать", () => { if (list.SelectedItem is string name) { Selected.Application = name; Changed(); properties.Refresh(); dialog.Close(); } });
        choose.Dock = DockStyle.Bottom;
        dialog.Controls.Add(choose);
        ApplyTheme(dialog);
        dialog.ShowDialog(this);
    });
    void ChooseGpu() => Guard(() => {
        using var dialog = new Form { Text = "GPU для мониторинга", Width = 550, Height = 350, StartPosition = FormStartPosition.CenterParent };
        var list = new ListBox { Dock = DockStyle.Fill };
        list.Items.Add("Отключено");
        list.Items.AddRange(GpuMetrics.Adapters().Cast<object>().ToArray());
        dialog.Controls.Add(list);
        var choose = Button("Выбрать", () => { draft.Settings.GpuAdapterId = (list.SelectedItem as GpuMetrics.AdapterInfo)?.Id ?? ""; draft.Settings.GpuAdapterName = (list.SelectedItem as GpuMetrics.AdapterInfo)?.Name ?? ""; Changed(); properties.Refresh(); dialog.Close(); });
        choose.Dock = DockStyle.Bottom;
        dialog.Controls.Add(choose);
        ApplyTheme(dialog);
        dialog.ShowDialog(this);
    });
    void EditActions() {
        using var dialog = new Form { Text = "Desktop Deck — Actions (local Windows only)", Width = 850, Height = 600, StartPosition = FormStartPosition.CenterParent };
        var list = new ListBox { Dock = DockStyle.Left, Width = 280 };
        var grid = new PropertyGrid { Dock = DockStyle.Fill, ToolbarVisible = false };
        void Reload() {
            list.Items.Clear();
            list.Items.AddRange(draft.Actions.Cast<object>().ToArray());
        }
        var controls = Buttons(("+ Action", () => { var a = new DeckAction(); draft.Actions.Add(a); Reload(); list.SelectedItem = a; Changed(); }
        ), ("Delete", () => { if (list.SelectedItem is DeckAction a) { draft.Actions.Remove(a); Reload(); Changed(); } }
        ), ("Choose target…", () => { if (list.SelectedItem is DeckAction a) { using var file = new OpenFileDialog(); if (file.ShowDialog(dialog) == DialogResult.OK) { a.Target = file.FileName; grid.Refresh(); Changed(); } } }
        ));
        controls.Dock = DockStyle.Bottom;
        controls.Height = 60;
        dialog.Controls.Add(grid);
        dialog.Controls.Add(list);
        dialog.Controls.Add(controls);
        list.SelectedIndexChanged += (_, _) => grid.SelectedObject = list.SelectedItem;
        grid.PropertyValueChanged += (_, _) => { Changed(); list.Refresh(); };
        Reload();
        ApplyTheme(dialog);
        dialog.ShowDialog(this);
    }
    void Guard(Action action) {
        try {
            action();
        } catch (Exception e) { MessageBox.Show(this, e.Message, "Desktop Deck", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
    void Apply() => Guard(() => { var used = draft.Screens.SelectMany(s => s.Widgets).Select(w => w.IconId).ToHashSet(); foreach (var key in draft.Icons.Keys.ToArray()) if (!used.Contains(key)) draft.Icons.Remove(key); runtime.Apply(draft); File.Delete(runtime.Store.PathFor("draft.json")); draft = runtime.Config.Clone(); deleted.Clear(); undoDelete.Enabled = false; dirty = false; result.Text = "Сохранено · ожидается подтверждение планшета"; ReloadLists(Screen?.Id); });
    void SaveDraft() => Guard(() => { runtime.Store.Save(draft, true); dirty = false; result.Text = "Черновик сохранён, не применён"; });
    void Revert() {
        deleted.Clear();
        undoDelete.Enabled = false;
        draft = runtime.Config.Clone();
        File.Delete(runtime.Store.PathFor("draft.json"));
        dirty = false;
        result.Text = "Восстановлена применённая конфигурация";
        ReloadLists();
    }
    void Import() => Guard(() => { using var file = new OpenFileDialog { Filter = "Desktop Deck profile|*.json" }; if (file.ShowDialog(this) != DialogResult.OK) return; var imported = ConfigStore.Read(file.FileName); imported.Validate(); draft = imported; Changed(); ReloadLists(); });
    void Export() => Guard(() => { draft.Validate(); using var file = new SaveFileDialog { Filter = "Desktop Deck profile|*.json", FileName = "desktop-deck.json" }; if (file.ShowDialog(this) == DialogResult.OK) File.WriteAllText(file.FileName, JsonSerializer.Serialize(draft, DeckConfig.Json)); });
    void Reset() {
        if (MessageBox.Show(this, "Заменить черновик стандартными экранами?", "Desktop Deck", MessageBoxButtons.YesNo) == DialogResult.Yes) {
            draft = DeckConfig.Defaults();
            Changed();
            ReloadLists();
        }
    }
    protected override void Dispose(bool disposing) {
        if (disposing) {
            previewTimer.Dispose();
            properties.Dispose();
            library.Dispose();
        }
        base.Dispose(disposing);
    }
}
