using System.Diagnostics;
using System.Net.Sockets;
using DesktopDeck;

if (args.Length < 2)
{
    Console.WriteLine("Desktop Deck USB transport diagnostic (not the final tray application)\nUsage: DesktopDeck.TransportProbe <adb.exe> <serial> [roundTrips=1000] [connections=3] [holdSeconds=0]");
    return 2;
}
string adb = Path.GetFullPath(args[0]), serial = args[1];
int count = args.Length > 2 ? int.Parse(args[2]) : 1000;
int connections = args.Length > 3 ? int.Parse(args[3]) : 3;
int holdSeconds = args.Length > 4 ? int.Parse(args[4]) : 0;
if (count < 1 || connections < 1 || holdSeconds < 0) return 2;
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
string? port = null;
int tabletEvents = 0;
try
{
    await Adb("get-state");
    Console.WriteLine("MODEL: " + await Adb("shell", "getprop", "ro.product.model"));
    Console.WriteLine("ANDROID: " + await Adb("shell", "getprop", "ro.build.version.release"));
    Console.WriteLine("API: " + await Adb("shell", "getprop", "ro.build.version.sdk"));
    await Adb("shell", "am", "start", "-n", "local.desktopdeck.probe/.ProbeActivity");
    port = (await Adb("forward", "tcp:0", "tcp:8765")).Trim();
    if (!int.TryParse(port, out var portNumber) || portNumber is < 1 or > 65535)
        throw new InvalidDataException("ADB did not allocate a valid local port");
    var latencies = new List<double>();
    for (int connection = 0; connection < connections; connection++)
    {
        using var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync("127.0.0.1", portNumber, stop.Token);
        var wire = new Ndjson(client.GetStream());
        string hello = Guid.NewGuid().ToString("N");
        await wire.WriteAsync(new { v = 1, type = "hello", id = hello }, stop.Token);
        await Receive("hello_ack", hello);
        for (int i = 0; i < count; i++)
        {
            string id = Guid.NewGuid().ToString("N");
            var timer = Stopwatch.StartNew();
            await wire.WriteAsync(new { v = 1, type = "ping", id, payload = "Desktop Deck / Привет / " + i }, stop.Token);
            await Receive("pong", id, "Desktop Deck / Привет / " + i);
            latencies.Add(timer.Elapsed.TotalMilliseconds);
        }
        Console.WriteLine($"PASS connection {connection + 1}: {count} verified round trips");
        if (connection == connections - 1 && holdSeconds > 0)
        {
            Console.WriteLine($"Listening for tablet button events for {holdSeconds}s…");
            var until = Stopwatch.StartNew();
            while (until.Elapsed.TotalSeconds < holdSeconds)
            {
                var id = Guid.NewGuid().ToString("N");
                await wire.WriteAsync(new { v = 1, type = "ping", id }, stop.Token);
                await Receive("pong", id);
                await Task.Delay(1000, stop.Token);
            }
        }

        async Task Receive(string expectedType, string expectedId, string? payload = null)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            while (true)
            {
                using var frame = await wire.ReadAsync(timeout.Token);
                var root = frame.RootElement;
                string? type = root.GetProperty("type").GetString();
                string? id = root.GetProperty("id").GetString();
                if (type == "tablet_event")
                {
                    tabletEvents++;
                    Console.WriteLine("TABLET EVENT " + id);
                    await wire.WriteAsync(new { v = 1, type = "event_ack", id }, timeout.Token);
                    continue;
                }
                if (type != expectedType || id != expectedId) throw new InvalidDataException("Response mismatch: " + root);
                if (payload != null && root.GetProperty("payload").GetString() != payload)
                    throw new InvalidDataException("Echo payload mismatch");
                if (type == "hello_ack") Console.WriteLine("HANDSHAKE " + root);
                return;
            }
        }
    }
    latencies.Sort();
    Console.WriteLine($"PASS: {latencies.Count} round trips; p50={latencies[latencies.Count / 2]:F2}ms p95={latencies[(int)((latencies.Count - 1) * .95)]:F2}ms; tablet events={tabletEvents}");
    Console.WriteLine("Socket reconnect tested. Cable unplug/replug and Android restart require separate hardware checks.");
    return 0;
}
catch (Exception error) { Console.Error.WriteLine("FAIL: " + error.Message); return 1; }
finally
{
    if (port != null && int.TryParse(port, out _))
        try { await Adb("forward", "--remove", "tcp:" + port); }
        catch (Exception error) { Console.Error.WriteLine("Forward cleanup: " + error.Message); }
}

async Task<string> Adb(params string[] arguments)
{
    var start = new ProcessStartInfo(adb) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    start.ArgumentList.Add("-s"); start.ArgumentList.Add(serial);
    foreach (var argument in arguments) start.ArgumentList.Add(argument);
    using var process = Process.Start(start) ?? throw new IOException("Cannot start ADB");
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
    try { await process.WaitForExitAsync(deadline.Token); }
    catch { process.Kill(entireProcessTree: true); throw; }
    string result = await stdout, error = await stderr;
    if (process.ExitCode != 0) throw new IOException("ADB: " + error);
    return result.Trim();
}
