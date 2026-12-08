using System.Text;
using System.Text.Json;
using DesktopDeck;

int passed = 0;
await Test("partial reads and multiple frames", async () => {
    var wire = Wire("{\"v\":1,\"type\":\"ping\",\"id\":\"a\",\"payload\":\"Привет\"}\n{\"v\":1,\"type\":\"pong\",\"id\":\"b\"}\n", 1);
    using var first = await wire.ReadAsync(default);
    using var second = await wire.ReadAsync(default);
    Check(first.RootElement.GetProperty("payload").GetString() == "Привет");
    Check(second.RootElement.GetProperty("id").GetString() == "b");
});
await Test("coalesced frames retained", async () => {
    var wire = Wire("{\"v\":1,\"type\":\"a\",\"id\":\"1\"}\n{\"v\":1,\"type\":\"b\",\"id\":\"2\"}\n", 8192);
    using var a = await wire.ReadAsync(default); using var b = await wire.ReadAsync(default);
    Check(b.RootElement.GetProperty("id").GetString() == "2");
});
await Reject<JsonException>("malformed JSON", "oops\n");
await Reject<InvalidDataException>("wrong protocol", "{\"v\":2,\"type\":\"ping\",\"id\":\"x\"}\n");
await Reject<InvalidDataException>("array envelope", "[]\n");
await Reject<InvalidDataException>("empty ID", "{\"v\":1,\"type\":\"ping\",\"id\":\"\"}\n");
await Reject<EndOfStreamException>("truncated frame", "{\"v\":1}");
await Reject<InvalidDataException>("oversized incoming", new string('x', Ndjson.MaxBytes + 1) + "\n");
await Test("invalid UTF8", async () => {
    try { await new Ndjson(new MemoryStream(new byte[] { 0xff, 10 })).ReadAsync(default); throw new Exception("Accepted invalid UTF8"); }
    catch (DecoderFallbackException) { }
});
await Test("writer roundtrip and escaped newline", async () => {
    using var stream = new MemoryStream(); var wire = new Ndjson(stream);
    await wire.WriteAsync(new { v = 1, type = "ping", id = "1", payload = "a\nb" }, default);
    stream.Position = 0; using var read = await wire.ReadAsync(default);
    Check(read.RootElement.GetProperty("payload").GetString() == "a\nb");
});
await Test("oversized outgoing", async () => {
    try { await new Ndjson(new MemoryStream()).WriteAsync(new { text = new string('x', Ndjson.MaxBytes) }, default); throw new Exception("Accepted oversized outgoing"); }
    catch (InvalidDataException) { }
});
await Test("read cancellation", async () => {
    using var stop = new CancellationTokenSource(); stop.Cancel();
    try { await Wire("{}\n", 1).ReadAsync(stop.Token); throw new Exception("Cancellation ignored"); }
    catch (OperationCanceledException) { }
});
Console.WriteLine($"PASS {passed} protocol tests. No physical Android/USB coverage claimed.");
return;

static Ndjson Wire(string input, int chunk = 8192) => new(new ChunkStream(Encoding.UTF8.GetBytes(input), chunk));
static void Check(bool value) { if (!value) throw new Exception("Assertion failed"); }
async Task Test(string name, Func<Task> action) { await action(); passed++; Console.WriteLine("PASS " + name); }
async Task Reject<T>(string name, string input) where T : Exception => await Test(name, async () => {
    try { using var result = await Wire(input).ReadAsync(default); throw new Exception("Invalid input accepted"); }
    catch (T) { }
});
sealed class ChunkStream(byte[] bytes, int chunk) : MemoryStream(bytes)
{
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        => base.ReadAsync(buffer[..Math.Min(buffer.Length, chunk)], cancellationToken);
}
