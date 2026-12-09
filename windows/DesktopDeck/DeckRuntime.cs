using System.Diagnostics;
using System.Net.Sockets;
using System.Text.Json;

namespace DesktopDeck;

public sealed class DeckRuntime : IDisposable {
    readonly CancellationTokenSource shutdown = new();
    CancellationTokenSource? connection;
    readonly ConfigStore store;
    readonly Task runner;
    readonly SystemMetrics metrics = new();
    readonly DiskMetrics disks = new();
    readonly NowPlaying nowPlaying = new();
    readonly GpuMetrics gpuMetrics = new();
    readonly AssetCatalog assets = new();
    readonly AudioSessions audioSessions;
    readonly CoreAudio.Monitor audioEndpoints = new();
    readonly Dictionary<string, object> completed = new();
    readonly Queue<string> completedOrder = new();
    DeckConfig config;
    Dictionary<string, object?> latestState = [];
    int connectedFlag;
    long controlRevision;
    long lastSliderLog;
    string lastAudioDiagnostic = "";
    int diagnosticsRequested = 1;
    public void CollectTabletLogs() => Interlocked.Exchange(ref diagnosticsRequested, 1);
    volatile string activeScreen;
    volatile bool visible = true;
    int disposed;
    public bool GameMode {
        get; set;
    }
    public bool Monitoring { get; set; } = true;
    public string Status { get; private set; } = "Ожидание USB";
    public event Action? Changed;
    public event Action<string, bool, string>? CommandCompleted;
    public DeckConfig Config => Volatile.Read(ref config);
    public IReadOnlyDictionary<string, object?> LatestState => Volatile.Read(ref latestState);
    public bool IsConnected => Volatile.Read(ref connectedFlag) != 0;
    public ConfigStore Store => store;
    public string? Asset(string id) => assets.TryGet(id, out var value) ? value : null;
    public DeckRuntime(ConfigStore store) {
        audioSessions = new AudioSessions(assets);
        DiagnosticLog.Write("application.start", "0.5.0");
        this.store = store;
        config = store.Load();
        config.MigrateCompactWidgets();
        activeScreen = config.DefaultScreenId;
        store.Save(config);
        runner = Task.Run(RunAsync);
    }
    void SetStatus(string status) {
        DiagnosticLog.Write("connection", status.StartsWith("Ожидание USB") ? "waiting" : "status changed");
        Status = status + (store.LoadWarning.Length > 0 ? " · " + store.LoadWarning : "");
        try {
            File.WriteAllText(store.PathFor("connection-status.txt"), DateTimeOffset.Now.ToString("O") + " " + Status);
        } catch (IOException) { }
        Changed?.Invoke();
    }
    public void Apply(DeckConfig draft) {
        var previous = Config;
        var copy = draft.Clone();
        copy.Revision = Math.Max(Config.Revision + 1, copy.Revision + 1);
        copy.Validate();
        store.Save(copy);
        if (copy.Settings.AutoStart != previous.Settings.AutoStart) {
            try {
                using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                if (copy.Settings.AutoStart)
                    key.SetValue("DesktopDeck", "\"" + Environment.ProcessPath + "\"");
                else
                    key.DeleteValue("DesktopDeck", false);
            } catch { store.Save(previous); throw; }
        }
        DiagnosticLog.Write("config.saved", "revision " + copy.Revision);
        Volatile.Write(ref config, copy);
        SetStatus("Сохранено; ожидается синхронизация");
        if (!copy.Screens.Any(s => s.Id == activeScreen))
            activeScreen = copy.DefaultScreenId;
        // Existing session notices revision change on its next heartbeat.
        if (copy.Settings.Serial != previous.Settings.Serial || copy.Settings.AdbPath != previous.Settings.AdbPath || copy.Settings.ConnectionKind != previous.Settings.ConnectionKind || copy.Settings.Host != previous.Settings.Host || copy.Settings.TcpPort != previous.Settings.TcpPort || copy.Settings.ComPort != previous.Settings.ComPort || copy.Settings.BaudRate != previous.Settings.BaudRate || copy.Settings.TransmitAssets != previous.Settings.TransmitAssets)
            Reconnect();
    }
    public void Reconnect() {
        connection?.Cancel();
    }
    async Task RunAsync() {
        while (!shutdown.IsCancellationRequested) {
            var settings = Config.Settings;
            using var session = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
            connection = session;
            try {
                SetStatus(settings.ConnectionKind == "serial" ? "Подключение " + settings.ComPort : settings.ConnectionKind == "wifi" ? "Подключение " + settings.Host : "Подключение " + settings.Serial);
                await using var transport = await DeckTransport.Open(settings, session.Token);
                var wire = new Ndjson(transport.Stream);
                PeerCapabilities peer = new(!transport.IsSerial, !transport.IsSerial, !transport.IsSerial, transport.IsSerial ? 8192 : Ndjson.MaxBytes);
                var hello = Guid.NewGuid().ToString("N");
                await wire.WriteAsync(new {
                    v = 1,
                    type = "hello",
                    id = hello,
                    protocol = 1,
                    capabilities = new {
                        modules = true,
                        assets = true,
                        layout = true,
                        maxFrameBytes = Ndjson.MaxBytes
                    }
                }, session.Token);
                var cachedIcons = new HashSet<string>();
                using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(session.Token)) {
                    deadline.CancelAfter(10000);
                    using var abortHandshake = deadline.Token.Register(() => session.Cancel());
                    using var ack = await wire.ReadAsync(deadline.Token);
                    if (ack.RootElement.GetProperty("type").GetString() != "hello_ack" || ack.RootElement.GetProperty("id").GetString() != hello)
                        throw new IOException("Handshake mismatch");
                    peer = PeerCapabilities.Read(ack.RootElement, transport.IsSerial);
                    peer = peer with {
                        Assets = peer.Assets && settings.TransmitAssets
                    };
                    wire.FrameLimit = peer.MaxFrameBytes;
                    if (ack.RootElement.TryGetProperty("icons", out var icons))
                    foreach (var icon in icons.EnumerateArray())
                    if (icon.GetString() is string hash)
                        cachedIcons.Add(hash);
                }
                audioSessions.IncludeIcons = peer.Assets;
                var assetSender = new AssetSender(cachedIcons);
                SetStatus((transport.IsSerial ? "UART" : settings.ConnectionKind == "wifi" ? "Wi-Fi" : "USB") + " Connected; синхронизация…");
                CollectTabletLogs();
                Volatile.Write(ref connectedFlag, 1);
                long sentRevision = 0;
                string resolvedGpuId = "";
                var commandSession = new CommandSession(hello);
                long lastReceive = Environment.TickCount64;
                using var watchdog = new System.Threading.Timer(_ => { try { if (Environment.TickCount64 - Interlocked.Read(ref lastReceive) > 15000) session.Cancel(); } catch (ObjectDisposedException) { } }, null, 15000, 2000);
                var receive = Task.Run(async () => {
                    while (!session.IsCancellationRequested) {
                        using var frame = await wire.ReadAsync(session.Token);
                        Interlocked.Exchange(ref lastReceive, Environment.TickCount64);
                        var root = frame.RootElement;
                        string type = root.GetProperty("type").GetString()!;
                        string id = root.GetProperty("id").GetString()!;
                        switch (type) {
                            case "config_ack":
                                if (root.GetProperty("revision").GetInt64() == Config.Revision && root.GetProperty("ok").GetBoolean())
                                    SetStatus((transport.IsSerial ? "UART" : settings.ConnectionKind == "wifi" ? "Wi-Fi" : "USB") + " Connected · конфигурация синхронизирована");
                                else
                                    SetStatus("Ошибка применения конфигурации: " + root.ToString());
                                break;
                            case "active_screen":
                                var screen = root.GetProperty("screenId").GetString();
                                if (Config.Screens.Any(s => s.Id == screen))
                                    activeScreen = screen!;
                                visible = !root.TryGetProperty("visible", out var vis) || vis.GetBoolean();
                                DiagnosticLog.Write("screen.active", activeScreen + " visible=" + visible);
                                break;
                            case "command":
                                await Command(root, wire, commandSession, session.Token);
                                break;
                            case "diagnostics":
                                var log = root.GetProperty("text").GetString() ?? "";
                                if (log.Length > 18000)
                                    throw new InvalidDataException("Diagnostic log too large");
                                DiagnosticLog.SaveTablet(log);
                                break;
                            case "pong":
                                break;
                            case "icon_ack":
                                if (!root.GetProperty("ok").GetBoolean())
                                    throw new IOException("Tablet rejected icon");
                                break;
                            default:
                                throw new InvalidDataException("Unknown message " + type);
                        }
                    }
                }, session.Token);
                int sendingMedia = 0;
                void PlaybackChanged(bool playing) {
                    if (session.IsCancellationRequested || !visible)
                        return;
                    var widgets = Config.Screens.FirstOrDefault(s => s.Id == activeScreen)?.Widgets;
                    if (widgets == null || !widgets.Any(w => w.Type == "media_controls"))
                        return;
                    var updated = new Dictionary<string, object?>(LatestState) { ["mediaPlaying"] = playing };
                    Interlocked.Increment(ref controlRevision);
                    Volatile.Write(ref latestState, updated);
                    Changed?.Invoke();
                    if (Interlocked.Exchange(ref sendingMedia, 1) != 0)
                        return;
                    _ = Task.Run(async () => {
                        try {
                            await wire.WriteAsync(new {
                                v = 1,
                                type = "state",
                                id = Guid.NewGuid().ToString("N"),
                                controlRevision = Interlocked.Read(ref controlRevision),
                                validForSeconds = (int)Math.Ceiling(Config.Settings.GameTelemetryMilliseconds / 1000.0) + 10,
                                values = LatestState
                            }, session.Token);
                        } catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException) { } finally { Volatile.Write(ref sendingMedia, 0); }
                    });
                }
                nowPlaying.PlaybackChanged += PlaybackChanged;
                try {
                    long nextTelemetry = 0, nextPing = 0;
                    while (!session.IsCancellationRequested) {
                        if (receive.IsCompleted)
                            await receive;
                        if (Environment.TickCount64 - Interlocked.Read(ref lastReceive) > 15000)
                            throw new IOException("Heartbeat timeout");
                        var current = Config;
                        if (sentRevision != current.Revision) {
                            try {
                                var adapters = GpuMetrics.Adapters();
                                resolvedGpuId = adapters.FirstOrDefault(a => a.Id == current.Settings.GpuAdapterId)?.Id ?? (current.Settings.GpuAdapterName.Length > 0 ? adapters.FirstOrDefault(a => a.Name == current.Settings.GpuAdapterName)?.Id : "") ?? "";
                            } catch { resolvedGpuId = ""; }
                            await assetSender.Synchronize(wire, current, assets, [], peer, session.Token);
                            if (peer.Layout)
                                await wire.WriteAsync(new {
                                    v = 1,
                                    type = "config",
                                    id = "config_" + current.Revision,
                                    packetClass = "modules",
                                    config = current.Tablet(peer.Assets)
                                }, session.Token);
                            else
                            foreach (var packet in ModuleProtocol.Configuration(current, peer.MaxFrameBytes))
                                await wire.WriteAsync(packet, session.Token);
                            sentRevision = current.Revision;
                        }
                        if (Environment.TickCount64 >= nextTelemetry) {
                            long stateControlRevision = Interlocked.Read(ref controlRevision);
                            var widgets = current.Screens.FirstOrDefault(s => s.Id == activeScreen)?.Widgets ?? [];
                            bool sample = visible && Monitoring && !(GameMode && current.Settings.GameDisableTelemetry);
                            var values = metrics.Sample(sample && widgets.Any(w => (w.Type is "cpu_monitor" or "system_monitor") && w.ShowUsage), sample && widgets.Any(w => w.Type is "ram_monitor" or "system_monitor"), sample && widgets.Any(w => (w.Type is "cpu_monitor" or "system_monitor") && w.ShowFrequency), current.Settings.CpuUseUtility);
                            if (sample && (!GameMode || current.Settings.GameGpuMonitoring) && widgets.Any(w => (w.Type is "gpu_monitor" or "system_monitor") && w.ShowUsage) && resolvedGpuId.Length > 0) {
                                try {
                                    values["gpu"] = gpuMetrics.Sample(resolvedGpuId);
                                } catch { gpuMetrics.Dispose(); }
                            } else
                                gpuMetrics.Dispose();
                            values["gameMode"] = GameMode;
                            values["monitoring"] = Monitoring;
                            bool needsMaster = visible && widgets.Any(w => w.Type is "master_volume" or "mute" or "audio_mixer"), needsMic = visible && widgets.Any(w => w.Type == "microphone");
                            audioEndpoints.Retain(needsMaster, needsMic);
                            if (visible && widgets.Any(w => w.Type is "master_volume" or "mute" or "audio_mixer")) {
                                try {
                                    var a = audioEndpoints.Read();
                                    values["volume"] = a?.Volume * 100;
                                    values["muted"] = a?.Muted;
                                } catch { values["volume"] = null; values["muted"] = null; }
                            }
                            if (visible && widgets.Any(w => w.Type == "microphone")) {
                                try {
                                    values["micMuted"] = audioEndpoints.Read(true)?.Muted;
                                } catch { values["micMuted"] = null; }
                            }
                            if (visible && widgets.Any(w => w.Type is "application_volume" or "audio_mixer")) {
                                try {
                                    var list = audioSessions.Snapshot();
                                    values["sessions"] = list;
                                    var diagnostic = $"screen={activeScreen} count={list.Count} enumerated={audioSessions.EnumeratedCount} skipped={audioSessions.SkippedCount} error={audioSessions.LastFailure}";
                                    if (diagnostic != lastAudioDiagnostic) {
                                        lastAudioDiagnostic = diagnostic;
                                        DiagnosticLog.Write("audio.sessions", diagnostic);
                                    }
                                } catch (Exception e) { values["sessions"] = Array.Empty<object>(); var diagnostic = e.GetType().Name + " 0x" + e.HResult.ToString("X8") + " " + e.Message; if (diagnostic != lastAudioDiagnostic) { lastAudioDiagnostic = diagnostic; DiagnosticLog.Write("audio.sessions.error", diagnostic); } }
                            } else
                                audioSessions.Suspend();
                            if (sample && widgets.Any(w => w.Type == "disk_usage"))
                                values["disks"] = disks.Sample();
                            if (visible && widgets.Any(w => w.Type == "media_controls"))
                                await nowPlaying.ReadAsync(values);
                            var sessionIcons = values.GetValueOrDefault("sessions") is IEnumerable<AudioSessions.SessionInfo> sessionsWithIcons ? sessionsWithIcons.Select(s => s.IconId) : [];
                            await assetSender.Synchronize(wire, current, assets, sessionIcons, peer, session.Token);
                            if (!peer.Assets && values.GetValueOrDefault("sessions") is IEnumerable<AudioSessions.SessionInfo> logicalSessions)
                                values["sessions"] = logicalSessions.Select(s => new AudioSessions.SessionInfo(s.Name, s.Volume, s.Muted)).ToList();
                            Volatile.Write(ref latestState, values);
                            await wire.WriteAsync(new {
                                v = 1,
                                type = "state",
                                id = Guid.NewGuid().ToString("N"),
                                controlRevision = stateControlRevision,
                                validForSeconds = (int)Math.Ceiling((GameMode ? current.Settings.GameTelemetryMilliseconds : current.Settings.TelemetryMilliseconds) / 1000.0) + 10,
                                values
                            }, session.Token);
                            nextTelemetry = Environment.TickCount64 + (GameMode ? current.Settings.GameTelemetryMilliseconds : current.Settings.TelemetryMilliseconds);
                        }
                        if (peer.Diagnostics && Interlocked.Exchange(ref diagnosticsRequested, 0) != 0)
                            await wire.WriteAsync(new {
                                v = 1,
                                type = "diagnostics_request",
                                id = Guid.NewGuid().ToString("N")
                            }, session.Token);
                        if (Environment.TickCount64 >= nextPing) {
                            await wire.WriteAsync(new {
                                v = 1,
                                type = "ping",
                                id = Guid.NewGuid().ToString("N")
                            }, session.Token);
                            nextPing = Environment.TickCount64 + 2000;
                        }
                        await Task.Delay((int)Math.Clamp(Math.Min(nextTelemetry, nextPing) - Environment.TickCount64, 10, 2000), session.Token);
                    }
                } finally { nowPlaying.PlaybackChanged -= PlaybackChanged; session.Cancel(); try { await receive; } catch { } }
            } catch (Exception e) when (!shutdown.IsCancellationRequested) { DiagnosticLog.Write("transport.error", e.GetType().Name + " " + e.HResult); SetStatus("Ожидание USB · " + e.Message); } catch (Exception) when (shutdown.IsCancellationRequested) { } finally {
                connection = null;
                Volatile.Write(ref connectedFlag, 0);
                Volatile.Write(ref latestState, []);
                audioSessions.Suspend();
                audioEndpoints.Retain(false, false);
                gpuMetrics.Dispose();
                metrics.Dispose();

            }
            try {
                await Task.Delay(5000, shutdown.Token);
            } catch (OperationCanceledException) { }
        }
    }
    async Task Command(JsonElement root, Ndjson wire, CommandSession commandSession, CancellationToken token) {
        string id = root.GetProperty("id").GetString()!;
        if (root.GetProperty("session").GetString() != commandSession.Id)
            throw new InvalidDataException("Old command session");
        if (completed.TryGetValue(id, out var existing)) {
            await wire.WriteAsync(existing, token);
            return;
        }
        var started = Stopwatch.GetTimestamp();
        bool ok = false;
        string error = "", commandType = "";
        var ackState = new Dictionary<string, object?>();
        try {
            if (!Guid.TryParseExact(id, "N", out _))
                throw new InvalidDataException("Command requires UUID");
            commandSession.Accept(root.GetProperty("sequence").GetInt64());
            var current = Config;
            if (root.GetProperty("revision").GetInt64() != current.Revision)
                throw new InvalidDataException("Stale configuration");
            string widgetId = (root.TryGetProperty("widgetId", out var widgetKey) ? widgetKey : root.GetProperty("moduleId")).GetString()!;
            var widget = current.Screens.FirstOrDefault(s => s.Id == activeScreen)?.Widgets.SingleOrDefault(w => w.Id == widgetId) ?? throw new InvalidDataException("Unknown active widget");
            commandType = widget.Type;
            switch (widget.Type) {
                case "media_controls":
                    var playing = await nowPlaying.ControlAsync(root.GetProperty("application").GetString() ?? "");
                    await nowPlaying.ReadAsync(ackState);
                    if (playing.HasValue)
                        ackState["mediaPlaying"] = playing.Value;
                    break;
                case "action_button":
                    ActionEngine.Execute(current.Actions.Single(a => a.Id == widget.ActionId));
                    break;
                case "master_volume":
                    double value = root.GetProperty("value").GetDouble();
                    if (!double.IsFinite(value) || value is < 0 or > 100)
                        throw new InvalidDataException("Invalid volume");
                    CoreAudio.Set((float)value / 100);
                    var playback = audioEndpoints.ReadFresh();
                    ackState["volume"] = playback?.Volume * 100;
                    ackState["muted"] = playback?.Muted;
                    break;
                case "application_volume":
                case "audio_mixer":
                    double sessionVolume = root.GetProperty("value").GetDouble();
                    if (!double.IsFinite(sessionVolume) || sessionVolume is < 0 or > 100)
                        throw new InvalidDataException("Invalid session volume");
                    var name = widget.Type == "application_volume" ? widget.Application : root.GetProperty("application").GetString()!;
                    var operation = root.TryGetProperty("operation", out var operationValue) ? operationValue.GetString() : "set_volume";
                    if (operation is not ("set_volume" or "toggle_mute"))
                        throw new InvalidDataException("Invalid mixer operation");
                    if (widget.Type == "audio_mixer" && name == "__master__") {
                        if (operation == "toggle_mute")
                            CoreAudio.Set(muted: !(CoreAudio.Read()?.Muted ?? throw new IOException("No audio endpoint")));
                        else
                            CoreAudio.Set((float)sessionVolume / 100);
                        var master = audioEndpoints.ReadFresh();
                        ackState["volume"] = master?.Volume * 100;
                        ackState["muted"] = master?.Muted;
                        break;
                    }
                    var selectedSession = audioSessions.Snapshot().FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidDataException("Session unavailable");
                    if (operation == "toggle_mute")
                        audioSessions.SetMuted(name, !selectedSession.Muted);
                    else
                        audioSessions.Set(name, (float)sessionVolume);
                    var app = audioSessions.Snapshot().FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    ackState["application"] = name;
                    ackState["applicationVolume"] = app?.Volume;
                    ackState["applicationMuted"] = app?.Muted;
                    break;
                case "mute":
                    CoreAudio.Set(muted: !(CoreAudio.Read()?.Muted ?? throw new IOException("No audio endpoint")));
                    var muted = audioEndpoints.ReadFresh();
                    ackState["volume"] = muted?.Volume * 100;
                    ackState["muted"] = muted?.Muted;
                    break;
                case "microphone":
                    CoreAudio.Set(muted: !(CoreAudio.Read(true)?.Muted ?? throw new IOException("No microphone")), microphone: true);
                    ackState["micMuted"] = audioEndpoints.ReadFresh(true)?.Muted;
                    break;
                case "game_mode":
                    GameMode = !GameMode;
                    ackState["gameMode"] = GameMode;
                    Changed?.Invoke();
                    break;
                case "monitoring":
                    Monitoring = !Monitoring;
                    ackState["monitoring"] = Monitoring;
                    Changed?.Invoke();
                    break;
                default:
                    throw new InvalidDataException("Widget has no Windows action");
            }
            ok = true;
        } catch (Exception e) { error = e.Message; DiagnosticLog.Write("command.error", e.GetType().Name); }
        long revision = ok && ackState.Count > 0 ? Interlocked.Increment(ref controlRevision) : Interlocked.Read(ref controlRevision);
        if (ok && ackState.Count > 0) {
            var updated = new Dictionary<string, object?>(LatestState);
            foreach (var entry in ackState)
                updated[entry.Key] = entry.Value;
            Volatile.Write(ref latestState, updated);
            Changed?.Invoke();
        }
        object ack = new {
            v = 1,
            type = "command_ack",
            id,
            ok,
            error,
            controlRevision = revision,
            state = ackState
        };
        completed[id] = ack;
        completedOrder.Enqueue(id);
        while (completedOrder.Count > 4096)
            completed.Remove(completedOrder.Dequeue());
        await wire.WriteAsync(ack, token);
        if (!ok || commandType is not ("master_volume" or "application_volume" or "audio_mixer") || Environment.TickCount64 - lastSliderLog >= 1000) {
            lastSliderLog = Environment.TickCount64;
            DiagnosticLog.Write("command.completed", (ok ? "ok " : "failed ") + Math.Round(Stopwatch.GetElapsedTime(started).TotalMilliseconds) + "ms " + (root.TryGetProperty("widgetId", out var loggedWidget) ? loggedWidget.GetString() : ""));
        }
        CommandCompleted?.Invoke(root.TryGetProperty("widgetId", out var widgetProperty) ? widgetProperty.GetString() ?? "" : "", ok, error);
    }
    public void Dispose() {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        shutdown.Cancel();
        connection?.Cancel();
        runner.GetAwaiter().GetResult();
        nowPlaying.Dispose();
        audioSessions.Dispose();
        audioEndpoints.Dispose();
        gpuMetrics.Dispose();
        metrics.Dispose();
        SetStatus("Остановлено");
        shutdown.Dispose();
    }
}

public sealed class CommandSession(string id) {
    public string Id { get; } = id;
    long last;
    public void Accept(long sequence) {
        if (sequence <= last)
            throw new InvalidDataException("Repeated/out-of-order command");
        last = sequence;
    }
}
