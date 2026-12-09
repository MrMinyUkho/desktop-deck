using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace DesktopDeck;

/// <summary>Windows GPU Engine counters, no graphics device/context or vendor driver loaded.
/// Utilization = busiest engine after summing its process instances, capped at 100%.</summary>
public sealed class GpuMetrics : IDisposable {
    IntPtr query, counter;
    bool sampled;
    public static List<AdapterInfo> Adapters() {
        var iid = typeof(IFactory).GUID;
        Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref iid, out var factory));
        var adapters = new List<AdapterInfo>();
        try {
            for (uint index = 0; index < 16; index++) {
                int hr = factory.EnumAdapters1(index, out var adapter);
                if (hr < 0)
                    break;
                try {
                    Marshal.ThrowExceptionForHR(adapter.GetDesc1(out var desc));
                    if ((desc.Flags & 2) == 0)
                        adapters.Add(new($"0x{unchecked((uint)desc.LuidHigh):x8}_0x{desc.LuidLow:x8}", desc.Description));
                } finally { Marshal.ReleaseComObject(adapter); }
            }
        } finally { Marshal.ReleaseComObject(factory); }
        return adapters;
    }
    public double? Sample(string adapterId) {
        if (query == IntPtr.Zero) {
            if (PdhOpenQueryW(null, UIntPtr.Zero, out query) != 0) {
                Dispose();
                return null;
            }
            if (PdhAddEnglishCounterW(query, @"\GPU Engine(*)\Utilization Percentage", UIntPtr.Zero, out counter) != 0) {
                Dispose();
                return null;
            }
        }
        if (PdhCollectQueryData(query) != 0)
            return null;
        if (!sampled) {
            sampled = true;
            return null;
        }
        uint bytes = 0, count = 0;
        const uint format = 0x200 | 0x8000;
        PdhGetFormattedCounterArrayW(counter, format, ref bytes, out count, IntPtr.Zero);
        if (bytes == 0 || bytes > 16 * 1024 * 1024)
            return null;
        var buffer = Marshal.AllocHGlobal((int)bytes);
        try {
            if (PdhGetFormattedCounterArrayW(counter, format, ref bytes, out count, buffer) != 0)
                return null;
            var engines = new Dictionary<string, double>();
            int stride = Marshal.SizeOf<CounterItem>();
            for (int i = 0; i < count; i++) {
                var item = Marshal.PtrToStructure<CounterItem>(IntPtr.Add(buffer, i * stride));
                if (item.Value.Status > 1 || !double.IsFinite(item.Value.Double))
                    continue;
                string name = Marshal.PtrToStringUni(item.Name) ?? "";
                if (!name.Contains("luid_" + adapterId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var match = Regex.Match(name, @"_phys_(\d+)_eng_(\d+)_");
                if (!match.Success)
                    continue;
                string key = match.Groups[1].Value + "/" + match.Groups[2].Value;
                engines[key] = engines.GetValueOrDefault(key) + Math.Max(0, item.Value.Double);
            }
            return engines.Count == 0 ? null : Math.Round(Math.Clamp(engines.Values.Max(), 0, 100), 1);
        } finally { Marshal.FreeHGlobal(buffer); }
    }
    public void Dispose() {
        if (query != IntPtr.Zero)
            PdhCloseQuery(query);
        query = counter = IntPtr.Zero;
        sampled = false;
    }
    public sealed record AdapterInfo(string Id, string Name) {
        public override string ToString() => Name;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct CounterValue {
        public uint Status; public double Double;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct CounterItem {
        public IntPtr Name; public CounterValue Value;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct AdapterDesc {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description; public uint Vendor, Device, SubSystem, Revision; public UIntPtr DedicatedVideo, DedicatedSystem, SharedSystem; public uint LuidLow; public int LuidHigh; public uint Flags;
    }
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string? source, UIntPtr data, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query, string path, UIntPtr data, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bytes, out uint count, IntPtr items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid, out IFactory factory);
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFactory {
        void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();
        void EnumAdapters(); void MakeWindowAssociation(); void GetWindowAssociation(); void CreateSwapChain(); void CreateSoftwareAdapter();
        [PreserveSig] int EnumAdapters1(uint index, out IAdapter adapter);
    }
    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAdapter {
        void SetPrivateData(); void SetPrivateDataInterface(); void GetPrivateData(); void GetParent();
        void EnumOutputs(); void GetDesc(); void CheckInterfaceSupport(); [PreserveSig] int GetDesc1(out AdapterDesc desc);
    }
}
