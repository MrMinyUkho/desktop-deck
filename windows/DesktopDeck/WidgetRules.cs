using System.ComponentModel;

namespace DesktopDeck;

public static class WidgetRules {
    public static (int Width, int Height) Minimum(Widget w) => w.Type switch {
        "cpu_monitor" or "gpu_monitor" or "ram_monitor" => (140, 140),
        "master_volume" or "application_volume" or "tablet_brightness" => (64, 140),
        NotesContract.Type or FeatureContract.Checklist => (240, 140),
        "disk_usage" => (280, 140),
        "system_monitor" => (280, 140),
        "media_controls" => (240, 140),
        "audio_mixer" => (280, 240),
        "label" => (48, 24),
        "clock" => (96, 64),
        "action_button" => w.ShowLabel ? (72, 96) : (56, 56),
        _ => (96, 100)
    };
    public static void ValidateMinimum(DeckScreen screen, Widget w) {
        var minimum = Minimum(w);
        double width = w.ColumnSpan * 1248.0 / screen.Columns - 12, height = w.RowSpan * 692.0 / screen.Rows - 12;
        if (width < minimum.Width || height < minimum.Height)
            throw new InvalidDataException($"Виджет «{w.Label}» слишком мал: минимум {minimum.Width}×{minimum.Height} пикселей в Preview. Увеличьте ColumnSpan/RowSpan.");
    }
    public static bool TryResize(DeckScreen screen, Widget widget, int columns, int rows) {
        if (columns < 1 || rows < 1 || widget.Column + columns > screen.Columns || widget.Row + rows > screen.Rows)
            return false;
        if (screen.Widgets.Any(other => other != widget && widget.Column < other.Column + other.ColumnSpan && other.Column < widget.Column + columns && widget.Row < other.Row + other.RowSpan && other.Row < widget.Row + rows))
            return false;
        int oldColumns = widget.ColumnSpan, oldRows = widget.RowSpan;
        widget.ColumnSpan = columns;
        widget.RowSpan = rows;
        try {
            ValidateMinimum(screen, widget);
            return true;
        } catch (InvalidDataException) { widget.ColumnSpan = oldColumns; widget.RowSpan = oldRows; return false; }
    }
    public static bool TryMove(DeckScreen screen, Widget widget, int column, int row) {
        if (column < 0 || row < 0 || column + widget.ColumnSpan > screen.Columns || row + widget.RowSpan > screen.Rows)
            return false;
        if (screen.Widgets.Any(other => other != widget && column < other.Column + other.ColumnSpan && other.Column < column + widget.ColumnSpan && row < other.Row + other.RowSpan && other.Row < row + widget.RowSpan))
            return false;
        widget.Column = column;
        widget.Row = row;
        return true;
    }
    public static Widget Create(string type, DeckScreen screen) {
        if (!Widget.Types.Contains(type))
            throw new InvalidDataException("Неизвестный тип виджета.");
        var widget = new Widget { Type = type, Label = WidgetNames.Display(type) };
        var minimum = Minimum(widget);
        widget.ColumnSpan = Math.Max(1, (int)Math.Ceiling((minimum.Width + 12) * screen.Columns / 1248.0));
        widget.RowSpan = Math.Max(1, (int)Math.Ceiling((minimum.Height + 12) * screen.Rows / 692.0));
        return widget;
    }
    public static void Place(DeckScreen screen, Widget widget, int preferredColumn, int preferredRow) {
        bool Free(int column, int row) => column >= 0 && row >= 0 && column <= screen.Columns - widget.ColumnSpan && row <= screen.Rows - widget.RowSpan && screen.Widgets.All(other => !(column < (long)other.Column + other.ColumnSpan && other.Column < (long)column + widget.ColumnSpan && row < (long)other.Row + other.RowSpan && other.Row < (long)row + widget.RowSpan));
        int x = preferredColumn, y = preferredRow;
        if (!Free(x, y)) {
            bool found = false;
            for (int row = 0; row < screen.Rows && !found; row++)
            for (int col = 0; col < screen.Columns && !found; col++)
            if (Free(col, row)) {
                x = col;
                y = row;
                found = true;
            }
            if (!found)
                throw new InvalidDataException("На экране нет свободного места для этого виджета. Выберите другой экран или освободите ячейки.");
        }
        widget.Column = x;
        widget.Row = y;
        ValidateMinimum(screen, widget);
        screen.Widgets.Add(widget);
    }
}
public static class WidgetNames {
    static readonly Dictionary<string, string> Labels = new() { [FeatureContract.Checklist] = "Список дел", [NotesContract.Type] = "Заметки", ["disk_usage"] = "Диски: свободное место", ["action_button"] = "Кнопка приложения", ["master_volume"] = "Громкость компьютера", ["application_volume"] = "Громкость приложения", ["audio_mixer"] = "Микшер звука", ["tablet_brightness"] = "Яркость планшета", ["microphone"] = "Микрофон", ["mute"] = "Выключение звука", ["cpu_monitor"] = "Загрузка процессора", ["gpu_monitor"] = "Загрузка видеокарты", ["ram_monitor"] = "Оперативная память", ["game_mode"] = "Игровой режим", ["monitoring"] = "Включение мониторинга", ["connection_status"] = "USB-подключение", ["clock"] = "Часы", ["label"] = "Текст", ["battery"] = "Заряд планшета", ["system_monitor"] = "Система: CPU / GPU / RAM", ["media_controls"] = "Плеер: музыка и кнопки" };
    public static string Display(string type) => Labels.GetValueOrDefault(type, type);
    public static string TypeFor(string display) => Widget.Types.FirstOrDefault(type => Display(type) == display) ?? display;
    public sealed record Choice(string Type) {
        public override string ToString() => Display(Type);
    }
}
public sealed class WidgetProperties(Widget widget) : CustomTypeDescriptor {
    public override PropertyDescriptorCollection GetProperties() => Filter(TypeDescriptor.GetProperties(widget));
    public override PropertyDescriptorCollection GetProperties(Attribute[]? attributes) => Filter(TypeDescriptor.GetProperties(widget, attributes ?? []));
    public override object GetPropertyOwner(PropertyDescriptor? descriptor) => widget;
    PropertyDescriptorCollection Filter(PropertyDescriptorCollection source) {
        bool monitor = widget.Type.EndsWith("_monitor"), action = widget.Type == "action_button";
        bool Allowed(string name) => name switch {
            "Completed" => false,
            "Application" => widget.Type == "application_volume",
            "ActionId" or "BuiltinIcon" => action,
            "ShowUsage" => monitor,
            "ShowTemperature" => widget.Type is "cpu_monitor" or "gpu_monitor",
            "ShowFrequency" => widget.Type == "cpu_monitor",
            "ShowLabel" => widget.Type is not ("cpu_monitor" or "gpu_monitor" or "ram_monitor" or "label" or "clock"),
            _ => true
        };
        return new(source.Cast<PropertyDescriptor>().Where(p => p.IsBrowsable && Allowed(p.Name)).ToArray(), true);
    }
}

public static class MixerLayout {
    public static int RowCapacity(float height) => Math.Clamp((int)((height - 60) / 44), 4, 8);
    public static int PageSize(float height) => RowCapacity(height) - 1;
    public static float RowHeight(float height, int shownApplications) => Math.Min(48, (height - 60) / Math.Max(4, shownApplications + 1));
}
