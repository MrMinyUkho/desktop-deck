using System.Text.Json;

namespace DesktopDeck;

public abstract record DeckPacket(string Type, string Id) {
    public int V => 1;
    public abstract string PacketClass {
        get;
    }
}
public sealed record AssetsManifestPacket(string Id, string[] Icons) : DeckPacket("resources", Id) {
    public override string PacketClass => "assets";
}
public sealed record AssetPacket(string Id, string Data) : DeckPacket("icon", Id) {
    public override string PacketClass => "assets";
}
public sealed record ModuleDefinition(string Id, string ScreenId, string Kind, string Label);
public sealed record ModulesPacket(string Id, long Revision, string DefaultScreenId, int Part, int Parts, ModuleDefinition[] Modules) : DeckPacket("modules", Id) {
    public override string PacketClass => "modules";
}
public sealed record PeerCapabilities(bool Layout, bool Assets, bool Diagnostics, int MaxFrameBytes, bool Features = false) {
    public static PeerCapabilities Read(JsonElement hello, bool serial) {
        bool layout = !serial, assets = !serial, diagnostics = !serial;
        int max = serial ? 8192 : Ndjson.MaxBytes;
        if (hello.TryGetProperty("capabilities", out var cap)) {
            if (cap.TryGetProperty("modules", out var modules) && !modules.GetBoolean())
                throw new InvalidDataException("Peer does not support Modules");
            if (cap.TryGetProperty("layout", out var l))
                layout = l.GetBoolean();
            if (cap.TryGetProperty("assets", out var a))
                assets = a.GetBoolean();
            if (cap.TryGetProperty("diagnostics", out var d))
                diagnostics = d.GetBoolean();
            if (cap.TryGetProperty("maxFrameBytes", out var m))
                max = m.GetInt32();
        }
        if (max is < 1024 or > Ndjson.MaxBytes)
            throw new InvalidDataException("Unsupported peer frame limit");
        return new(layout, assets && max >= 49152, diagnostics, max, hello.TryGetProperty("capabilities", out var c) && c.TryGetProperty(FeatureContract.Capability, out var feature) && feature.GetBoolean());
    }
}
public static class ModuleProtocol {
    public static IEnumerable<ModulesPacket> Configuration(DeckConfig config, int maxFrameBytes = Ndjson.MaxBytes) {
        var modules = config.Screens.SelectMany(s => s.Widgets.Select(w => new ModuleDefinition(w.Id, s.Id, w.Type, w.Label))).ToArray();
        int batch = maxFrameBytes < 4096 ? 1 : 4;
        int parts = (modules.Length + batch - 1) / batch;
        for (int part = 0; part < parts; part++)
            yield return new("modules_" + config.Revision + "_" + part, config.Revision, config.DefaultScreenId, part, parts, modules.Skip(part * batch).Take(batch).ToArray());
    }
}
public sealed class AssetCatalog {
    readonly Dictionary<string, string> data = [];
    readonly object gate = new();
    public string Register(byte[] png) {
        if (png.Length < 33 || !png.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) || png.Length > 24576)
            throw new InvalidDataException("Asset exceeds 24 KiB");
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(png)).ToLowerInvariant();
        lock (gate) {
            if (data.ContainsKey(hash))
                return hash;
            if (data.Count >= 64)
                return "";
            data[hash] = Convert.ToBase64String(png);
            return hash;
        }
    }
    public bool TryGet(string hash, out string encoded) {
        lock (gate)
            return data.TryGetValue(hash, out encoded!);
    }
}
public sealed class AssetSender(HashSet<string> cached) {
    readonly HashSet<string> declared = [];
    public async Task Synchronize(Ndjson wire, DeckConfig config, AssetCatalog catalog, IEnumerable<string> dynamicIds, PeerCapabilities peer, CancellationToken token) {
        if (!peer.Assets)
            return;
        var desired = new Dictionary<string, string>(config.Icons);
        foreach (var id in dynamicIds.Distinct())
        if (desired.Count < 64 && catalog.TryGet(id, out var data))
            desired[id] = data;
        if (!declared.SetEquals(desired.Keys)) {
            await wire.WriteAsync(new AssetsManifestPacket(Guid.NewGuid().ToString("N"), desired.Keys.ToArray()), token);
            cached.IntersectWith(desired.Keys);
            declared.Clear();
            declared.UnionWith(desired.Keys);
        }
        foreach (var asset in desired)
        if (!cached.Contains(asset.Key)) {
            await wire.WriteAsync(new AssetPacket(asset.Key, asset.Value), token);
            cached.Add(asset.Key);
        }
    }
}
