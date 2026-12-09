using System.Text;
using System.Text.Json;

namespace DesktopDeck;

public sealed class Ndjson(Stream stream)
{
    public const int MaxBytes = 65536;
    public int FrameLimit { get; set; } = MaxBytes;
    private readonly byte[] readBuffer = new byte[8192];
    private int offset, available;
    private readonly SemaphoreSlim writer = new(1, 1);
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions SerializerOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, MaxDepth = 16 };

    public async Task<JsonDocument> ReadAsync(CancellationToken cancellationToken)
    {
        using var frame = new MemoryStream();
        while (true)
        {
            if (offset == available)
            {
                available = await stream.ReadAsync(readBuffer, cancellationToken);
                offset = 0;
                if (available == 0) throw new EndOfStreamException("Incomplete or closed NDJSON stream");
            }
            byte value = readBuffer[offset++];
            if (value == 10)
            {
                var message = JsonDocument.Parse(StrictUtf8.GetString(frame.GetBuffer(), 0, (int)frame.Length),
                    new JsonDocumentOptions { MaxDepth = 16 });
                try
                {
                    var root = message.RootElement;
                    if (root.ValueKind != JsonValueKind.Object || root.GetProperty("v").GetInt32() != 1 ||
                        root.GetProperty("type").ValueKind != JsonValueKind.String ||
                        root.GetProperty("id").GetString() is not { Length: > 0 and <= 128 })
                        throw new InvalidDataException("Invalid message envelope");
                    return message;
                }
                catch { message.Dispose(); throw; }
            }
            if (frame.Length >= FrameLimit) throw new InvalidDataException("NDJSON frame exceeds 64 KiB");
            frame.WriteByte(value);
        }
    }

    public async Task WriteAsync(object message, CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, SerializerOptions);
        if (bytes.Length > FrameLimit) throw new InvalidDataException("NDJSON frame exceeds 64 KiB");
        await writer.WaitAsync(cancellationToken);
        try
        {
            await stream.WriteAsync(bytes, cancellationToken);
            await stream.WriteAsync(new byte[] { 10 }, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        finally { writer.Release(); }
    }
}
