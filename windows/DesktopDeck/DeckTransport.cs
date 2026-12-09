using System.Diagnostics;
using System.IO.Ports;
using System.Net.Sockets;

namespace DesktopDeck;

public abstract class DeckTransport : IAsyncDisposable {
    public abstract Stream Stream {
        get;
    }
    public abstract bool IsSerial {
        get;
    }
    public abstract ValueTask DisposeAsync();
    public static async Task<DeckTransport> Open(DeckSettings settings, CancellationToken token) {
        if (settings.ConnectionKind == "serial")
            return new UartDeckTransport(settings, token);
        if (settings.ConnectionKind == "wifi")
            return await TcpDeckTransport.Open(settings, token);
        return await AdbDeckTransport.Open(settings, token);
    }
}

public sealed class TcpDeckTransport : DeckTransport {
    readonly TcpClient client = new() { NoDelay = true };
    TcpDeckTransport() {
    }
    public override Stream Stream => client.GetStream();
    public override bool IsSerial => false;
    public new static async Task<DeckTransport> Open(DeckSettings settings, CancellationToken token) {
        var result = new TcpDeckTransport();
        try {
            if (string.IsNullOrWhiteSpace(settings.Host))
                throw new IOException("Укажите IP-адрес планшета");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(5000);
            try {
                await result.client.ConnectAsync(settings.Host, settings.TcpPort, deadline.Token);
            } catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new IOException("Планшет не отвечает: " + settings.Host + ":" + settings.TcpPort); }
            return result;
        } catch { await result.DisposeAsync(); throw; }
    }
    public override ValueTask DisposeAsync() {
        client.Dispose();
        return ValueTask.CompletedTask;
    }
}

public sealed class UartDeckTransport : DeckTransport {
    readonly SerialPort port;
    readonly CancellationTokenRegistration cancellation;
    public UartDeckTransport(DeckSettings settings, CancellationToken token) {
        port = new SerialPort(settings.ComPort, settings.BaudRate, Parity.None, 8, StopBits.One) { Handshake = Handshake.None, DtrEnable = false, RtsEnable = false, ReadTimeout = 15000, WriteTimeout = 5000 };
        try {
            port.Open();
            cancellation = token.Register(() => { try { port.Close(); } catch (IOException) { } });
        } catch { port.Dispose(); throw; }
    }
    public override Stream Stream => port.BaseStream;
    public override bool IsSerial => true;
    public override ValueTask DisposeAsync() {
        cancellation.Dispose();
        port.Dispose();
        return ValueTask.CompletedTask;
    }
}
public sealed class AdbDeckTransport : DeckTransport {
    readonly DeckSettings settings;
    readonly TcpClient client = new() { NoDelay = true };
    string? forwardedPort;
    AdbDeckTransport(DeckSettings settings) {
        this.settings = settings;
    }
    public override Stream Stream => client.GetStream();
    public override bool IsSerial => false;
    public new static async Task<DeckTransport> Open(DeckSettings settings, CancellationToken token) {
        var result = new AdbDeckTransport(settings);
        try {
            if (string.IsNullOrWhiteSpace(settings.Serial))
                throw new IOException("Выберите ADB serial");
            await Run(settings, token, "get-state");
            await Run(settings, token, "shell", "am", "start", "-n", "local.desktopdeck.probe/.DeckActivity");
            result.forwardedPort = (await Run(settings, token, "forward", "tcp:0", "tcp:8765")).Trim();
            if (!int.TryParse(result.forwardedPort, out int number) || number is < 1 or > 65535)
                throw new IOException("ADB forward failed");
            await result.client.ConnectAsync("127.0.0.1", number, token);
            return result;
        } catch { await result.DisposeAsync(); throw; }
    }
    public override async ValueTask DisposeAsync() {
        client.Dispose();
        if (forwardedPort != null && int.TryParse(forwardedPort, out _))
            try {
                await Run(settings, CancellationToken.None, "forward", "--remove", "tcp:" + forwardedPort);
            } catch { }
    }
    static async Task<string> Run(DeckSettings settings, CancellationToken token, params string[] arguments) {
        var start = new ProcessStartInfo(settings.AdbPath) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add("-s");
        start.ArgumentList.Add(settings.Serial);
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("ADB unavailable");
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(15000);
        try {
            await process.WaitForExitAsync(deadline.Token);
        } catch { try { process.Kill(true); } catch { } throw; }
        string text = await output, diagnostic = await error;
        if (process.ExitCode != 0)
            throw new IOException(diagnostic.Trim());
        return text.Trim();
    }
}
