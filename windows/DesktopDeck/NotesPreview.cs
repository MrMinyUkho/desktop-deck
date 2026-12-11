namespace DesktopDeck;

internal static class NotesPreview {
    public static void Draw(Graphics graphics, RectangleF bounds, Widget widget) {
        using var titleFont = new Font("Segoe UI", 21, FontStyle.Bold, GraphicsUnit.Pixel);
        using var bodyFont = new Font("Segoe UI", 22, FontStyle.Regular, GraphicsUnit.Pixel);
        using var titleBrush = new SolidBrush(ColorTranslator.FromHtml(widget.Accent));
        using var bodyBrush = new SolidBrush(Color.FromArgb(242, 242, 242));
        using var format = new StringFormat {
            Alignment = StringAlignment.Near,
            LineAlignment = StringAlignment.Near,
            Trimming = StringTrimming.EllipsisCharacter
        };
        graphics.DrawString(widget.Label, titleFont, titleBrush,
            new RectangleF(bounds.X + 18, bounds.Y + 14, bounds.Width - 36, 32), format);
        string text = widget.Type == FeatureContract.Checklist ? string.Join("\n", ChecklistRules.Items(widget).Select((item, index) => (widget.Completed.Contains(index) ? "☑ " : "☐ ") + item)) : string.IsNullOrEmpty(widget.Text) ? "Добавь текст в настройках виджета" : widget.Text;
        graphics.DrawString(text, bodyFont, bodyBrush,
            new RectangleF(bounds.X + 18, bounds.Y + 56, bounds.Width - 36, bounds.Height - 72), format);
    }
}
