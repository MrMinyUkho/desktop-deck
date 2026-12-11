using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace DesktopDeck;

/// <summary>Code-native preview renderer; also renders into a bitmap without any window or input.</summary>
public sealed class PreviewPainter : IDisposable {
    static readonly Color Background = Color.FromArgb(9, 9, 9), Surface = Color.FromArgb(23, 23, 23), White = Color.FromArgb(242, 242, 242), Gray = Color.FromArgb(153, 153, 153);
    readonly Dictionary<string, Bitmap> images = [];
    readonly Dictionary<float, Font> fonts = [];
    public static RectangleF TileBounds(DeckScreen screen, Widget w) => new(16 + w.Column * 1248f / screen.Columns + 6, 50 + w.Row * 692f / screen.Rows + 6, w.ColumnSpan * 1248f / screen.Columns - 12, w.RowSpan * 692f / screen.Rows - 12);
    Font Font(float size) {
        size = MathF.Round(size * 2) / 2;
        if (!fonts.TryGetValue(size, out var font)) {
            if (fonts.Count >= 48) {
                var key = fonts.Keys.First();
                fonts[key].Dispose();
                fonts.Remove(key);
            }
            font = new Font("Segoe UI", size, FontStyle.Regular, GraphicsUnit.Pixel);
            fonts[size] = font;
        }
        return font;
    }
    void Text(Graphics g, string text, float size, Color color, RectangleF box, StringAlignment alignment = StringAlignment.Center) {
        using var brush = new SolidBrush(color);
        using var format = new StringFormat { Alignment = alignment, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, Font(size), brush, box, format);
    }
    static Color Accent(Widget w) {
        try {
            return ColorTranslator.FromHtml(w.Accent);
        } catch { return Color.FromArgb(168, 85, 247); }
    }
    public static GraphicsPath Round(RectangleF r, float radius) {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0)
            return p;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    static void Fill(Graphics g, RectangleF box, Color color, float radius) {
        using var path = Round(box, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }
    static double? Number(IReadOnlyDictionary<string, object?> values, string key) {
        if (!values.TryGetValue(key, out var value) || value == null)
            return null;
        try {
            double n = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return double.IsFinite(n) ? n : null;
        } catch (Exception e) when (e is FormatException or InvalidCastException) { return null; }
    }
    static string Format(double? value, int digits = 0) => value.HasValue ? value.Value.ToString("F" + digits, CultureInfo.InvariantCulture) : "N/A";
    static string BoolText(IReadOnlyDictionary<string, object?> values, string key, string yes = "ON", string no = "OFF") => values.TryGetValue(key, out var value) && value is bool b ? (b ? yes : no) : "N/A";
    static List<AudioSessions.SessionInfo> Sessions(IReadOnlyDictionary<string, object?> values) => values.TryGetValue("sessions", out var value) && value is IEnumerable<AudioSessions.SessionInfo> sessions ? sessions.Take(16).ToList() : [];
    public void Draw(Graphics g, RectangleF area, DeckConfig config, DeckScreen screen, IReadOnlyDictionary<string, object?> values, bool connected, Widget? selected = null, bool showGrid = true, Func<string, string?>? assetSource = null) {
        var state = g.Save();
        try {
            g.SetClip(area);
            g.TranslateTransform(area.X, area.Y);
            g.ScaleTransform(area.Width / 1280f, area.Height / 800f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var background = new SolidBrush(Background))
                g.FillRectangle(background, 0, 0, 1280, 800);
            Text(g, "DESKTOP DECK", 18, White, new(16, 10, 300, 40), StringAlignment.Near);
            Text(g, connected ? "USB Connected · Preview" : "Offline · Preview", 16, connected ? Color.FromArgb(163, 230, 53) : Gray, new(810, 10, 454, 40), StringAlignment.Far);
            if (showGrid) {
                using var pen = new Pen(Color.FromArgb(55, 55, 55), 1);
                for (int x = 0; x <= screen.Columns; x++)
                    g.DrawLine(pen, 16 + x * 1248f / screen.Columns, 50, 16 + x * 1248f / screen.Columns, 742);
                for (int y = 0; y <= screen.Rows; y++)
                    g.DrawLine(pen, 16, 50 + y * 692f / screen.Rows, 1264, 50 + y * 692f / screen.Rows);
            }
            foreach (var w in screen.Widgets) {
                var b = TileBounds(screen, w);
                if (b.Width <= 0 || b.Height <= 0)
                    continue;
                Fill(g, b, Surface, 24);
                var accent = Accent(w);
                if (w == selected) {
                    using var path = Round(new(b.X + 1, b.Y + 1, b.Width - 2, b.Height - 2), 23);
                    using var pen = new Pen(Color.FromArgb(168, 85, 247), 3);
                    g.DrawPath(pen, path);
                }
                if (w.Type is NotesContract.Type or FeatureContract.Checklist) {
                    NotesPreview.Draw(g, b, w);
                } else if (w.Type == "system_monitor") {
                    string[] keys = ["cpu", "gpu", "ramUsed"], labels = ["CPU", "GPU", "RAM"];
                    Color[] colors = [Color.FromArgb(217, 70, 239), Color.FromArgb(103, 232, 249), Color.FromArgb(163, 230, 53)];
                    float cell = b.Width / 3, diameter = Math.Min(cell - 18, b.Height - 65);
                    for (int i = 0; i < 3; i++) {
                        float cx = b.X + cell * (i + .5f), cy = b.Y + b.Height / 2;
                        var ring = new RectangleF(cx - diameter / 2, cy - diameter / 2, diameter, diameter);
                        Text(g, labels[i], 15, Gray, new(cx - cell / 2, b.Y + 6, cell, 24));
                        using var track = new Pen(Color.FromArgb(46, 46, 46), 6);
                        g.DrawEllipse(track, ring);
                        var value = Number(values, keys[i]);
                        var total = Number(values, "ramTotal");
                        double fraction = i == 2 ? (total is > 0 ? value.GetValueOrDefault() / total.Value : 0) : value.GetValueOrDefault() / 100;
                        if (value.HasValue && fraction > 0) {
                            using var pen = new Pen(colors[i], 6) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                            g.DrawArc(pen, ring, -90, (float)Math.Clamp(fraction * 360, 0, 360));
                        }
                        Text(g, Format(value, i == 2 ? 1 : 0) + (i != 2 && value.HasValue ? "%" : ""), Math.Clamp(diameter * .25f, 17, 32), White, ring);
                        Text(g, i == 2 ? "/ " + Format(total, 1) + " GiB" : i == 0 ? Format(Number(values, "cpuGhz"), 2) + " GHz" : "", 13, Gray, new(cx - cell / 2, b.Bottom - 29, cell, 23));
                    }
                } else if (w.Type == "disk_usage") {
                    var all = values.GetValueOrDefault("disks") as IReadOnlyList<DiskMetrics.DiskInfo> ?? [];
                    int capacity = Math.Max(1, (int)((b.Height - 12) / 44)), shown = Math.Min(all.Count, capacity);
                    bool more = all.Count > capacity;
                    if (more)
                        shown = Math.Max(0, capacity - 1);
                    if (all.Count == 0)
                        Text(g, "Диски недоступны", 17, Gray, b);
                    float rowHeight = (b.Height - 12) / Math.Max(1, shown + (more ? 1 : 0));
                    for (int i = 0; i < shown; i++) {
                        var disk = all[i];
                        float y = b.Y + 6 + i * rowHeight;
                        Text(g, disk.Name, 16, White, new(b.X + 12, y, 44, 23), StringAlignment.Near);
                        Text(g, $"{disk.FreeGiB:F1} / {disk.TotalGiB:F1} GiB свободно", 14, Gray, new(b.X + 55, y, b.Width - 67, 23), StringAlignment.Far);
                        var bar = new RectangleF(b.X + 12, y + 29, b.Width - 24, 7);
                        Fill(g, bar, Color.FromArgb(46, 46, 46), 3);
                        bar.Width *= (float)(disk.UsedPercent / 100);
                        if (bar.Width > 0)
                            Fill(g, bar, disk.UsedPercent >= 90 ? Color.FromArgb(248, 113, 113) : accent, 3);
                    }
                    if (more)
                        Text(g, $"Ещё {all.Count - shown}: увеличь высоту", 13, Gray, new(b.X + 8, b.Bottom - rowHeight - 5, b.Width - 16, rowHeight));
                } else if (w.Type == "media_controls") {
                    string title = values.GetValueOrDefault("mediaTitle") as string ?? "Нет активного плеера", artist = values.GetValueOrDefault("mediaArtist") as string ?? "";
                    Text(g, title, 18, White, new(b.X + 10, b.Y + 8, b.Width - 20, 30));
                    Text(g, artist, 14, Gray, new(b.X + 10, b.Y + 39, b.Width - 20, 24));
                    float cy = b.Bottom - 40;
                    bool playing = values.GetValueOrDefault("mediaPlaying") is true;
                    for (int i = 0; i < 3; i++)
                        MediaButton(g, b.X + b.Width * (i + .5f) / 3, cy, i, playing);

                } else if (w.Type.EndsWith("_monitor")) {
                    Text(g, w.Label, 17, Gray, new(b.X + 14, b.Y + 8, b.Width - 28, 28), StringAlignment.Near);
                    double? value = Number(values, w.Type == "cpu_monitor" ? "cpu" : w.Type == "gpu_monitor" ? "gpu" : "ramUsed"), total = Number(values, "ramTotal");
                    float diameter = Math.Min(b.Width * .76f, b.Height * .62f);
                    var ring = new RectangleF(b.X + (b.Width - diameter) / 2, b.Y + b.Height * .5f - diameter / 2, diameter, diameter);
                    using var track = new Pen(Color.FromArgb(46, 46, 46), Math.Max(7, diameter * .06f));
                    track.StartCap = track.EndCap = LineCap.Round;
                    g.DrawEllipse(track, ring);
                    double fraction = value.HasValue ? (w.Type == "ram_monitor" ? (total is > 0 ? value.Value / total.Value : 0) : value.Value / 100) : 0;
                    if (value.HasValue && fraction > 0) {
                        using var active = new Pen(accent, track.Width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                        g.DrawArc(active, ring, -90, (float)Math.Clamp(fraction * 360, 0, 360));
                    }
                    string main = w.Type == "ram_monitor" ? Format(value, 1) : (value.HasValue ? Format(value) + "%" : "N/A");
                    if (w.ShowUsage)
                        Text(g, main, Math.Max(25, diameter * .27f), White, new(ring.X, ring.Y + diameter * .25f, diameter, diameter * .45f));
                    string sub = w.Type == "cpu_monitor" && w.ShowFrequency ? Format(Number(values, "cpuGhz"), 2) + " GHz" : w.Type == "ram_monitor" ? "/ " + Format(total, 1) + " GiB" : "";
                    Text(g, sub, 19, Gray, new(b.X, b.Y + b.Height * .5f + 20, b.Width, 28));
                    string footer = w.Type == "ram_monitor" ? (value.HasValue && total is > 0 ? Format(value / total * 100) + "%" : "N/A") : Format(Number(values, w.Type == "cpu_monitor" ? "cpuTemperature" : "gpuTemperature")) + " °C";
                    if (w.Type == "ram_monitor" || w.ShowTemperature)
                        Text(g, footer, 18, White, new(b.X, b.Bottom - 40, b.Width, 30));
                } else if (w.Type is "master_volume" or "tablet_brightness" or "application_volume") {
                    double? volume = w.Type == "master_volume" ? Number(values, "volume") : w.Type == "application_volume" ? Sessions(values).FirstOrDefault(s => s.Name.Equals(w.Application, StringComparison.OrdinalIgnoreCase))?.Volume : null;
                    Text(g, w.Label, Math.Min(17, b.Width * .18f), White, new(b.X + 4, b.Y + b.Height * .03f, b.Width - 8, b.Height * .14f));
                    Text(g, volume.HasValue ? Format(volume) + "%" : "—", Math.Min(18, b.Width * .21f), White, new(b.X, b.Y + b.Height * .16f, b.Width, b.Height * .13f));
                    float sw = Math.Min(42, b.Width * .24f), top = b.Y + b.Height * .34f, bottom = b.Y + b.Height * .84f;
                    var bar = new RectangleF(b.X + b.Width / 2 - sw / 2, top, sw, bottom - top);
                    Fill(g, bar, Color.FromArgb(42, 42, 42), sw / 2);
                    if (volume is > 0) {
                        bar.Y = bottom - (bottom - top) * (float)Math.Clamp(volume.Value / 100, 0, 1);
                        bar.Height = bottom - bar.Y;
                        Fill(g, bar, Color.FromArgb(212, 212, 212), sw / 2);
                    }
                    Text(g, w.Type == "tablet_brightness" ? "☀" : "VOL", Math.Min(16, b.Width * .18f), White, new(b.X, b.Y + b.Height * .87f, b.Width, b.Height * .13f));
                } else if (w.Type == "clock")
                    Text(g, DateTime.Now.ToString("HH:mm"), Math.Min(70, b.Width * .2f), White, b);
                else if (w.Type == "label")
                    Text(g, w.Label, 22, White, b);
                else if (w.Type == "audio_mixer") {
                    Text(g, w.Label, 18, White, new(b.X + 16, b.Y + 3, b.Width - 32, 30), StringAlignment.Near);
                    var sessions = Sessions(values);
                    int pageSize = MixerLayout.PageSize(b.Height), shown = Math.Min(sessions.Count, pageSize);
                    float rowHeight = MixerLayout.RowHeight(b.Height, shown);
                    for (int row = 0; row <= shown; row++) {
                        var session = row == 0 ? null : sessions[row - 1];
                        float y = b.Y + 36 + row * rowHeight, cx = b.X + 27, cy = y + rowHeight * .67f;
                        string name = session?.Name ?? "Общая громкость";
                        double amount = session?.Volume ?? Number(values, "volume") ?? 0;
                        bool muted = session?.Muted ?? (values.GetValueOrDefault("muted") is true);
                        string? data = null;
                        if (session != null && session.IconId.Length > 0) {
                            config.Icons.TryGetValue(session.IconId, out data);
                            data ??= assetSource?.Invoke(session.IconId);
                        }
                        if (data != null) {
                            if (!images.TryGetValue(session!.IconId, out var image)) {
                                if (images.Count >= 64) {
                                    var old = images.Keys.First();
                                    images[old].Dispose();
                                    images.Remove(old);
                                }
                                using var input = new MemoryStream(Convert.FromBase64String(data));
                                using var source = Image.FromStream(input);
                                image = new Bitmap(source);
                                images[session.IconId] = image;
                            }
                            g.DrawImage(image, cx - 12, cy - 12, 24, 24);
                        } else
                            Symbol(g, cx, cy, row == 0 ? "speaker" : "app", name, muted ? Gray : White);
                        if (muted) {
                            using var pen = new Pen(Color.FromArgb(248, 113, 113), 3);
                            g.DrawLine(pen, cx - 15, cy + 15, cx + 15, cy - 15);
                        }
                        Text(g, name, 13, White, new(b.X + 54, y - 1, b.Width - 114, 18), StringAlignment.Near);
                        Text(g, $"{amount:F0}%", 12, Gray, new(b.Right - 59, y - 1, 44, 18), StringAlignment.Far);
                        float left = b.X + 54, right = b.Right - 20, trackY = y + rowHeight * .67f;
                        Fill(g, new(left, trackY - 2, right - left, 4), Color.FromArgb(110, 110, 110), 2);
                        float thumb = left + (right - left) * (float)Math.Clamp(amount / 100, 0, 1);
                        if (thumb > left)
                            Fill(g, new(left, trackY - 2, thumb - left, 4), accent, 2);
                        using var outer = new SolidBrush(Color.FromArgb(75, 75, 75));
                        using var inner = new SolidBrush(muted ? Gray : accent);
                        g.FillEllipse(outer, thumb - 9, trackY - 9, 18, 18);
                        g.FillEllipse(inner, thumb - 4, trackY - 4, 8, 8);
                    }
                    Text(g, sessions.Count == 0 ? "Приложения появятся, когда воспроизведут звук" : $"‹     1 / {Math.Max(1, (sessions.Count + pageSize - 1) / pageSize)}     ›", 12, Gray, new(b.X + 12, b.Bottom - 24, b.Width - 24, 22));
                } else {
                    float cx = b.X + b.Width / 2, cy = b.Y + b.Height * .36f;
                    using (var circle = new SolidBrush(Color.FromArgb(40, 40, 40)))
                        g.FillEllipse(circle, cx - 26, cy - 26, 52, 52);
                    if (w.IconId.Length > 0 && config.Icons.TryGetValue(w.IconId, out var data)) {
                        if (!images.TryGetValue(w.IconId, out var image)) {
                            if (images.Count >= 64) {
                                var key = images.Keys.First();
                                images[key].Dispose();
                                images.Remove(key);
                            }
                            using var stream = new MemoryStream(Convert.FromBase64String(data));
                            using var source = Image.FromStream(stream);
                            image = new Bitmap(source);
                            images[w.IconId] = image;
                        }
                        g.DrawImage(image, cx - 24, cy - 24, 48, 48);
                    } else
                        Symbol(g, cx, cy, w.Type == "action_button" ? w.BuiltinIcon : w.Type, w.Label, accent);
                    if (w.ShowLabel)
                        Text(g, w.Label, 17, White, new(b.X + 6, b.Y + b.Height * .57f, b.Width - 12, b.Height * .23f));
                    string sub = w.Type switch {
                        "game_mode" => BoolText(values, "gameMode"),
                        "microphone" => BoolText(values, "micMuted", "MUTED", "ON"),
                        "mute" => BoolText(values, "muted", "MUTED", "ON"),
                        "monitoring" => BoolText(values, "monitoring", "ON", "PAUSED"),
                        "connection_status" => connected ? "Connected" : "Disconnected",
                        "battery" => "Tablet battery",
                        _ => ""
                    };
                    Text(g, sub, 16, Gray, new(b.X + 6, b.Bottom - b.Height * .24f, b.Width - 12, b.Height * .22f));
                }
            }
            int count = config.Screens.Count;
            for (int index = 0; index < count; index++) {
                float cell = 1248f / count;
                var tab = new RectangleF(21 + index * cell, 746, cell - 10, 40);
                bool active = config.Screens[index].Id == screen.Id;
                Fill(g, tab, active ? Color.FromArgb(44, 32, 57) : Surface, 20);
                Text(g, config.Screens[index].Name, 16, active ? Color.FromArgb(192, 132, 252) : Gray, tab);
            }
        } finally { g.Restore(state); }
    }
    static void MediaButton(Graphics g, float cx, float cy, int index, bool playing) {
        using var surface = new SolidBrush(Color.FromArgb(40, 40, 40));
        g.FillEllipse(surface, cx - 24, cy - 24, 48, 48);
        using var ink = new SolidBrush(Color.WhiteSmoke);
        if (index == 1 && playing) {
            g.FillRectangle(ink, cx - 7, cy - 9, 5, 18);
            g.FillRectangle(ink, cx + 2, cy - 9, 5, 18);
            return;
        }
        bool previous = index == 0;
        float dx = previous ? -1 : 1;
        g.FillPolygon(ink, new PointF[] { new(cx + dx * 8, cy), new(cx - dx * 5, cy - 9), new(cx - dx * 5, cy + 9) });
        if (index != 1)
            g.FillRectangle(ink, previous ? cx - 12 : cx + 10, cy - 9, 3, 18);
    }
    void Symbol(Graphics g, float cx, float cy, string name, string label, Color color) {
        if (name == "auto") {
            string lower = label.ToLowerInvariant();
            name = lower.Contains("discord") || lower.Contains("chat") ? "chat" : lower.Contains("browser") ? "globe" : lower.Contains("explor") || lower.Contains("document") ? "folder" : lower.Contains("code") ? "code" : lower.Contains("terminal") ? "terminal" : lower.Contains("steam") ? "gamepad" : "app";
        }
        using var pen = new Pen(color, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        switch (name) {
            case "speaker":
                g.DrawRectangle(pen, -9, -6, 6, 12);
                g.DrawLines(pen, new PointF[] { new(-3, -6), new(5, -12), new(5, 12), new(-3, 6) });
                g.DrawArc(pen, 1, -8, 16, 16, -65, 130);
                break;
            case "globe":
                g.DrawEllipse(pen, -13, -13, 26, 26);
                g.DrawEllipse(pen, -6, -13, 12, 26);
                g.DrawLine(pen, -13, 0, 13, 0);
                g.DrawLine(pen, -11, -6, 11, -6);
                g.DrawLine(pen, -11, 6, 11, 6);
                break;
            case "folder":
                g.DrawLines(pen, new PointF[] { new(-13, -12), new(-4, -12), new(0, -7), new(13, -7), new(13, 10), new(-13, 10), new(-13, -12) });
                g.DrawLine(pen, -12, -4, 12, -4);
                break;
            case "code":
                g.DrawLines(pen, new PointF[] { new(-6, -8), new(-13, 0), new(-6, 8) });
                g.DrawLines(pen, new PointF[] { new(6, -8), new(13, 0), new(6, 8) });
                g.DrawLine(pen, 3, -11, -3, 11);
                break;
            case "chat":
                using (var path = Round(new(-13, -11, 26, 22), 9))
                    g.DrawPath(pen, path);
                g.DrawLines(pen, new PointF[] { new(-8, 9), new(-11, 14), new(-3, 11) });
                g.DrawEllipse(pen, -5, -1, 2, 2);
                g.DrawEllipse(pen, 3, -1, 2, 2);
                break;
            case "game_mode":
            case "gamepad":
                using (var path = Round(new(-13, -11, 26, 22), 7))
                    g.DrawPath(pen, path);
                g.DrawLine(pen, -9, 0, -2, 0);
                g.DrawLine(pen, -5, -4, -5, 4);
                g.DrawEllipse(pen, 5, -4, 2, 2);
                g.DrawEllipse(pen, 8, 1, 2, 2);
                break;
            case "microphone":
                using (var path = Round(new(-5, -12, 10, 18), 5))
                    g.DrawPath(pen, path);
                g.DrawArc(pen, -10, -9, 20, 20, 0, 180);
                g.DrawLine(pen, 0, 11, 0, 15);
                g.DrawLine(pen, -6, 15, 6, 15);
                break;
            default:
                using (var path = Round(new(-13, -11, 26, 22), 3))
                    g.DrawPath(pen, path);
                g.DrawLine(pen, -12, -5, 12, -5);
                if (name == "terminal") {
                    g.DrawLines(pen, new PointF[] { new(-8, -3), new(-3, 1), new(-8, 5) });
                    g.DrawLine(pen, 1, 5, 8, 5);
                }
                break;
        }
        g.Restore(state);
    }
    public void Dispose() {
        foreach (var image in images.Values)
            image.Dispose();
        foreach (var font in fonts.Values)
            font.Dispose();
        images.Clear();
        fonts.Clear();
    }
}
