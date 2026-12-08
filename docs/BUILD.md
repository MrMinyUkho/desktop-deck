# Build and package

Use Windows x64 and PowerShell 7. Source builds require network access to official .NET, NuGet, Android SDK, and Eclipse Temurin endpoints. bootstrap installs tools into .tools without changing global PATH; Android/JDK archives have pinned SHA-256 hashes in scripts/tools.lock.json. Review upstream SDK terms before downloading.

```powershell
./scripts/bootstrap.ps1
./scripts/build-all.ps1
```

Outputs: dist/windows/DesktopDeck.exe and dependencies, dist/DesktopDeck.apk, and dist/transport-probe. For source-built framework-dependent Windows binaries, install .NET Desktop Runtime10 x64. Release ZIPs are self-contained and do not require that installation.

Android is built directly through aapt, javac, D8 (--min-api19), zipalign and apksigner. The build creates a unique local development keystore in .keys/transport-test.jks if absent; the development password is android. Never commit this file. Keep the keystore for future APK updates: builds signed with a different key cannot update an installed app with the same package name without uninstalling it, which clears app data. Release APKs use the maintainer's retained development key; locally built APKs use your own key.

Download ADB separately from official Android Platform Tools. No global ADB-server resets, reverse, or Wi-Fi ADB are used. Install with:

```powershell
./scripts/install-apk.ps1 -Serial YOUR_SERIAL -Adb 'C:\Tools\platform-tools\adb.exe'
```

## Checks

```powershell
./scripts/test.ps1
```

Protocol and core checks are short. Read-only audio/GPU hardware checks are opt-in:

```powershell
./.tools/dotnet/dotnet.exe run --project tests/CoreTests -c Release -- --hardware
```

Physical Android integration is separate: quit Desktop Deck first and run scripts/test-device.ps1 with explicit -Serial and -Adb. That integration changes tablet screens and temporarily changes audio. Do not run it during work or games. No hardware performance or FPS guarantees are made. UART needs a real controller and firmware; memory-only packet checks do not prove hardware operation.

## Self-contained Windows build

After bootstrap:

```powershell
$env:DOTNET_CLI_HOME="$PWD/.tools/dotnet-home"
./.tools/dotnet/dotnet.exe publish windows/DesktopDeck/DesktopDeck.csproj -c Release -r win-x64 --self-contained true -o dist/release-windows --configfile NuGet.Config -p:NuGetAudit=false -p:DebugType=None -p:DebugSymbols=false
```

Distribute the entire output, including runtimes, plus LICENSE and third-party notices. Exclude data, logs, profiles, signing keys and PDBs from published ZIPs. Copy updated application files over an existing installation without deleting its data directory. The public source is a clean initial import, not the private development chat/history.

## Android disconnects during synchronization

Windows EOF/transport-aborted messages do not identify the Android cause. The system crash buffer may contain only unrelated applications because Desktop Deck catches transport exceptions in its own bounded journal. Quit the Windows tray app first, then collect that journal without root or resetting app data:

```powershell
./scripts/collect-tablet-log.ps1 -Serial YOUR_SERIAL -Adb 'C:\Tools\platform-tools\adb.exe'
```

The helper creates one temporary adb forward, requests the existing diagnostics protocol, saves at most18K characters under .tools/diagnostics and removes only its own forward. It does not send configuration or audio commands. Review the output before sharing it. This diagnostic helper is not proof of Android15 compatibility and does not claim to fix a disconnect by itself.
