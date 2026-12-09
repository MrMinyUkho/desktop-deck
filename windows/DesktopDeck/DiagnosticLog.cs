using System.Text.Json;

namespace DesktopDeck;

public static class DiagnosticLog {
    static readonly object Sync = new();
    public static string DirectoryPath => Path.Combine(ProfileLocation.DirectoryPath, "logs");
    // Three files of at most 256 KiB; no telemetry samples, titles, paths or action arguments.
    public static void SaveTablet(string text) {
        lock (Sync)
            try {
                Directory.CreateDirectory(DirectoryPath);
                var path = Path.Combine(DirectoryPath, "tablet.jsonl");
                if (File.Exists(path))
                    File.Copy(path, path + ".previous", true);
                File.WriteAllText(path, text[..Math.Min(18000, text.Length)]);
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static void Write(string name, string detail = "") {
        lock (Sync)
            try {
                Directory.CreateDirectory(DirectoryPath);
                var path = Path.Combine(DirectoryPath, "desktopdeck.jsonl");
                if (File.Exists(path) && new FileInfo(path).Length > 260000) {
                    if (File.Exists(path + ".1"))
                        File.Move(path + ".1", path + ".2", true);
                    File.Move(path, path + ".1", true);
                }
                File.AppendAllText(path, JsonSerializer.Serialize(new {
                    time = DateTimeOffset.Now,
                    eventName = name,
                    detail = detail[..Math.Min(240, detail.Length)]
                }) + Environment.NewLine);
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
