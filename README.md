# Desktop Deck

Turn an Android tablet into a configurable control panel for your Windows PC over USB or your local Wi-Fi network.

**Early preview · Windows + native Android · MIT license**
[Русская инструкция](README.ru.md) · [Download preview builds](https://github.com/stefanleeeee/desktop-deck/releases) · [Build from source](docs/BUILD.md) · [Protocol / UART](docs/UART-MODULES.ru.md)

![Real Desktop Deck tablet layout in everyday use](docs/images/daily-use.png)

Real screenshot of the maintainer's tablet, published with permission. CPU/GPU/RAM, disk space and the track were live at capture. This is a customized layout; listed applications are not bundled.

## What it does

- Launch applications, shortcuts, folders, and configured RDP files with their Windows icons.
- Adjust master volume, microphone mute, per-application volume, and tablet brightness.
- Experimental compact volume mixer with application icons, mute buttons, pages, and resizable 4/6/8-row layouts. **The empty-session discovery bug is fixed in Windows 0.4.1; update the Windows component if you use the first preview.**
- View CPU, GPU, RAM, and local disk capacity; control the current Windows media session.
- Create multiple screens in the Windows editor. Move and resize widgets on a grid, then save to the tablet.
- Keep profiles and backups next to the EXE in `data/<Windows username>`.
- Separate logical Modules from PNG Assets; optional COM/UART transport can run without image assets.

- **New in 0.5.0:** connect over Wi-Fi (TCP) without ADB. The tablet starts Desktop Deck after boot and shows its IP address and port while waiting for Windows; enter that address in **Настройки подключения** and choose "Планшет по Wi-Fi (TCP)". Open the app on the tablet once after installing so autostart works. The Wi-Fi mode has no authentication, so use it only on a trusted home network.
- **New in 0.5.0:** monitoring refresh interval is configurable from 100 to 5000 ms; the settings dialog no longer shows white text on a white background.

No screen streaming, Android layout editor, cloud service, or Wi-Fi ADB is required. The Windows editor currently uses Russian labels.

## Download and connect

1. Download the **Windows x64 ZIP** and **Android APK** from [Releases](https://github.com/stefanleeeee/desktop-deck/releases). The Windows ZIP includes .NET; keep its DLLs and `runtimes` directory together.
2. Extract the ZIP to a writable folder, such as your user Applications folder. Avoid Program Files: the portable app saves its profile beside the EXE.
3. Download [Android SDK Platform Tools](https://developer.android.com/tools/releases/platform-tools). Enable Developer options and USB debugging on the tablet, connect a data cable, and approve the computer on the tablet.
4. In PowerShell, run the following with your actual paths and serial:

   ```powershell
   & 'C:\Tools\platform-tools\adb.exe' devices -l
   & 'C:\Tools\platform-tools\adb.exe' -s YOUR_SERIAL install -r '.\DesktopDeck-android.apk'
   ```

5. Run `DesktopDeck.exe --configure`. In **Настройки подключения** (Connection settings), choose USB/ADB, select your `adb.exe`, and enter the serial from `adb devices`.
6. Click **Готово — сохранить в черновик**, then **Сохранить на планшет**. Open Desktop Deck on the tablet if needed.

The app stays in the Windows tray. Double-click its tray icon to configure it; choose **Выход** to exit fully. No target device is preconfigured in the public build.

## Customize

- **Добавить приложение…**: choose an EXE, shortcut, or RDP file. Its icon is extracted locally.
- **Добавить виджет…**: choose brightness, volume, mixer, system monitor, disks, media, and other built-in widgets.
- Drag a widget to move it. Drag its purple corner to resize. Click **Сохранить на планшет** to apply.
- **Вернуть удалённый** restores a widget deleted in the current edit session before Apply.
- Use screen settings to add screens and adjust grid density. Select a GPU explicitly for GPU monitoring.

Keep the entire `data` directory when updating or moving the app. Your profile can contain local paths and script arguments: do not upload it to public issues. Signing keys, personal profiles, and development session logs are not included in this repository or its downloads.

See [known issues](docs/KNOWN_ISSUES.md) before trying the preview.

## Compatibility and limits

- Windows 10 version 2004 / build 19041 or newer, x64; developed on Windows 11.
- Android 4.4 / API 19 or newer. USB operation has been exercised on a physical Samsung SM-T530; compatibility with every tablet is not guaranteed.
- CPU usage uses Windows Processor Utility with a busy-time fallback. GPU uses Windows GPU Engine counters; select the intended adapter. CPU/GPU temperatures currently display N/A.
- Media metadata and controls require a player that publishes a Windows media session. Mixer entries appear when applications create audio sessions.
- UART/COM support and the protocol are implemented, but a physical ESP/CH controller has not been verified. A compatible firmware is required; a USB-UART bridge alone is insufficient. USB and UART are alternative connection modes in this preview.
- Windows binaries are not Authenticode-signed. The Android preview uses a development signing certificate. This is a testing release, not a finished commercial product.

## Development

Use PowerShell 7 on Windows:

```powershell
./scripts/bootstrap.ps1
./scripts/build-all.ps1
```

Build tools and NuGet packages stay under `.tools`. Android uses Java/native Views, minSdk 19, and a direct aapt/javac/D8 build; Windows uses C#/.NET 10/WinForms. See [BUILD.md](docs/BUILD.md) for isolated builds, opt-in hardware checks, and release packaging.

Report bugs through [Issues](https://github.com/stefanleeeee/desktop-deck/issues), including versions, device model, and steps to reproduce. Review logs before sharing them. Contributions are welcome; see [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE). Third-party components retain their own licenses; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
