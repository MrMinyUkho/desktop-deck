using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DesktopDeck;

/// <summary>Core Audio session list driven by session creation/state notifications.
/// Default endpoint ID is checked at most once per five seconds, and only when requested.</summary>
public sealed class AudioSessions : IDisposable {
    readonly object gate = new();
    readonly List<Entry> entries = [];
    readonly Notification notification;
    IManager? manager;
    string deviceId = "";
    long nextDeviceCheck;
    volatile bool dirty = true;
    public int EnumeratedCount {
        get; private set;
    }
    public int SkippedCount {
        get; private set;
    }
    public string LastFailure { get; private set; } = "";
    public bool IncludeIcons { get; set; } = true;
    sealed record Entry(IControl Control, string Name, Events Callback, string IconId);
    readonly AssetCatalog assets;
    readonly Dictionary<string, string> iconPaths = new(StringComparer.OrdinalIgnoreCase);
    public AudioSessions(AssetCatalog? assets = null) {
        this.assets = assets ?? new();
        notification = new Notification(() => dirty = true);
    }
    public List<SessionInfo> Snapshot() {
        lock (gate) {
            Ensure();
            var result = new List<SessionInfo>();
            foreach (var entry in entries) {
                try {
                    entry.Control.GetState(out int state);
                    if (state == 2)
                        continue;
                    var volume = (IVolume)entry.Control;
                    volume.GetMasterVolume(out float level);
                    volume.GetMute(out bool muted);
                    result.Add(new(entry.Name, level * 100, muted, IncludeIcons ? entry.IconId : ""));
                } catch (COMException) { dirty = true; }
            }
            return result.GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase).Select(g => new SessionInfo(g.Key, g.Max(s => s.Volume), g.All(s => s.Muted), g.Select(s => s.IconId).FirstOrDefault(id => id.Length > 0) ?? "")).OrderBy(s => s.Name).Take(16).ToList();
        }
    }
    public void Set(string processName, float volume) {
        lock (gate) {
            Ensure();
            bool found = false;
            var context = Guid.Empty;
            foreach (var entry in entries)
            if (entry.Name.Equals(processName, StringComparison.OrdinalIgnoreCase)) {
                ((IVolume)entry.Control).SetMasterVolume(Math.Clamp(volume, 0, 100) / 100, ref context);
                found = true;
            }
            if (!found)
                throw new IOException("Аудиосессия приложения отсутствует.");
        }
    }
    public void SetMuted(string processName, bool muted) {
        lock (gate) {
            Ensure();
            bool found = false;
            var context = Guid.Empty;
            foreach (var entry in entries)
            if (entry.Name.Equals(processName, StringComparison.OrdinalIgnoreCase)) {
                ((IVolume)entry.Control).SetMute(muted, ref context);
                found = true;
            }
            if (!found)
                throw new IOException("Аудиосессия приложения отсутствует.");
        }
    }
    void Ensure() {
        if (Environment.TickCount64 >= nextDeviceCheck || manager == null) {
            nextDeviceCheck = Environment.TickCount64 + 5000;
            var enumerator = (IEnum)AudioInterop.CreateDeviceEnumerator();
            IDevice? device = null;
            try {
                enumerator.GetDefaultAudioEndpoint(0, 1, out device);
                device.GetId(out string id);
                if (id != deviceId || manager == null) {
                    Release();
                    deviceId = id;
                    var iid = typeof(IManager).GUID;
                    device.Activate(ref iid, 23, IntPtr.Zero, out object value);
                    manager = (IManager)value;
                    manager.RegisterSessionNotification(notification);
                    dirty = true;
                }
            } finally { if (device != null) Marshal.ReleaseComObject(device); Marshal.ReleaseComObject(enumerator); }
        }
        if (!dirty || manager == null)
            return;
        foreach (var entry in entries) {
            try {
                entry.Control.UnregisterAudioSessionNotification(entry.Callback);
            } catch (COMException) { }
            Marshal.ReleaseComObject(entry.Control);
        }
        entries.Clear();
        manager.GetSessionEnumerator(out var sessions);
        try {
            sessions.GetCount(out int count);
            EnumeratedCount = count;
            SkippedCount = 0;
            LastFailure = "";
            for (int i = 0; i < Math.Min(count, 128); i++) {
                sessions.GetSession(i, out var control);
                try {
                    control.GetProcessId(out uint pid);
                    control.GetState(out int state);
                    if (state == 2) {
                        Marshal.ReleaseComObject(control);
                        continue;
                    }
                    string name = "System sounds", iconPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "SndVol.exe");
                    if (pid != 0)
                        try {
                            using var process = Process.GetProcessById((int)pid);
                            name = process.ProcessName;
                            try {
                                iconPath = process.MainModule?.FileName ?? "";
                            } catch (System.ComponentModel.Win32Exception) { iconPath = ""; }
                        } catch (ArgumentException) { Marshal.ReleaseComObject(control); continue; }
                    var callback = new Events(() => dirty = true);
                    control.RegisterAudioSessionNotification(callback);
                    entries.Add(new(control, name, callback, IncludeIcons ? IconFor(iconPath) : ""));
                } catch (Exception e) { SkippedCount++; LastFailure = e.GetType().Name + " 0x" + e.HResult.ToString("X8"); Marshal.ReleaseComObject(control); }
            }
            dirty = false;
        } finally { Marshal.ReleaseComObject(sessions); }
    }
    string IconFor(string path) {
        if (path.Length == 0)
            return "";
        if (iconPaths.TryGetValue(path, out var known))
            return known;
        if (iconPaths.Count >= 64)
            return "";
        string id = "";
        try {
            id = assets.Register(IconProcessor.ConvertFile(path));
        } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { }
        iconPaths[path] = id;
        return id;
    }
    void Release() {
        foreach (var entry in entries) {
            try {
                entry.Control.UnregisterAudioSessionNotification(entry.Callback);
            } catch (COMException) { }
            Marshal.ReleaseComObject(entry.Control);
        }
        entries.Clear();
        if (manager != null) {
            try {
                manager.UnregisterSessionNotification(notification);
            } catch (COMException) { }
            Marshal.ReleaseComObject(manager);
            manager = null;
        }
    }
    public void Dispose() {
        lock (gate)
            Release();
    }
    public void Suspend() {
        lock (gate) {
            Release();
            deviceId = "";
            dirty = true;
        }
    }
    public sealed record SessionInfo(string Name, float Volume, bool Muted, string IconId = "");
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    sealed class Notification(Action changed) : INotification {
        public int OnSessionCreated(IControl control) {
            changed();
            return 0;
        }
    }
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    sealed class Events(Action changed) : IEvents {
        public int OnDisplayNameChanged(string name, ref Guid context) {
            return 0;
        }
        public int OnIconPathChanged(string path, ref Guid context) {
            return 0;
        }
        public int OnSimpleVolumeChanged(float volume, bool muted, ref Guid context) {
            return 0;
        }
        public int OnChannelVolumeChanged(uint count, IntPtr volumes, uint channel, ref Guid context) {
            return 0;
        }
        public int OnGroupingParamChanged(ref Guid grouping, ref Guid context) {
            return 0;
        }
        public int OnStateChanged(int state) {
            changed();
            return 0;
        }
        public int OnSessionDisconnected(int reason) {
            changed();
            return 0;
        }
    }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnum {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr devices); void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice {
        void Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object value); void OpenPropertyStore(int access, out IntPtr store); void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager {
        void GetAudioSessionControl(ref Guid session, uint flags, out IntPtr control); void GetSimpleAudioVolume(ref Guid session, uint flags, out IntPtr volume);
        void GetSessionEnumerator(out ISessions sessions); void RegisterSessionNotification(INotification notification); void UnregisterSessionNotification(INotification notification);
    }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions {
        void GetCount(out int count); void GetSession(int index, out IControl control);
    }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IControl {
        void GetState(out int state); void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name); void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path); void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        void GetGroupingParam(out Guid grouping); void SetGroupingParam(ref Guid grouping, ref Guid context);
        void RegisterAudioSessionNotification(IEvents events); void UnregisterAudioSessionNotification(IEvents events);
        void GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id); void GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id); void GetProcessId(out uint pid);
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume {
        void SetMasterVolume(float level, ref Guid context); void GetMasterVolume(out float level); void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
    [ComVisible(true), Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface INotification {
        [PreserveSig] int OnSessionCreated(IControl control);
    }
    [ComVisible(true), Guid("24918ACC-64B3-37C1-8CA9-74A66E9957A8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEvents {
        [PreserveSig] int OnDisplayNameChanged([MarshalAs(UnmanagedType.LPWStr)] string name, ref Guid context);
        [PreserveSig] int OnIconPathChanged([MarshalAs(UnmanagedType.LPWStr)] string path, ref Guid context);
        [PreserveSig] int OnSimpleVolumeChanged(float volume, [MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        [PreserveSig] int OnChannelVolumeChanged(uint count, IntPtr volumes, uint channel, ref Guid context);
        [PreserveSig] int OnGroupingParamChanged(ref Guid grouping, ref Guid context);
        [PreserveSig] int OnStateChanged(int state); [PreserveSig] int OnSessionDisconnected(int reason);
    }
}
