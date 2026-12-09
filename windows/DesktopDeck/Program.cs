namespace DesktopDeck;

static class Program {
    [STAThread]
    static void Main(string[] args) {
        ApplicationConfiguration.Initialize();
        if (args.Contains("--export-default")) {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "default-config.json"), System.Text.Json.JsonSerializer.Serialize(DeckConfig.Defaults(), DeckConfig.Json));
            return;
        }
        using var single = new Mutex(true, "Local\\DesktopDeck_User_" + Environment.UserName, out bool first);
        if (!first) {
            try {
                using var request = EventWaitHandle.OpenExisting("Local\\DesktopDeck_" + Environment.UserName + (args.Contains("--quit") ? "_quit" : "_configure"));
                request.Set();
            } catch (WaitHandleCannotBeOpenedException) { }
            return;
        }
        if (args.Contains("--quit"))
            return;
        using var context = new DeckContext(ProfileLocation.Open(), args.Contains("--configure"), args.Contains("--game-mode"));
        Application.Run(context);
    }
}

sealed class DeckContext : ApplicationContext {
    readonly DeckRuntime runtime;
    readonly NotifyIcon tray;
    readonly Icon icon;
    readonly Control dispatcher = new();
    readonly ToolStripMenuItem status = new("Ожидание USB");
    readonly ToolStripMenuItem game = new("Игровой режим") { CheckOnClick = false };
    readonly ToolStripMenuItem monitoring = new("Мониторинг") { CheckOnClick = false };
    Configurator? editor;
    bool exiting;
    readonly EventWaitHandle configureRequest = new(false, EventResetMode.AutoReset, "Local\\DesktopDeck_" + Environment.UserName + "_configure");
    readonly EventWaitHandle quitRequest = new(false, EventResetMode.AutoReset, "Local\\DesktopDeck_" + Environment.UserName + "_quit");
    readonly RegisteredWaitHandle configureWait, quitWait;
    public DeckContext(ConfigStore store, bool configure, bool gameMode = false) {
        _ = dispatcher.Handle;
        configureWait = ThreadPool.RegisterWaitForSingleObject(configureRequest, (_, _) => { if (!exiting) dispatcher.BeginInvoke(OpenEditor); }, null, -1, false);
        quitWait = ThreadPool.RegisterWaitForSingleObject(quitRequest, (_, _) => { if (!exiting) dispatcher.BeginInvoke(ExitThread); }, null, -1, false);
        runtime = new DeckRuntime(store) { GameMode = gameMode };
        var menu = new ContextMenuStrip();
        status.Enabled = false;
        menu.Items.Add(status);
        menu.Items.Add("Configure / Settings", null, (_, _) => OpenEditor());
        menu.Items.Add("Переподключить планшет", null, (_, _) => runtime.Reconnect());
        menu.Items.Add(game);
        menu.Items.Add(monitoring);
        game.Click += (_, _) => { runtime.GameMode = !runtime.GameMode; RefreshStatus(); };
        monitoring.Click += (_, _) => { runtime.Monitoring = !runtime.Monitoring; RefreshStatus(); };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Выход", null, (_, _) => ExitThread());
        icon = CreateIcon();
        tray = new NotifyIcon { Icon = icon, Text = "Desktop Deck", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => OpenEditor();
        runtime.Changed += OnChanged;
        RefreshStatus();
        if (configure)
            OpenEditor();
    }
    void OnChanged() {
        if (!exiting && dispatcher.IsHandleCreated)
            try {
                dispatcher.BeginInvoke(RefreshStatus);
            } catch (InvalidOperationException) { }
    }
    void RefreshStatus() {
        status.Text = runtime.Status;
        game.Checked = runtime.GameMode;
        monitoring.Checked = runtime.Monitoring;
        editor?.RefreshConnection();
    }
    void OpenEditor() {
        if (editor == null || editor.IsDisposed) {
            editor = new Configurator(runtime) { Icon = icon };
            editor.FormClosed += (_, _) => { editor.Dispose(); editor = null; };
        }
        editor.Show();
        editor.WindowState = FormWindowState.Normal;
        ShowWindow(editor.Handle, 5);
        editor.Activate();
    }
    static Icon CreateIcon() {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap)) {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(Color.FromArgb(192, 132, 252), 2);
            for (int row = 0; row < 2; row++)
            for (int col = 0; col < 2; col++)
                graphics.DrawRectangle(pen, 3 + col * 15, 3 + row * 15, 10, 10);
        }
        var handle = bitmap.GetHicon();
        try {
            using var native = Icon.FromHandle(handle);
            return (Icon)native.Clone();
        } finally { DestroyIcon(handle); }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
    protected override void ExitThreadCore() {
        exiting = true;
        configureWait.Unregister(null);
        quitWait.Unregister(null);
        configureRequest.Dispose();
        quitRequest.Dispose();
        runtime.Changed -= OnChanged;
        editor?.Dispose();
        tray.Visible = false;
        tray.Dispose();
        icon.Dispose();
        runtime.Dispose();
        dispatcher.Dispose();
        base.ExitThreadCore();
    }
}
