using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DesktopDeck;

public sealed class SystemMetrics : IDisposable {
    ulong lastIdle, lastTotal;
    readonly CpuUtility utility = new();
    public Dictionary<string, object?> Sample(bool cpu, bool ram, bool frequency = false, bool useUtility = true) {
        var result = new Dictionary<string, object?> { ["cpu"] = null, ["cpuGhz"] = null, ["cpuTemperature"] = null, ["gpu"] = null, ["gpuTemperature"] = null, ["ramUsed"] = null, ["ramTotal"] = null };
        if (cpu && GetSystemTimes(out ulong idle, out ulong kernel, out ulong user)) {
            ulong total = kernel + user;
            if (lastTotal != 0 && total > lastTotal)
                result["cpu"] = Math.Round(Math.Clamp(100.0 * (1 - (double)(idle - lastIdle) / (total - lastTotal)), 0, 100), 1);
            lastIdle = idle;
            lastTotal = total;
        } else {
            lastIdle = 0;
            lastTotal = 0;
        }
        if (cpu && useUtility) {
            var value = utility.Sample();
            if (value.HasValue)
                result["cpu"] = value.Value;
        } else
            utility.Reset();
        if (frequency) {
            var powers = new ProcessorPower[Environment.ProcessorCount];
            if (CallNtPowerInformation(11, IntPtr.Zero, 0, powers, (uint)(powers.Length * Marshal.SizeOf<ProcessorPower>())) == 0)
                result["cpuGhz"] = Math.Round(powers.Average(x => (double)x.CurrentMhz) / 1000.0, 2);
        }
        if (ram) {
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (GlobalMemoryStatusEx(ref memory)) {
                result["ramUsed"] = Math.Round((memory.TotalPhys - memory.AvailPhys) / 1073741824.0, 1);
                result["ramTotal"] = Math.Round(memory.TotalPhys / 1073741824.0, 1);
            }
        }
        return result;
    }
    public void Dispose() {
        utility.Dispose();
        lastIdle = lastTotal = 0;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessorPower {
        public uint Number, MaxMhz, CurrentMhz, MhzLimit, MaxIdleState, CurrentIdleState;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus {
        public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
    }
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);
    [DllImport("powrprof.dll")] static extern uint CallNtPowerInformation(int level, IntPtr input, uint inputSize, [Out] ProcessorPower[] output, uint outputSize);
}

public static class ActionEngine {
    public static void Execute(DeckAction action) {
        action.Validate();
        if (action.Kind == "media") {
            byte key = action.Target switch {
                "previous" => 0xB1,
                "next" => 0xB0,
                "stop" => 0xB2,
                _ => 0xB3
            };
            keybd_event(key, 0, 0, UIntPtr.Zero);
            keybd_event(key, 0, 2, UIntPtr.Zero);
            return;
        }
        if (action.Kind == "lock") {
            if (!LockWorkStation())
                throw new IOException("Не удалось заблокировать Windows.");
            return;
        }
        if (action.ActivateExisting && Path.GetExtension(action.Target).Equals(".exe", StringComparison.OrdinalIgnoreCase)) {
            foreach (var candidate in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(action.Target))) {
                using (candidate)
                    try {
                        if (candidate.MainWindowHandle != IntPtr.Zero && (!Path.IsPathFullyQualified(action.Target) || string.Equals(candidate.MainModule?.FileName, action.Target, StringComparison.OrdinalIgnoreCase))) {
                            ShowWindow(candidate.MainWindowHandle, 9);
                            SetForegroundWindow(candidate.MainWindowHandle);
                            return;
                        }
                    } catch (System.ComponentModel.Win32Exception) { }
            }
        }
        var start = new ProcessStartInfo { FileName = action.Target, Arguments = action.Arguments, UseShellExecute = !action.Hidden, CreateNoWindow = action.Hidden, WindowStyle = action.Hidden ? ProcessWindowStyle.Hidden : ProcessWindowStyle.Normal };
        if (action.WorkingDirectory.Length > 0)
            start.WorkingDirectory = action.WorkingDirectory;
        if (action.Kind == "script") {
            start.UseShellExecute = false;
            start.Arguments = "";
            string ext = Path.GetExtension(action.Target).ToLowerInvariant();
            if (ext == ".ps1") {
                start.FileName = "powershell.exe";
                start.Arguments = "-NoProfile -File \"" + action.Target + "\" " + action.Arguments;
            } else if (ext == ".py") {
                start.FileName = "python.exe";
                start.Arguments = "\"" + action.Target + "\" " + action.Arguments;
            } else if (ext is ".bat" or ".cmd") {
                start.FileName = "cmd.exe";
                start.Arguments = "/d /s /c \"\"" + action.Target + "\" " + action.Arguments + "\"";
            } else
                start.FileName = action.Target;
            if (ext is not (".ps1" or ".py" or ".bat" or ".cmd"))
                start.Arguments = action.Arguments;
        }
        using var process = Process.Start(start);
        if (process == null && !start.UseShellExecute)
            throw new IOException("Не удалось запустить действие.");
    }
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
}

// Endpoint activation follows documented Core Audio vtable order. Every operation rebinds
// to the current default device, so an unplug/default-device change cannot leave a stale RCW.
public static partial class CoreAudio {
    public static (float Volume, bool Muted)? Read(bool microphone = false) => With(microphone, endpoint => { endpoint.GetMasterVolumeLevelScalar(out float level); endpoint.GetMute(out bool mute); return (level, mute); });
    public static void Set(float? volume = null, bool? muted = null, bool microphone = false)
        => With(microphone, endpoint => { var context = Guid.Empty; if (volume.HasValue) endpoint.SetMasterVolumeLevelScalar(Math.Clamp(volume.Value, 0, 1), ref context); if (muted.HasValue) endpoint.SetMute(muted.Value, ref context); return true; });
    static T With<T>(bool microphone, Func<IAudioEndpointVolume, T> action) {
        var enumerator = (IMMDeviceEnumerator)AudioInterop.CreateDeviceEnumerator();
        IMMDevice? device = null;
        object? value = null;
        try {
            enumerator.GetDefaultAudioEndpoint(microphone ? 1 : 0, microphone ? 2 : 1, out device);
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 23, IntPtr.Zero, out value);
            return action((IAudioEndpointVolume)value);
        } finally { if (value != null) Marshal.ReleaseComObject(value); if (device != null) Marshal.ReleaseComObject(device); Marshal.ReleaseComObject(enumerator); }
    }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator {
        void EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        void RegisterEndpointNotificationCallback(IDeviceNotification callback);
        void UnregisterEndpointNotificationCallback(IDeviceNotification callback);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice {
        void Activate(ref Guid iid, int context, IntPtr activation, [MarshalAs(UnmanagedType.IUnknown)] out object value);
    }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume {
        void RegisterControlChangeNotify(IVolumeNotification notify); void UnregisterControlChangeNotify(IVolumeNotification notify);
        void GetChannelCount(out uint count); void SetMasterVolumeLevel(float level, ref Guid context);
        void SetMasterVolumeLevelScalar(float level, ref Guid context); void GetMasterVolumeLevel(out float level);
        void GetMasterVolumeLevelScalar(out float level); void SetChannelVolumeLevel(uint channel, float level, ref Guid context);
        void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context); void GetChannelVolumeLevel(uint channel, out float level);
        void GetChannelVolumeLevelScalar(uint channel, out float level); void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
