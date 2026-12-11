using System.ComponentModel;

namespace DesktopDeck;

// Keep in sync with android/.../NotesPainter.java and protocol/v1.md.
public static class NotesContract {
    public const string Type = "notes";
    public const string TextKey = "text";
    public const int MaxLength = 4000;

    public static void Validate(Widget widget) {
        if (widget.Text == null || widget.Text.Length > MaxLength) {
            throw new InvalidDataException("Текст заметки: не более 4000 символов.");
        }
    }
}

public sealed partial class Widget {
    [Browsable(false)]
    public string Text { get; set; } = "";
}
