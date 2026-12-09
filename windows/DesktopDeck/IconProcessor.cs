using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DesktopDeck;

public static class IconProcessor {
    public static byte[] ConvertFile(string path) {
        bool shell = Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk" or ".url" or ".rdp";
        if (!shell && new FileInfo(path).Length > 64 * 1024 * 1024)
            throw new InvalidDataException("Исходный файл превышает 64 МиБ.");
        using var source = shell ? ShellIcon(path) : Image.FromFile(path);
        if (source.Width > 16384 || source.Height > 16384)
            throw new InvalidDataException("Слишком большое разрешение изображения.");
        using var resized = new Bitmap(96, 96);
        using (var g = Graphics.FromImage(resized)) {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float scale = Math.Min(96f / source.Width, 96f / source.Height);
            float w = source.Width * scale, h = source.Height * scale;
            g.DrawImage(source, (96 - w) / 2, (96 - h) / 2, w, h);
        }
        using var output = new MemoryStream();
        resized.Save(output, System.Drawing.Imaging.ImageFormat.Png);
        var bytes = output.ToArray();
        if (bytes.Length > 24576)
            throw new InvalidDataException("Иконка после сжатия превышает 24 КиБ.");
        return bytes;
    }
    static Bitmap ShellIcon(string path) {
        var info = new ShellFileInfo();
        if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<ShellFileInfo>(), 0x100) == IntPtr.Zero || info.Icon == IntPtr.Zero)
            throw new IOException("Иконка приложения недоступна");
        try {
            using var icon = Icon.FromHandle(info.Icon);
            return icon.ToBitmap();
        } finally { DestroyIcon(info.Icon); }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ShellFileInfo {
        public IntPtr Icon; public int Index; public uint Attributes; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfo(string path, uint attributes, ref ShellFileInfo info, uint size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
}
