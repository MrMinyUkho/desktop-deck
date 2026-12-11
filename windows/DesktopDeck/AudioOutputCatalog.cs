using System.Runtime.InteropServices;
using static DesktopDeck.AudioOutputInterop;

namespace DesktopDeck;

public sealed record AudioOutputInfo(string Id, string Name, bool Selected);

public sealed class AudioOutputCatalog {
    readonly object gate = new();
    long nextRefresh;
    AudioOutputInfo[] cached = [];
    string lastFailure = "";
    public AudioOutputInfo[] Snapshot(bool refresh = false) {
        lock (gate) {
            if (!refresh && Environment.TickCount64 < nextRefresh) {
                return cached;
            }
            nextRefresh = Environment.TickCount64 + 10000;
            try {
                cached = Read();
                lastFailure = "";
            } catch (Exception error) when (error is COMException or InvalidCastException or InvalidComObjectException) {
                cached = [];
                string failure = error.GetType().Name + " " + error.HResult;
                if (failure != lastFailure) {
                    lastFailure = failure;
                    DiagnosticLog.Write("audio.outputs.error", failure);
                }
            }
            return cached;
        }
    }
    static AudioOutputInfo[] Read() {
        var enumerator = (Enumerator)AudioInterop.CreateDeviceEnumerator();
        Collection? devices = null;
        Device? selected = null;
        try {
            string selectedId = "";
            try {
                enumerator.GetDefaultAudioEndpoint(0, 1, out selected);
                selected.GetId(out selectedId);
            } catch (COMException) { }
            enumerator.EnumAudioEndpoints(0, 1, out devices);
            devices.GetCount(out uint count);
            var result = new List<AudioOutputInfo>();
            for (uint index = 0; index < Math.Min(count, 32); index++) {
                devices.Item(index, out var device);
                try {
                    device.GetId(out string id);
                    result.Add(new(id, FriendlyName(device), id == selectedId));
                } finally {
                    Marshal.ReleaseComObject(device);
                }
            }
            return result.ToArray();
        } finally {
            if (selected != null) {
                Marshal.ReleaseComObject(selected);
            }
            if (devices != null) {
                Marshal.ReleaseComObject(devices);
            }
            Marshal.ReleaseComObject(enumerator);
        }
    }
    static string FriendlyName(Device device) {
        device.OpenPropertyStore(0, out var properties);
        Variant value = default;
        try {
            var key = new PropertyKey { Format = new("A45C254E-DF1C-4EFD-8020-67D146A850E0"), Id = 14 };
            properties.GetValue(ref key, out value);
            string name = value.Type == 31 ? Marshal.PtrToStringUni(value.Value) ?? FeatureText.DefaultOutput : FeatureText.DefaultOutput;
            return name.Length <= 120 ? name : name[..120];
        } finally {
            PropVariantClear(ref value);
            Marshal.ReleaseComObject(properties);
        }
    }
    public void Select(string id) {
        lock (gate) {
            if (!Snapshot(true).Any(item => item.Id == id)) {
                throw new InvalidDataException(FeatureText.UnavailableOutput);
            }
            var policy = (Policy)Activator.CreateInstance(Type.GetTypeFromCLSID(
                new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9"), true)!)!;
            try {
                policy.SetDefaultEndpoint(id, 0);
                policy.SetDefaultEndpoint(id, 1);
            } finally {
                Marshal.ReleaseComObject(policy);
                nextRefresh = 0;
            }
        }
    }
}
