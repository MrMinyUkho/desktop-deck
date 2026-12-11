namespace DesktopDeck;

internal static class NotesEditor {
    public static void Add(Control parent, Widget widget, Action changed) {
        if (widget.Type != NotesContract.Type) {
            return;
        }
        var hint = new Label {
            Text = "Текст заметки (Enter — новая строка). После редактирования нажми «Сохранить на планшет».",
            Width = 250,
            Height = 64
        };
        var input = new TextBox {
            Text = widget.Text,
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = NotesContract.MaxLength,
            Width = 250,
            Height = 230,
            BackColor = Color.FromArgb(30, 30, 30),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11)
        };
        var count = new Label { Width = 250, Height = 26 };
        void UpdateCount() {
            count.Text = $"{input.Text.Length} / {NotesContract.MaxLength} символов";
        }
        input.TextChanged += (_, _) => {
            widget.Text = input.Text;
            UpdateCount();
            changed();
        };
        UpdateCount();
        parent.Controls.Add(hint);
        parent.Controls.Add(input);
        parent.Controls.Add(count);
    }
}
