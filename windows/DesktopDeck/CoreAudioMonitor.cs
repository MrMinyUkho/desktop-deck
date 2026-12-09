using System.Runtime.InteropServices;

namespace DesktopDeck;

public static partial class CoreAudio {
    /// <summary>On-demand default endpoint bindings; volume state comes from Core Audio notifications.</summary>
    public sealed class Monitor : IDisposable {
        readonly object gate = new();
        readonly Binding render = new(false), capture = new(true);
        readonly DeviceNotification changes;
        IMMDeviceEnumerator? enumerator;
        public Monitor() {
            changes = new DeviceNotification((flow, role) => { if (flow < 0 || (flow == 0 && role == 1)) render.Dirty = true; if (flow < 0 || (flow == 1 && role == 2)) capture.Dirty = true; });
        }
        public (float Volume, bool Muted)? Read(bool microphone = false) {
            lock (gate) {
                try {
                    if (enumerator == null) {
                        var candidate = (IMMDeviceEnumerator)AudioInterop.CreateDeviceEnumerator();
                        try {
                            candidate.RegisterEndpointNotificationCallback(changes);
                            enumerator = candidate;
                        } catch { Marshal.ReleaseComObject(candidate); throw; }
                    }
                    var binding = microphone ? capture : render;
                    if (binding.Dirty || binding.Endpoint == null)
                        binding.Bind(enumerator);
                    var state = Volatile.Read(ref binding.State);
                    return state == null ? null : (state.Volume, state.Muted);
                } catch (COMException) { (microphone ? capture : render).Dirty = true; return null; }
            }
        }
        public void Retain(bool playback, bool microphone) {
            lock (gate) {
                if (!playback)
                    render.Release();
                if (!microphone)
                    capture.Release();
                if (!playback && !microphone && enumerator != null) {
                    try {
                        enumerator.UnregisterEndpointNotificationCallback(changes);
                    } catch (COMException) { }
                    Marshal.ReleaseComObject(enumerator);
                    enumerator = null;
                }
            }
        }
        public (float Volume, bool Muted)? ReadFresh(bool microphone = false) {
            lock (gate) {
                if (Read(microphone) == null)
                    return null;
                var binding = microphone ? capture : render;
                try {
                    var observed = Volatile.Read(ref binding.State);
                    binding.Endpoint!.GetMasterVolumeLevelScalar(out float level);
                    binding.Endpoint.GetMute(out bool muted);
                    Interlocked.CompareExchange(ref binding.State, new(level, muted), observed);
                    var latest = Volatile.Read(ref binding.State);
                    return latest == null ? null : (latest.Volume, latest.Muted);
                } catch (COMException) { binding.Dirty = true; return null; }
            }
        }
        public void Dispose() => Retain(false, false);
        sealed record StateValue(float Volume, bool Muted);
        sealed class Binding {
            readonly bool microphone;
            readonly object stateGate = new();
            VolumeNotification? callback;
            int generation;
            public volatile bool Dirty = true;
            public StateValue? State;
            public IAudioEndpointVolume? Endpoint;
            public Binding(bool microphone) {
                this.microphone = microphone;
            }
            public void Bind(IMMDeviceEnumerator enumerator) {
                Release();
                Dirty = false;
                int currentGeneration = generation;
                callback = new VolumeNotification(value => { lock (stateGate) { if (currentGeneration == generation) Volatile.Write(ref State, new(value.Volume, value.Muted)); } });
                IMMDevice? device = null;
                object? value = null;
                try {
                    enumerator.GetDefaultAudioEndpoint(microphone ? 1 : 0, microphone ? 2 : 1, out device);
                    var iid = typeof(IAudioEndpointVolume).GUID;
                    device.Activate(ref iid, 23, IntPtr.Zero, out value);
                    var endpoint = (IAudioEndpointVolume)value;
                    endpoint.GetMasterVolumeLevelScalar(out float level);
                    endpoint.GetMute(out bool muted);
                    Volatile.Write(ref State, new(level, muted));
                    endpoint.RegisterControlChangeNotify(callback);
                    Endpoint = endpoint;
                    value = null;
                    // Read once more after registration to close the initial snapshot/registration race.
                    var observed = Volatile.Read(ref State);
                    endpoint.GetMasterVolumeLevelScalar(out level);
                    endpoint.GetMute(out muted);
                    Interlocked.CompareExchange(ref State, new(level, muted), observed);
                } catch { Dirty = true; throw; } finally { if (value != null) Marshal.ReleaseComObject(value); if (device != null) Marshal.ReleaseComObject(device); }
            }
            public void Release() {
                lock (stateGate) {
                    generation++;
                    Volatile.Write(ref State, null);
                }
                if (Endpoint != null) {
                    try {
                        if (callback != null)
                            Endpoint.UnregisterControlChangeNotify(callback);
                    } catch (COMException) { }
                    Marshal.ReleaseComObject(Endpoint);
                    Endpoint = null;
                }
                callback = null;
                Dirty = true;
            }
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyKey {
        public Guid Format; public uint Id;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct NotificationData {
        public Guid Context; [MarshalAs(UnmanagedType.Bool)] public bool Muted; public float Volume; public uint Channels;
    }
    [ComVisible(true), Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IVolumeNotification {
        [PreserveSig] int OnNotify(IntPtr data);
    }
    [ComVisible(true), Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDeviceNotification {
        [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string id, uint state);
        [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string id);
        [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string? id);
        [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string id, PropertyKey key);
    }
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    sealed class VolumeNotification(Action<(float Volume, bool Muted)> changed) : IVolumeNotification {
        public int OnNotify(IntPtr data) {
            if (data != IntPtr.Zero) {
                var notification = Marshal.PtrToStructure<NotificationData>(data);
                changed((notification.Volume, notification.Muted));
            }
            return 0;
        }
    }
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    sealed class DeviceNotification(Action<int, int> changed) : IDeviceNotification {
        public int OnDeviceStateChanged(string id, uint state) {
            changed(-1, -1);
            return 0;
        }
        public int OnDeviceAdded(string id) {
            changed(-1, -1);
            return 0;
        }
        public int OnDeviceRemoved(string id) {
            changed(-1, -1);
            return 0;
        }
        public int OnDefaultDeviceChanged(int flow, int role, string? id) {
            changed(flow, role);
            return 0;
        }
        public int OnPropertyValueChanged(string id, PropertyKey key) => 0;
    }
}
