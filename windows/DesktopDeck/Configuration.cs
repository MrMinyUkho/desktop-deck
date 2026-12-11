using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DesktopDeck;

public sealed class DeckConfig {
    public int SchemaVersion { get; set; } = 1;
    public long Revision { get; set; } = 1;
    public string DefaultScreenId { get; set; } = "home";
    public DeckSettings Settings { get; set; } = new();
    public List<DeckScreen> Screens { get; set; } = [];
    public List<DeckAction> Actions { get; set; } = [];
    public Dictionary<string, string> Icons { get; set; } = [];
    public DeckConfig Clone() => JsonSerializer.Deserialize<DeckConfig>(JsonSerializer.Serialize(this, Json), Json)!;
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 16 };
    public object Tablet(bool includeAssets = true) {
        var screens = Screens;
        if (!includeAssets) {
            screens = Clone().Screens;
            foreach (var widget in screens.SelectMany(s => s.Widgets))
                widget.IconId = "";
        }
        return new {
            schemaVersion = SchemaVersion,
            revision = Revision,
            defaultScreenId = DefaultScreenId,
            keepScreenOn = Settings.KeepScreenOn,
            screens
        };
    }
    public void Validate() {
        if (SchemaVersion != 1 || Revision < 1 || Screens.Count is < 1 or > 64)
            throw new InvalidDataException("Неверная версия или количество экранов (1–64).");
        Settings.Validate();
        if (Icons.Count > 64)
            throw new InvalidDataException("Максимум 64 иконки в профиле.");
        foreach (var icon in Icons) {
            byte[] data;
            try {
                data = Convert.FromBase64String(icon.Value);
            } catch (FormatException) { throw new InvalidDataException("Повреждённая иконка."); }
            if (data.Length > 24576 || data.Length < 33 || !data.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) || Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).ToLowerInvariant() != icon.Key)
                throw new InvalidDataException("Неверный хеш/размер/формат иконки.");
            uint width = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(16, 4)), height = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(20, 4));
            if (width is < 1 or > 128 || height is < 1 or > 128)
                throw new InvalidDataException("Размер иконки должен быть не более 128×128.");
        }
        var screenIds = new HashSet<string>();
        var widgetIds = new HashSet<string>();
        var actionIds = new HashSet<string>();
        foreach (var action in Actions) {
            Id(action.Id);
            if (!actionIds.Add(action.Id))
                throw new InvalidDataException("Повтор ID действия.");
            action.Validate();
        }
        foreach (var screen in Screens) {
            Id(screen.Id);
            if (!screenIds.Add(screen.Id) || screen.Name.Length is < 1 or > 80 || screen.Columns is < 1 or > 24 || screen.Rows is < 1 or > 16 || screen.Widgets.Count > 128)
                throw new InvalidDataException("Неверные параметры экрана.");
            var occupied = new bool[screen.Columns, screen.Rows];
            foreach (var w in screen.Widgets) {
                Id(w.Id);
                ChecklistRules.Validate(w);
                if (!widgetIds.Add(w.Id) || !Widget.Types.Contains(w.Type) || w.Label.Length > 80 || !Regex.IsMatch(w.Accent, "^#[0-9a-fA-F]{6}$"))
                    throw new InvalidDataException("Неверный виджет/ID/цвет.");
                if (w.Column < 0 || w.Row < 0 || w.ColumnSpan < 1 || w.RowSpan < 1 || w.ColumnSpan > screen.Columns || w.RowSpan > screen.Rows || w.Column > screen.Columns - w.ColumnSpan || w.Row > screen.Rows - w.RowSpan)
                    throw new InvalidDataException($"Виджет {w.Label} выходит за сетку.");
                if (w.Type != "system_monitor" && w.Type.EndsWith("_monitor") && (w.ColumnSpan < 2 || w.RowSpan < 2))
                    throw new InvalidDataException("Монитор требует минимум 2×2 ячейки.");
                WidgetRules.ValidateMinimum(screen, w);
                if (w.ActionId.Length > 0 && !actionIds.Contains(w.ActionId))
                    throw new InvalidDataException("Неизвестное действие: " + w.ActionId);
                if (w.IconId.Length > 0 && !Icons.ContainsKey(w.IconId))
                    throw new InvalidDataException("Отсутствует иконка: " + w.IconId);
                for (int x = w.Column; x < w.Column + w.ColumnSpan; x++)
                for (int y = w.Row; y < w.Row + w.RowSpan; y++) {
                    if (occupied[x, y])
                        throw new InvalidDataException("Пересечение виджетов: " + w.Label);
                    occupied[x, y] = true;
                }
            }
        }
        if (!screenIds.Contains(DefaultScreenId))
            throw new InvalidDataException("Нет экрана по умолчанию.");
        if (JsonSerializer.SerializeToUtf8Bytes(Tablet(), Json).Length > 58000)
            throw new InvalidDataException("Конфигурация планшета превышает 58 КБ.");
    }
    static void Id(string id) {
        if (!Regex.IsMatch(id, "^[a-zA-Z0-9_-]{1,80}$"))
            throw new InvalidDataException("ID: только буквы, цифры, _ и - (1–80).");
    }
    public static DeckConfig Defaults() {
        var c = new DeckConfig();
        var home = new DeckScreen { Id = "home", Name = "Home" };
        home.Widgets.Add(new() {
            Id = "volume",
            Type = "master_volume",
            Label = "Volume",
            Column = 0,
            Row = 0,
            ColumnSpan = 2,
            RowSpan = 4
        });
        home.Widgets.Add(new() {
            Id = "brightness",
            Type = "tablet_brightness",
            Label = "Brightness",
            Column = 2,
            Row = 0,
            ColumnSpan = 2,
            RowSpan = 4
        });
        string[] names = ["Discord", "Steam", "Browser", "Explorer", "VS Code", "Terminal", "Documents", "ChatGPT"];
        string[] targets = ["discord://", "steam://open/main", "https://www.google.com", "explorer.exe", "vscode://", "wt.exe", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "https://chatgpt.com"];
        string[] colors = ["#818CF8", "#93C5FD", "#86EFAC", "#FACC15", "#60A5FA", "#D4D4D4", "#FBBF24", "#D4D4D4"];
        string[] icons = ["chat", "gamepad", "globe", "folder", "code", "terminal", "folder", "chat"];
        for (int i = 0; i < names.Length; i++) {
            string id = "launch_" + i;
            c.Actions.Add(new() {
                Id = id,
                Name = names[i],
                Target = targets[i],
                Arguments = ""
            });
            home.Widgets.Add(new() {
                Id = "app_" + i,
                Type = "action_button",
                Label = names[i],
                ActionId = id,
                Accent = colors[i],
                BuiltinIcon = icons[i],
                Column = 4 + (i % 4) * 2,
                Row = (i / 4) * 2,
                ColumnSpan = 2,
                RowSpan = 2
            });
        }
        home.Widgets.Add(new() {
            Id = "cpu",
            Type = "cpu_monitor",
            Label = "CPU",
            Accent = "#D946EF",
            Column = 0,
            Row = 4,
            ColumnSpan = 3,
            RowSpan = 4
        });
        home.Widgets.Add(new() {
            Id = "gpu",
            Type = "gpu_monitor",
            Label = "GPU",
            Accent = "#67E8F9",
            Column = 3,
            Row = 4,
            ColumnSpan = 3,
            RowSpan = 4
        });
        home.Widgets.Add(new() {
            Id = "ram",
            Type = "ram_monitor",
            Label = "RAM",
            Accent = "#A3E635",
            Column = 6,
            Row = 4,
            ColumnSpan = 3,
            RowSpan = 4
        });
        home.Widgets.Add(new() {
            Id = "game",
            Type = "game_mode",
            Label = "Game Mode",
            Column = 9,
            Row = 4,
            ColumnSpan = 3,
            RowSpan = 2
        });
        home.Widgets.Add(new() {
            Id = "mic",
            Type = "microphone",
            Label = "Microphone",
            Column = 9,
            Row = 6,
            ColumnSpan = 3,
            RowSpan = 2
        });
        c.Screens.Add(home);
        c.MigrateCompactWidgets();
        c.Revision = 1;
        c.Validate();
        return c;
    }
    public bool MigrateCompactWidgets() {
        var home = Screens.FirstOrDefault(s => s.Id == "home" && s.Columns == 12 && s.Rows == 8);
        if (home == null)
            return false;
        var cpu = home.Widgets.FirstOrDefault(w => w.Id == "cpu" && w.Type == "cpu_monitor" && w.Column == 0 && w.Row == 4 && w.ColumnSpan == 3 && w.RowSpan == 4);
        var gpu = home.Widgets.FirstOrDefault(w => w.Id == "gpu" && w.Type == "gpu_monitor" && w.Column == 3 && w.Row == 4 && w.ColumnSpan == 3 && w.RowSpan == 4);
        var ram = home.Widgets.FirstOrDefault(w => w.Id == "ram" && w.Type == "ram_monitor" && w.Column == 6 && w.Row == 4 && w.ColumnSpan == 3 && w.RowSpan == 4);
        if (cpu == null || gpu == null || ram == null)
            return false;
        if (Screens.SelectMany(s => s.Widgets).Any(w => w.Id is "system_compact" or "media_compact"))
            return false;
        home.Widgets.Remove(cpu);
        home.Widgets.Remove(gpu);
        home.Widgets.Remove(ram);
        home.Widgets.Add(new() {
            Id = "system_compact",
            Type = "system_monitor",
            Label = "System",
            Column = 0,
            Row = 4,
            ColumnSpan = 3,
            RowSpan = 2
        });
        home.Widgets.Add(new() {
            Id = "media_compact",
            Type = "media_controls",
            Label = "Media",
            Column = 3,
            Row = 4,
            ColumnSpan = 3,
            RowSpan = 2
        });
        Revision++;
        return true;
    }

}
public sealed class DeckSettings {
    [Description("usb_adb — планшет по ADB; wifi — планшет по сети (TCP); serial — физический контроллер по UART/COM")] public string ConnectionKind { get; set; } = "usb_adb";
    [Description("IP-адрес или имя планшета для подключения по Wi-Fi")] public string Host { get; set; } = "";
    public int TcpPort { get; set; } = 8765;
    public bool TransmitAssets { get; set; } = true;
    public string ComPort { get; set; } = "COM3";
    public int BaudRate { get; set; } = 115200;
    public string AdbPath { get; set; } = "adb.exe";
    public string Serial { get; set; } = "";
    public bool KeepScreenOn { get; set; } = true;
    public bool AutoStart {
        get; set;
    }
    [Description("Интервал отправки мониторинга на планшет, мс (100–5000).")] public int TelemetryMilliseconds { get; set; } = 2000;
    [Description("Windows Utility учитывает производительность CPU; false — прежняя доля занятого времени.")] public bool CpuUseUtility { get; set; } = true;
    [Description("Интервал мониторинга в игровом режиме, мс (100–5000).")] public int GameTelemetryMilliseconds { get; set; } = 5000;
    public bool GameDisableTelemetry {
        get; set;
    }
    [Description("Собирать GPU в игровом режиме с интервалом GameTelemetryMilliseconds.")] public bool GameGpuMonitoring { get; set; } = true;
    public string GpuAdapterId { get; set; } = "";
    public string GpuAdapterName { get; set; } = "";
    public void Validate() {
        if (ConnectionKind is not ("usb_adb" or "serial" or "wifi") || !Regex.IsMatch(ComPort, "^COM[1-9][0-9]{0,3}$") || BaudRate is < 9600 or > 2000000)
            throw new InvalidDataException("Неверный COM-порт/скорость/тип подключения");
        if (Host.Length > 255 || TcpPort is < 1 or > 65535)
            throw new InvalidDataException("Неверный адрес или порт планшета.");
        if (TelemetryMilliseconds is < 100 or > 5000 || GameTelemetryMilliseconds is < 100 or > 5000 || Serial.Length > 128 || AdbPath.Length > 2048 || (GpuAdapterId.Length > 0 && !Regex.IsMatch(GpuAdapterId, "^0x[0-9a-fA-F]{8}_0x[0-9a-fA-F]{8}$")))
            throw new InvalidDataException("Неверные настройки подключения/мониторинга.");
    }
}
public sealed class DeckScreen {
    [Browsable(false)] public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Name { get; set; } = "New Screen";
    public int Columns { get; set; } = 12; public int Rows { get; set; } = 8;
    [Browsable(false)] public List<Widget> Widgets { get; set; } = [];
    public override string ToString() => Name;
}
public sealed partial class Widget {
    public static readonly string[] Types = [FeatureContract.Checklist, NotesContract.Type, "disk_usage", "system_monitor", "media_controls", "action_button", "master_volume", "application_volume", "audio_mixer", "tablet_brightness", "microphone", "mute", "cpu_monitor", "gpu_monitor", "ram_monitor", "game_mode", "monitoring", "connection_status", "clock", "label", "battery"];
    [Browsable(false)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [TypeConverter(typeof(WidgetTypeConverter)), RefreshProperties(RefreshProperties.All)] public string Type { get; set; } = "action_button"; public string Label { get; set; } = "Button"; public string Accent { get; set; } = "#A855F7";
    public int Column {
        get; set;
    }
    public int Row {
        get; set;
    }
    public int ColumnSpan { get; set; } = 2; public int RowSpan { get; set; } = 2;
    [ReadOnly(true)] public string ActionId { get; set; } = "";
    [Browsable(false)] public string IconId { get; set; } = "";
    [TypeConverter(typeof(BuiltinIconConverter))] public string BuiltinIcon { get; set; } = "auto";
    public string Application { get; set; } = "";
    public bool ShowUsage { get; set; } = true;
    public bool ShowTemperature { get; set; } = true;
    public bool ShowFrequency { get; set; } = true;
    public bool ShowLabel { get; set; } = true;
    public override string ToString() => Label + " / " + WidgetNames.Display(Type);
}
public sealed class DeckAction {
    [Browsable(false)] public string Id { get; set; } = Guid.NewGuid().ToString("N"); public string Name { get; set; } = "New Action";
    [TypeConverter(typeof(ActionKindConverter))] public string Kind { get; set; } = "open"; public string Target { get; set; } = ""; public string Arguments { get; set; } = "";
    public string WorkingDirectory { get; set; } = ""; public bool Hidden {
        get; set;
    }
    public bool ActivateExisting {
        get; set;
    }
    public void Validate() {
        if (Kind is not ("open" or "script" or "media" or "lock") || Target.Length > 2048 || Arguments.Length > 4096 || WorkingDirectory.Length > 2048 || Name.Length > 80)
            throw new InvalidDataException("Неверное действие.");
        if ((Kind is "open" or "script") && string.IsNullOrWhiteSpace(Target))
            throw new InvalidDataException("Выберите цель действия.");
        if (Kind == "media" && Target is not ("previous" or "play_pause" or "next" or "stop"))
            throw new InvalidDataException("Неверная медиакоманда.");
    }
    public override string ToString() => Name;
}
public sealed class WidgetTypeConverter : StringConverter {
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => true;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) => new(Widget.Types);
    public override object? ConvertTo(ITypeDescriptorContext? context, System.Globalization.CultureInfo? culture, object? value, Type destinationType) => destinationType == typeof(string) && value is string type ? WidgetNames.Display(type) : base.ConvertTo(context, culture, value, destinationType);
    public override object? ConvertFrom(ITypeDescriptorContext? context, System.Globalization.CultureInfo? culture, object value) => value is string text ? WidgetNames.TypeFor(text) : base.ConvertFrom(context, culture, value);
}
public sealed class ActionKindConverter : StringConverter {
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => true;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) => new(new[] { "open", "script", "media", "lock" });
}
public sealed class BuiltinIconConverter : StringConverter {
    public static readonly string[] Names = ["auto", "app", "folder", "globe", "code", "terminal", "chat", "gamepad"];
    public override bool GetStandardValuesSupported(ITypeDescriptorContext? context) => true;
    public override bool GetStandardValuesExclusive(ITypeDescriptorContext? context) => true;
    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context) => new(Names);
}
public sealed class ConfigStore(string directory) {
    public string DirectoryPath { get; } = directory;
    public string LoadWarning { get; private set; } = "";
    public string PathFor(string name) => Path.Combine(DirectoryPath, name);
    public DeckConfig Load() {
        LoadWarning = "";
        foreach (var name in new[] { "config.json", "config.backup.json" }) {
            try {
                var c = Read(PathFor(name));
                c.Validate();
                if (name == "config.backup.json")
                    LoadWarning = "Восстановлена резервная конфигурация";
                return c;
            } catch (Exception e) when (e is IOException or JsonException or InvalidDataException or ArgumentException or NullReferenceException) { if (File.Exists(PathFor(name))) LoadWarning = "Некорректный профиль сохранён отдельно; использован стандартный"; }
        }
        return DeckConfig.Defaults();
    }
    public static DeckConfig Read(string path) {
        if (new FileInfo(path).Length > 2359296)
            throw new InvalidDataException("Профиль превышает 2,25 МиБ.");
        return JsonSerializer.Deserialize<DeckConfig>(File.ReadAllText(path), DeckConfig.Json) ?? throw new InvalidDataException("Пустой профиль.");
    }
    public void Save(DeckConfig config, bool draft = false) {
        config.Validate();
        Directory.CreateDirectory(DirectoryPath);
        var destination = PathFor(draft ? "draft.json" : "config.json");
        var temp = destination + ".tmp";
        using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None)) {
            output.Write(JsonSerializer.SerializeToUtf8Bytes(config, DeckConfig.Json));
            output.Flush(true);
        }
        if (File.Exists(destination)) {
            bool previousValid = true;
            try {
                Read(destination).Validate();
            } catch (Exception e) when (e is IOException or JsonException or InvalidDataException or ArgumentException or NullReferenceException) { previousValid = false; }
            if (previousValid)
                File.Replace(temp, destination, draft ? null : PathFor("config.backup.json"));
            else {
                // Preserve user bytes even when no current schema can load them.
                var archive = destination + ".rejected-" + DateTime.UtcNow.Ticks + ".json";
                File.Copy(destination, archive);
                File.Move(temp, destination, true);
            }
        } else
            File.Move(temp, destination);
    }
}
