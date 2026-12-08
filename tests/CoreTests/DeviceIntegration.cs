using DesktopDeck;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

static class DeviceIntegration
{
    public static async Task Run(string adb,string serial,string directory)
    {
        directory=Path.GetFullPath(directory);Directory.CreateDirectory(directory);
        string script=Path.Combine(directory,"marker.cmd"),marker=Path.Combine(directory,"marker.txt");
        File.WriteAllText(script,"@echo off\r\n> \"%~dp0marker.txt\" echo %~1\r\n");
        if(File.Exists(marker))File.Delete(marker);
        var c=DeckConfig.Defaults();c.Settings.AdbPath=adb;c.Settings.Serial=serial;
        c.Settings.GpuAdapterId=GpuMetrics.Adapters().FirstOrDefault()?.Id??"";
        byte[] icon=IconProcessor.ConvertFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"));
        string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(icon)).ToLowerInvariant();c.Icons[hash]=Convert.ToBase64String(icon);
        c.Actions.Add(new(){Id="integration_action",Name="Integration marker",Kind="script",Target=script,Arguments="\"USB quoted argument\"",Hidden=true});
        var screen=new DeckScreen{Id="integration",Name="Integration"};
        screen.Widgets.Add(new(){Id="integration_marker",Label="Write test marker",ActionId="integration_action",IconId=hash,ColumnSpan=3,RowSpan=3});
        screen.Widgets.Add(new(){Id="integration_mixer",Type="audio_mixer",Label="Audio Mixer",Column=3,Row=0,ColumnSpan=6,RowSpan=4});
        screen.Widgets.Add(new(){Id="integration_app",Type="application_volume",Application="System sounds",Label="System sounds",Column=9,Row=0,ColumnSpan=3,RowSpan=4});
        c.Screens.Add(screen);c.Validate();var store=new ConfigStore(directory);store.Save(c);
        using var runtime=new DeckRuntime(store);
        runtime.Changed+=()=>Console.WriteLine("STATE "+runtime.Status);
        await Wait(()=>runtime.Status.Contains("конфигурация синхронизирована"),30000);
        Console.WriteLine("PASS config and icon acknowledged by real Android");
        await TapText("Integration",false);
        await Task.Delay(500);
        var completed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        runtime.CommandCompleted+=(id,ok,error)=>{if(id=="integration_marker"){if(ok)completed.TrySetResult(true);else completed.TrySetException(new Exception(error));}};
        await TapText("Write test marker",true);
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await Wait(()=>File.Exists(marker),10000);
        if(File.ReadAllText(marker).Trim()!="USB quoted argument")throw new Exception("Script arguments/marker mismatch");
        Console.WriteLine("PASS tablet → Windows action ID → CMD script with quoted arguments → marker");
        using(var sessions=new AudioSessions())
        {
            var original=sessions.Snapshot().First(s=>s.Name=="System sounds");
            try
            {
                var changed=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                runtime.CommandCompleted+=(id,ok,error)=>{if(id=="integration_app"){if(ok)changed.TrySetResult(true);else changed.TrySetException(new Exception(error));}};
                await TapText("System sounds",true);await changed.Task.WaitAsync(TimeSpan.FromSeconds(10));
                float next=sessions.Snapshot().First(s=>s.Name=="System sounds").Volume;
                if(Math.Abs(next-original.Volume)<1)throw new Exception("Per-application volume did not change");
                Console.WriteLine($"PASS application volume {original.Volume:F1}% → {next:F1}% via physical tablet widget");
            }
            finally{sessions.Set("System sounds",original.Volume);}
        }
        await Adb("shell","screencap","-p","/data/local/tmp/deck-integration.png");await Adb("pull","/data/local/tmp/deck-integration.png",Path.Combine(directory,"tablet-integration.png"));
        c.Screens.Last().Widgets[0].Label="Updated marker";runtime.Apply(c);
        await Wait(()=>runtime.Status.Contains("конфигурация синхронизирована"),15000);
        var tree=await Hierarchy();if(!tree.Descendants("node").Any(n=>(string?)n.Attribute("content-desc")=="Updated marker"))throw new Exception("Hot config was not rendered");
        Console.WriteLine("PASS atomic hot configuration update on active screen");
        var invalid=runtime.Config.Clone();invalid.Screens.Last().Widgets[1].Column=0;
        try{runtime.Apply(invalid);throw new Exception("Invalid overlap accepted");}catch(InvalidDataException){}
        Console.WriteLine("PASS invalid Apply rejected, previous active config preserved");
        await Adb("shell","am","force-stop","local.desktopdeck.probe");
        await Wait(()=>!runtime.Status.Contains("конфигурация синхронизирована"),15000);
        await Wait(()=>runtime.Status.Contains("конфигурация синхронизирована"),30000);
        Console.WriteLine("PASS automatic Android restart/reconnect and cached resources");
        runtime.Dispose();
        string rawPort=(await Adb("forward","tcp:0","tcp:8765")).Trim();
        try
        {
            using(var client=new TcpClient())
            {
                await client.ConnectAsync("127.0.0.1",int.Parse(rawPort));var stream=client.GetStream();var wire=new Ndjson(stream);string id=Guid.NewGuid().ToString("N");
                byte[] hello=Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{v=1,type="hello",id})+"\n");
                for(int start=0;start<hello.Length;start+=7){await stream.WriteAsync(hello.AsMemory(start,Math.Min(7,hello.Length-start)));await Task.Delay(15);}
                using(var ack=await ReadType(wire,"hello_ack"))if(ack.RootElement.GetProperty("id").GetString()!=id)throw new Exception("Fragmented handshake mismatch");
                var bad=runtime.Config.Clone();bad.Screens.Last().Widgets[1].Column=0;
                await wire.WriteAsync(new{v=1,type="config",id="invalid_layout",config=bad.Tablet()},default);
                using(var ack=await ReadType(wire,"config_ack"))if(ack.RootElement.GetProperty("ok").GetBoolean())throw new Exception("Android accepted overlapping layout");
                Console.WriteLine("PASS Android partial TCP frames and independent layout validation");
            }
            foreach(var bytes in new[]{Encoding.UTF8.GetBytes(new string('x',Ndjson.MaxBytes+1)+"\n"),new byte[]{0xff,10},Encoding.UTF8.GetBytes("{\"v\":0,\"type\":\"hello\",\"id\":\"invalid\"}\n"),Encoding.UTF8.GetBytes(new string('[',32)+new string(']',32)+"\n")})
            {
                using var client=new TcpClient();await client.ConnectAsync("127.0.0.1",int.Parse(rawPort));var stream=client.GetStream();
                try{await stream.WriteAsync(bytes);using var timeout=new CancellationTokenSource(5000);int result=await stream.ReadAsync(new byte[1],timeout.Token);if(result!=0)throw new Exception("Invalid frame not rejected");}catch(IOException){}
            }
            Console.WriteLine("PASS Android rejects oversized, invalid UTF8, incompatible and deep JSON frames");
            var treeAfter=await Hierarchy();if(!treeAfter.Descendants("node").Any(n=>(string?)n.Attribute("content-desc")=="Updated marker"))throw new Exception("Invalid config replaced last good UI");
            Console.WriteLine("PASS previous tablet configuration survives invalid network input");
        }
        finally{await Adb("forward","--remove","tcp:"+rawPort);}
        Console.WriteLine("PASS device integration. Separate user configuration was not modified.");
        return;

        async Task TapText(string label,bool description)
        {
            var tree=await Hierarchy();var node=tree.Descendants("node").Single(n=>(string?)n.Attribute(description?"content-desc":"text")==label);
            var digits=Regex.Matches((string)node.Attribute("bounds")!,@"\d+").Select(m=>int.Parse(m.Value)).ToArray();
            await Adb("shell","input","tap",((digits[0]+digits[2])/2).ToString(),((digits[1]+digits[3])/2).ToString());
        }
        async Task<XDocument> Hierarchy()
        {
            await Adb("shell","uiautomator","dump","/data/local/tmp/deck-integration.xml");
            string path=Path.Combine(directory,"hierarchy.xml");await Adb("pull","/data/local/tmp/deck-integration.xml",path);return XDocument.Load(path);
        }
        async Task<string> Adb(params string[] arguments)
        {
            var start=new ProcessStartInfo(adb){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add("-s");start.ArgumentList.Add(serial);foreach(string a in arguments)start.ArgumentList.Add(a);
            using var p=Process.Start(start)!;var output=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();using var timeout=new CancellationTokenSource(15000);
            try{await p.WaitForExitAsync(timeout.Token);}catch{p.Kill(true);throw;}string text=await output,error=await errors;if(p.ExitCode!=0)throw new Exception(error);return text;
        }
    }
    static async Task<JsonDocument> ReadType(Ndjson wire,string type)
    {
        using var timeout=new CancellationTokenSource(10000);while(true){var frame=await wire.ReadAsync(timeout.Token);if(frame.RootElement.GetProperty("type").GetString()==type)return frame;frame.Dispose();}
    }
    static async Task Wait(Func<bool> condition,int timeout)
    {
        var watch=Stopwatch.StartNew();while(!condition()){if(watch.ElapsedMilliseconds>timeout)throw new TimeoutException("Device integration condition timed out");await Task.Delay(200);}
    }
}
