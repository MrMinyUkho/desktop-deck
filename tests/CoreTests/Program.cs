using DesktopDeck;
using System.Text.Json;

if (args.Contains("--output-check")) {
    using var monitor = new CoreAudio.Monitor();
    monitor.Read();
    using var sessions = new AudioSessions(new AssetCatalog());
    sessions.Snapshot();
    var outputs = new AudioOutputCatalog().Snapshot(true);
    Console.WriteLine("Output coexistence read: " + outputs.Length);
    return;
}


if(args.Contains("--media-state")){using var media=new NowPlaying();var values=new Dictionary<string,object?>();await media.ReadAsync(values);Console.WriteLine(JsonSerializer.Serialize(values));return;}

if(args.Length==2&&args[0]=="--validate-profile"){var profile=ConfigStore.Read(args[1]);profile.Validate();Console.WriteLine("PROFILE_VALID");return;}

if(args.Contains("--compare-cpu")){using var metrics=new SystemMetrics();using var utility=new CpuUtility();for(int i=0;i<4;i++){Console.WriteLine(JsonSerializer.Serialize(new{busyTime=metrics.Sample(true,false,false,false)["cpu"],utility=utility.Sample()}));await Task.Delay(1500);}return;}

if(args.Length>=4&&args[0]=="--device-integration"){await DeviceIntegration.Run(args[1],args[2],args[3]);return;}

if (args.Contains("--audio-state")) { var a=CoreAudio.Read(); Console.WriteLine(JsonSerializer.Serialize(new { volume=a?.Volume*100,muted=a?.Muted,micMuted=CoreAudio.Read(true)?.Muted })); return; }
if (args.Contains("--restore-volume-50")) { CoreAudio.Set(.5f); return; }
if(args.Length==2&&args[0]=="--generate-icon")
{
    using var bitmap=new System.Drawing.Bitmap(128,128);using(var graphics=System.Drawing.Graphics.FromImage(bitmap)){graphics.Clear(System.Drawing.Color.FromArgb(9,9,9));graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using var pen=new System.Drawing.Pen(System.Drawing.Color.FromArgb(192,132,252),7);for(int row=0;row<2;row++)for(int col=0;col<2;col++)graphics.DrawRectangle(pen,17+col*56,17+row*56,37,37);}Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);bitmap.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);return;
}
if(args.Length==2&&args[0]=="--render-preview")
{
    var config=DeckConfig.Defaults();using var bitmap=new System.Drawing.Bitmap(1280,800);using var graphics=System.Drawing.Graphics.FromImage(bitmap);using var painter=new PreviewPainter();
    var values=new Dictionary<string,object?>{["cpu"]=38d,["cpuGhz"]=4.2d,["cpuTemperature"]=63d,["gpu"]=47d,["gpuTemperature"]=58d,["ramUsed"]=9.2d,["ramTotal"]=16d,["volume"]=65d,["micMuted"]=false,["gameMode"]=false};
    painter.Draw(graphics,new(0,0,1280,800),config,config.Screens[0],values,true,config.Screens[0].Widgets[2],false);bitmap.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);Console.WriteLine("Rendered fixture values only; no desktop window was created.");return;
}

FeatureTests.Run();
NotesTests.Run();
int passed=0;
void Test(string name, Action check) { check(); passed++; Console.WriteLine("PASS " + name); }
void Assert(bool value) { if (!value) throw new Exception("Assertion failed"); }
void Invalid(string name, Action<DeckConfig> mutate) => Test(name, () => { var c=DeckConfig.Defaults(); mutate(c); try { c.Validate(); throw new Exception("Invalid config accepted"); } catch (InvalidDataException) { } });
Test("mixer resizing fits four six eight touch rows",()=>{Assert(MixerLayout.RowCapacity(247)==4&&MixerLayout.RowCapacity(334)==6&&MixerLayout.RowCapacity(420)==8);foreach(var height in new[]{247f,334f,420f})Assert(MixerLayout.RowHeight(height,MixerLayout.PageSize(height))>=44);});
Test("logical modules exclude Windows targets, paths and icon resources",()=>{var config=DeckConfig.Defaults();config.Actions[0].Target="SECRET_LOCAL_TARGET";var packets=ModuleProtocol.Configuration(config,1024).ToArray();Assert(packets.Length>0&&packets.SelectMany(p=>p.Modules).Count()==config.Screens.Sum(s=>s.Widgets.Count));foreach(var packet in packets){var json=JsonSerializer.Serialize(packet,DeckConfig.Json);Assert(!json.Contains("SECRET_LOCAL_TARGET")&&!json.Contains("iconId")&&System.Text.Encoding.UTF8.GetByteCount(json)<=1024);Assert(packet.PacketClass=="modules");}foreach(var widget in config.Screens.SelectMany(s=>s.Widgets))widget.Label=new string('Ж',80);foreach(int cap in new[]{1024,2048,4096})foreach(var packet in ModuleProtocol.Configuration(config,cap))Assert(System.Text.Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(packet,DeckConfig.Json))<=cap);});
Test("asset-disabled peer receives no asset packets and repeated sync deduplicates",()=>{var config=DeckConfig.Defaults();var catalog=new AssetCatalog();var icon=catalog.Register(IconProcessor.ConvertFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe")));using var memory=new MemoryStream();var wire=new Ndjson(memory);var sender=new AssetSender([]);sender.Synchronize(wire,config,catalog,new[]{icon},new(false,false,false,8192),default).GetAwaiter().GetResult();Assert(memory.Length==0);sender.Synchronize(wire,config,catalog,new[]{icon},new(true,true,true,65536),default).GetAwaiter().GetResult();long length=memory.Length;Assert(length>0);sender.Synchronize(wire,config,catalog,new[]{icon},new(true,true,true,65536),default).GetAwaiter().GetResult();Assert(memory.Length==length);memory.Position=0;using var manifest=wire.ReadAsync(default).GetAwaiter().GetResult();Assert(manifest.RootElement.GetProperty("packetClass").GetString()=="assets");using var asset=wire.ReadAsync(default).GetAwaiter().GetResult();Assert(asset.RootElement.GetProperty("id").GetString()==icon);});
Test("peer negotiation keeps legacy Android and defaults UART to no assets",()=>{using var hello=JsonDocument.Parse("{}");Assert(PeerCapabilities.Read(hello.RootElement,false).Assets);var uart=PeerCapabilities.Read(hello.RootElement,true);Assert(!uart.Assets&&!uart.Layout&&uart.MaxFrameBytes==8192);using var small=JsonDocument.Parse("{\"capabilities\":{\"assets\":true,\"maxFrameBytes\":1024}}");Assert(!PeerCapabilities.Read(small.RootElement,true).Assets);var config=DeckConfig.Defaults();config.Settings.ConnectionKind="serial";config.Settings.ComPort="COM7";config.Validate();config.Settings.ComPort="../file";try{config.Validate();throw new Exception("Invalid COM accepted");}catch(InvalidDataException){}});
Test("migration chooses newest valid applied profile and never overwrites it",()=>{var root=Path.Combine(Path.GetTempPath(),"deck-migration-"+Guid.NewGuid().ToString("N"));try{var a=new ConfigStore(Path.Combine(root,"normal"));var b=new ConfigStore(Path.Combine(root,"packaged"));var target=new ConfigStore(Path.Combine(root,"portable"));var old=DeckConfig.Defaults();old.Revision=2;a.Save(old);var current=old.Clone();current.Revision=16;current.Screens[0].Widgets[0].Label="Preserved";b.Save(current);var draft=current.Clone();draft.Revision=99;b.Save(draft,true);ProfileLocation.Migrate(target,new[]{a.DirectoryPath,b.DirectoryPath});Assert(target.Load().Revision==16&&target.Load().Screens[0].Widgets[0].Label=="Preserved");Assert(!File.Exists(target.PathFor("draft.json"))&&Directory.GetFiles(target.PathFor("migration-backup")).Length==3);old.Revision=100;a.Save(old);ProfileLocation.Migrate(target,new[]{a.DirectoryPath});Assert(target.Load().Revision==16);}finally{if(Directory.Exists(root))Directory.Delete(root,true);}});
Test("disk capacity uses consistent units and bounded percentages",()=>{var disk=new DiskMetrics.DiskInfo("C:",100L*1073741824,25L*1073741824);Assert(disk.TotalGiB==100&&disk.FreeGiB==25&&disk.UsedPercent==75);Assert(new DiskMetrics.DiskInfo("Q:",0,0).UsedPercent==0);var metrics=new DiskMetrics();var first=metrics.Sample();Assert(first.Count<=16&&first.All(d=>d.TotalBytes>0&&d.FreeBytes>=0));Assert(ReferenceEquals(first,metrics.Sample()));var config=DeckConfig.Defaults();var screen=new DeckScreen{Name="Диски"};var widget=WidgetRules.Create("disk_usage",screen);WidgetRules.Place(screen,widget,0,0);config.Screens.Add(screen);config.Validate();});
Test("moving on grid respects neighbours and keeps geometry on rejection",()=>{var screen=new DeckScreen();var a=WidgetRules.Create("action_button",screen);WidgetRules.Place(screen,a,0,0);var b=WidgetRules.Create("action_button",screen);WidgetRules.Place(screen,b,3,0);Assert(!WidgetRules.TryMove(screen,a,3,0)&&a.Column==0);Assert(!WidgetRules.TryMove(screen,a,-1,0));Assert(WidgetRules.TryMove(screen,a,1,3)&&a.Column==1&&a.Row==3);});
Test("resize respects neighbours, bounds and touch minimum",()=>{var screen=new DeckScreen();var a=WidgetRules.Create("action_button",screen);WidgetRules.Place(screen,a,0,0);var b=WidgetRules.Create("action_button",screen);WidgetRules.Place(screen,b,3,0);Assert(!WidgetRules.TryResize(screen,a,4,2));Assert(!WidgetRules.TryResize(screen,a,99,2));Assert(!WidgetRules.TryResize(screen,a,1,1));Assert(WidgetRules.TryResize(screen,a,3,3));});
Test("media commands are whitelisted",()=>{Assert(NowPlaying.ValidControl("previous")&&NowPlaying.ValidControl("play_pause")&&NowPlaying.ValidControl("next")&&!NowPlaying.ValidControl("stop"));Assert(!NowPlaying.ValidControl("launch")&&!NowPlaying.ValidControl(""));});
Test("compact defaults use one system block and inline media",()=>{var c=DeckConfig.Defaults();Assert(c.Screens.Count==1&&c.Screens[0].Widgets.Count(w=>w.Type=="system_monitor")==1&&c.Screens[0].Widgets.Any(w=>w.Type=="media_controls"));Assert(!c.MigrateCompactWidgets());});
Test("default configuration validates", () => DeckConfig.Defaults().Validate());
Test("public defaults contain no configured device or machine-specific app target",()=>{var c=DeckConfig.Defaults();Assert(c.Settings.Serial==""&&c.Settings.AdbPath=="adb.exe");var chat=c.Actions.Single(a=>a.Name=="ChatGPT");Assert(chat.Target=="https://chatgpt.com"&&chat.Arguments=="");});
Test("GPU game monitoring is configurable and enabled by default",()=>{var c=DeckConfig.Defaults();Assert(c.Settings.GameGpuMonitoring);c.Settings.GameGpuMonitoring=false;c.Validate();Assert(!c.Clone().Settings.GameGpuMonitoring);});
Test("draft isolated from applied configuration", () => { var c=DeckConfig.Defaults(); var d=c.Clone(); d.Screens[0].Widgets[0].Label="Draft"; Assert(c.Screens[0].Widgets[0].Label=="Volume"); });
Test("automatic placement avoids occupied cells",()=>{var s=new DeckScreen{Id="placement",Name="Placement"};var a=WidgetRules.Create("master_volume",s);WidgetRules.Place(s,a,0,0);var b=WidgetRules.Create("action_button",s);WidgetRules.Place(s,b,0,0);Assert(b.Column>=a.ColumnSpan||b.Row>=a.RowSpan);var c=new DeckConfig{DefaultScreenId=s.Id,Screens=[s]};c.Validate();});
Test("minimum size scales with dense grids",()=>{var s=new DeckScreen{Columns=24,Rows=16};var w=WidgetRules.Create("audio_mixer",s);WidgetRules.Place(s,w,0,0);WidgetRules.ValidateMinimum(s,w);Assert(w.ColumnSpan>=6&&w.RowSpan>=6);});
Test("widget properties are scoped to supported type parameters",()=>{var w=new Widget{Type="application_volume"};var properties=new WidgetProperties(w).GetProperties();Assert(properties["Application"]!=null&&properties["ShowTemperature"]==null&&properties["ActionId"]==null);w.Type="cpu_monitor";properties=new WidgetProperties(w).GetProperties();Assert(properties["ShowFrequency"]!=null&&properties["Application"]==null);properties["Label"]!.SetValue(w,"Changed");Assert(w.Label=="Changed");});
Invalid("overlap rejected", c => c.Screens[0].Widgets[1].Column=0);
Invalid("out of grid rejected", c => c.Screens[0].Widgets[0].Column=12);
Invalid("negative geometry rejected", c => c.Screens[0].Widgets[0].ColumnSpan=-1);
Invalid("integer overflow geometry rejected", c => c.Screens[0].Widgets[0].ColumnSpan=int.MaxValue);
Invalid("duplicate screen rejected", c => c.Screens.Add(c.Screens[0]));
Invalid("duplicate widget rejected", c => c.Screens[0].Widgets[1].Id=c.Screens[0].Widgets[0].Id);
Invalid("unknown action rejected", c => c.Screens[0].Widgets[2].ActionId="untrusted");
Invalid("unknown widget type rejected", c => c.Screens[0].Widgets[0].Type="javascript");
Invalid("missing default screen rejected", c => c.DefaultScreenId="missing");
Invalid("invalid color rejected", c => c.Screens[0].Widgets[0].Accent="red");
Invalid("small monitor rejected", c => c.Screens[0].Widgets.Single(w=>w.Type=="system_monitor").RowSpan=1);
Invalid("game telemetry interval rejected", c => c.Settings.GameTelemetryMilliseconds=50);
Test("persistence backup and corruption recovery", () => {
    string directory=Path.Combine(Path.GetTempPath(),"deck-tests-"+Guid.NewGuid().ToString("N"));
    try {
        var store=new ConfigStore(directory); var c=DeckConfig.Defaults(); store.Save(c); c.Revision=2; store.Save(c);
        Assert(store.Load().Revision==2); File.WriteAllText(store.PathFor("config.json"),"{broken"); Assert(store.Load().Revision==1);
        store.Save(store.Load());Assert(Directory.GetFiles(directory,"*.rejected-*.json").Length>0);File.WriteAllText(store.PathFor("config.json"),"{broken again");Assert(store.Load().Revision==1);
        c.Revision=3; store.Save(c,true); Assert(store.Load().Revision==1);
    } finally { if(Directory.Exists(directory)) Directory.Delete(directory,true); }
});
Test("network config uses camelCase and excludes action parameters", () => {
    var c=DeckConfig.Defaults(); c.Actions[0].Target="SECRET_WINDOWS_PATH";
    using var stream=new MemoryStream(); var wire=new Ndjson(stream);
    wire.WriteAsync(new {v=1,type="config",id="config_1",config=c.Tablet()},default).GetAwaiter().GetResult();
    stream.Position=0; using var doc=wire.ReadAsync(default).GetAwaiter().GetResult();
    Assert(doc.RootElement.GetProperty("config").GetProperty("screens")[0].GetProperty("id").GetString()=="home");
    Assert(!System.Text.Encoding.UTF8.GetString(stream.ToArray()).Contains("SECRET_WINDOWS_PATH"));
});
Test("session sequences prevent replay including cache eviction",()=>{ var s=new CommandSession("nonce");s.Accept(1);s.Accept(5000);try{s.Accept(1);throw new Exception("Replay accepted");}catch(InvalidDataException){} });
if(args.Contains("--hardware"))
{
Test("native CPU and RAM sources return real samples",()=>{var m=new SystemMetrics();m.Sample(true,true);Thread.Sleep(100);var data=m.Sample(true,true);Assert(data["ramTotal"] is double total&&total>0);Assert(data["cpu"] is double cpu&&cpu>=0&&cpu<=100);Assert(data["gpu"]==null);});
Test("read-only Core Audio endpoint binding",()=>{var data=CoreAudio.Read()??throw new Exception("Audio endpoint missing");Assert(data.Volume>=0&&data.Volume<=1);Console.WriteLine($"  volume={data.Volume*100:F0}% muted={data.Muted}");});
Test("endpoint notification subscription and release",()=>{using var monitor=new CoreAudio.Monitor();var first=monitor.Read()??throw new Exception("Endpoint subscription failed");var direct=CoreAudio.Read()!.Value;Assert(Math.Abs(first.Volume-direct.Volume)<.001&&first.Muted==direct.Muted);monitor.Retain(false,false);var again=monitor.Read();Assert(again.HasValue);});
Test("Core Audio session enumeration and subscriptions",()=>{using var sessions=new AudioSessions();var snapshot=sessions.Snapshot();Assert(snapshot.All(s=>s.Volume>=0&&s.Volume<=100));Console.WriteLine("  sessions="+string.Join(", ",snapshot.Select(s=>s.Name)));sessions.Suspend();sessions.Snapshot();});
Test("master endpoint and audio sessions coexist with shared COM enumerator",()=>{using var first=new AudioSessions();var baseline=first.Snapshot();using var monitor=new CoreAudio.Monitor();Assert(monitor.Read().HasValue);using var second=new AudioSessions();var simultaneous=second.Snapshot();Assert(baseline.Count==0||simultaneous.Count>0);Assert(monitor.ReadFresh().HasValue&&CoreAudio.Read().HasValue);second.Suspend();Assert(baseline.Count==0||second.Snapshot().Count>0);Console.WriteLine("  simultaneous sessions="+string.Join(", ",simultaneous.Select(s=>s.Name)));});
Test("DXGI adapter enumeration and Windows GPU counter",()=>{var adapters=GpuMetrics.Adapters();Assert(adapters.Count>0);Console.WriteLine("  adapters="+string.Join(", ",adapters.Select(a=>a.Name+" "+a.Id)));using var gpu=new GpuMetrics();var integrated=adapters.FirstOrDefault(a=>a.Name.Contains("AMD"))??adapters[0];gpu.Sample(integrated.Id);Thread.Sleep(150);var value=gpu.Sample(integrated.Id);Console.WriteLine("  GPU="+(value?.ToString()??"N/A"));Assert(value==null||value>=0&&value<=100);});
}
else Console.WriteLine("SKIP optional hardware checks; use --hardware for local read-only audio/GPU checks.");
Test("shortcut icon extraction keeps shortcut launch target",()=>{
    var folder=Path.Combine(Path.GetTempPath(),"deck-shortcut-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
    object? shell=null,shortcut=null;
    try{shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!);var path=Path.Combine(folder,"Explorer.lnk");dynamic link=((dynamic)shell!).CreateShortcut(path);shortcut=link;link.TargetPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");link.Arguments="/select,C:\\";link.Save();var bytes=IconProcessor.ConvertFile(path);using var bitmap=System.Drawing.Image.FromStream(new MemoryStream(bytes));Assert(bitmap.Width==96&&bitmap.Height==96&&File.Exists(path));}
    finally{if(shortcut!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);if(shell!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);Directory.Delete(folder,true);}
});
Test("EXE icon conversion and content hash validation",()=>{var bytes=IconProcessor.ConvertFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"));using var image=System.Drawing.Image.FromStream(new MemoryStream(bytes));Assert(image.Width==96&&image.Height==96);var c=DeckConfig.Defaults();var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();c.Icons[hash]=Convert.ToBase64String(bytes);c.Screens[0].Widgets[2].IconId=hash;c.Validate();c.Icons[hash]="bad";try{c.Validate();throw new Exception("Invalid icon accepted");}catch(InvalidDataException){}});
Test("offscreen preview geometry and GPU accent rendering",()=>{var c=DeckConfig.Defaults();using var image=new System.Drawing.Bitmap(1280,800);using var graphics=System.Drawing.Graphics.FromImage(image);using var painter=new PreviewPainter();painter.Draw(graphics,new(0,0,1280,800),c,c.Screens[0],new Dictionary<string,object?>{["gpu"]=50d},true,showGrid:false);var gpu=c.Screens[0].Widgets.Single(w=>w.Type=="system_monitor");var bounds=PreviewPainter.TileBounds(c.Screens[0],gpu);Assert(bounds.X==22&&bounds.Y==402&&bounds.Width==300&&bounds.Height==161);bool cyan=false;for(int x=140;x<210;x++)for(int y=440;y<530;y++){var p=image.GetPixel(x,y);if(p.G>190&&p.B>190&&p.R<160)cyan=true;}Assert(cyan);});
Console.WriteLine($"PASS {passed} core tests");
