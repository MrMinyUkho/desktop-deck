namespace DesktopDeck;

sealed class Preview : Control {
    public DeckScreen? Screen;
    public Widget? Selected;
    public int LastColumn, LastRow;
    public event Action<Widget?>? Picked;
    public event Action? ResizedWidget;
    bool resizing, changedSize, moving, changedPosition;
    float dragX, dragY; int originalColumn, originalRow;
    public Func<DeckConfig>? ConfigSource;
    public Func<IReadOnlyDictionary<string, object?>>? StateSource;
    public Func<bool>? ConnectionSource;
    public Func<string, string?>? AssetSource;
    readonly PreviewPainter painter = new();
    public Preview() {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(9, 9, 9);
        ResizeRedraw = true;
    }
    RectangleF Area {
        get {
            float width = Math.Max(1, Math.Min(Width - 20, (Height - 20) * 1.6f));
            return new((Width - width) / 2, (Height - width / 1.6f) / 2, width, width / 1.6f);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var config = ConfigSource?.Invoke();
        if (Screen == null || config == null)
            return;
        painter.Draw(e.Graphics, Area, config, Screen, StateSource?.Invoke() ?? new Dictionary<string, object?>(), ConnectionSource?.Invoke() ?? false, Selected, assetSource: AssetSource);
        if (Selected != null) {
            var r = ResizeHandle();
            using var brush = new SolidBrush(Color.FromArgb(192, 132, 252));
            e.Graphics.FillRectangle(brush, r);
        }
    }
    RectangleF ResizeHandle() {
        if (Screen == null || Selected == null)
            return RectangleF.Empty;
        var b = PreviewPainter.TileBounds(Screen, Selected);
        return new(Area.X + b.Right * Area.Width / 1280 - 10, Area.Y + b.Bottom * Area.Height / 800 - 10, 16, 16);
    }
    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e);
        if (Screen == null || !Area.Contains(e.Location))
            return;
        if (e.Button == MouseButtons.Left && Selected != null && ResizeHandle().Contains(e.Location)) {
            resizing = true;
            changedSize = false;
            Capture = true;
            return;
        }
        float x = (e.X - Area.X) * 1280 / Area.Width, y = (e.Y - Area.Y) * 800 / Area.Height;
        if (!new RectangleF(16, 50, 1248, 692).Contains(x, y))
            return;
        LastColumn = Math.Clamp((int)((x - 16) / 1248 * Screen.Columns), 0, Screen.Columns - 1);
        LastRow = Math.Clamp((int)((y - 50) / 692 * Screen.Rows), 0, Screen.Rows - 1);
        Picked?.Invoke(Screen.Widgets.LastOrDefault(w => PreviewPainter.TileBounds(Screen, w).Contains(x, y)));
        if (e.Button == MouseButtons.Left && Selected != null && PreviewPainter.TileBounds(Screen, Selected).Contains(x, y)) {
            moving = true;
            changedPosition = false;
            dragX = x;
            dragY = y;
            originalColumn = Selected.Column;
            originalRow = Selected.Row;
            Capture = true;
        }
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        base.OnMouseMove(e);
        Cursor = resizing || ResizeHandle().Contains(e.Location) ? Cursors.SizeNWSE : Cursors.Default;
        if (moving && Screen != null && Selected != null) {
            float px = (e.X - Area.X) * 1280 / Area.Width, py = (e.Y - Area.Y) * 800 / Area.Height;
            int col = originalColumn + (int)Math.Round((px - dragX) * Screen.Columns / 1248), row = originalRow + (int)Math.Round((py - dragY) * Screen.Rows / 692);
            if ((col != Selected.Column || row != Selected.Row) && WidgetRules.TryMove(Screen, Selected, col, row)) {
                changedPosition = true;
                Invalidate();
            }
            Cursor = Cursors.SizeAll;
            return;
        }
        if (!resizing || Screen == null || Selected == null)
            return;
        double x = (e.X - Area.X) * 1280 / Area.Width, y = (e.Y - Area.Y) * 800 / Area.Height;
        int columns = (int)Math.Round((x - 16 + 6) * Screen.Columns / 1248) - Selected.Column, rows = (int)Math.Round((y - 50 + 6) * Screen.Rows / 692) - Selected.Row;
        if ((columns != Selected.ColumnSpan || rows != Selected.RowSpan) && WidgetRules.TryResize(Screen, Selected, columns, rows)) {
            changedSize = true;
            Invalidate();
        }
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        base.OnMouseUp(e);
        if (resizing || moving) {
            bool changed = resizing ? changedSize : changedPosition;
            resizing = moving = false;
            Capture = false;
            if (changed)
                ResizedWidget?.Invoke();
        }
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        base.OnMouseCaptureChanged(e);
        if ((resizing || moving) && !Capture) {
            bool changed = resizing ? changedSize : changedPosition;
            resizing = moving = false;
            if (changed)
                ResizedWidget?.Invoke();
        }
    }
    protected override void Dispose(bool disposing) {
        if (disposing)
            painter.Dispose();
        base.Dispose(disposing);
    }
}
