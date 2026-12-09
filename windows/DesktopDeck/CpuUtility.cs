using System.Runtime.InteropServices;

namespace DesktopDeck;

/// <summary>Frequency-aware Windows CPU utility; no per-process scans or external commands.</summary>
public sealed class CpuUtility : IDisposable {
    IntPtr query, counter;
    bool primed, failed;
    public double? Sample() {
        if (failed)
            return null;
        if (query == IntPtr.Zero) {
            if (PdhOpenQueryW(null, UIntPtr.Zero, out query) != 0 || PdhAddEnglishCounterW(query, @"\Processor Information(_Total)\% Processor Utility", UIntPtr.Zero, out counter) != 0) {
                Dispose();
                failed = true;
                return null;
            }
        }
        if (PdhCollectQueryData(query) != 0)
            return null;
        if (!primed) {
            primed = true;
            return null;
        }
        if (PdhGetFormattedCounterValue(counter, 0x200 | 0x8000, out _, out var value) != 0 || value.Status > 1 || !double.IsFinite(value.Value))
            return null;
        return Math.Round(Math.Clamp(value.Value, 0, 100), 1);
    }
    public void Reset() {
        if (query != IntPtr.Zero)
            PdhCloseQuery(query);
        query = counter = IntPtr.Zero;
        primed = false;
    }
    public void Dispose() => Reset();
    [StructLayout(LayoutKind.Sequential)]
    struct FormattedValue {
        public uint Status; public double Value;
    }
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source, UIntPtr data, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query, string path, UIntPtr data, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out FormattedValue value);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
}
