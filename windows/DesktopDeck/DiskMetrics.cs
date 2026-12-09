namespace DesktopDeck;

/// <summary>Capacity only: local fixed volumes, at most once per 30 seconds while visible.</summary>
public sealed class DiskMetrics {
    public sealed record DiskInfo(string Name, long TotalBytes, long FreeBytes) {
        public double TotalGiB => Math.Round(TotalBytes / 1073741824d, 1);
        public double FreeGiB => Math.Round(FreeBytes / 1073741824d, 1);
        public double UsedPercent => TotalBytes <= 0 ? 0 : Math.Round(Math.Clamp(100d * (1 - (double)FreeBytes / TotalBytes), 0, 100), 1);
    }
    long nextSample;
    DiskInfo[] cached = [];
    public IReadOnlyList<DiskInfo> Sample() {
        if (Environment.TickCount64 < nextSample)
            return cached;
        var disks = new List<DiskInfo>();
        foreach (var drive in DriveInfo.GetDrives()) {
            if (disks.Count == 16)
                break;
            try {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady && drive.TotalSize > 0)
                    disks.Add(new(drive.Name.TrimEnd('\\'), drive.TotalSize, drive.AvailableFreeSpace));
            } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { DiagnosticLog.Write("disk.read", e.GetType().Name); }
        }
        cached = disks.ToArray();
        nextSample = Environment.TickCount64 + 30000;
        return cached;
    }
}
