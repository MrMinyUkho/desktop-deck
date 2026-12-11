# Changelog

## 0.5.1 Notes

- Include Android service refactor from merge dd2bc41.
- Add resizable Notes widget with a multiline Windows editor, wrapped plain text and local scrolling on the tablet. Notes are saved with the profile; no tablet keyboard or periodic traffic.


## 0.5.0 Wi-Fi transport

- Add a Wi-Fi (TCP) connection mode alongside USB/ADB and UART: the connection dialog takes the tablet IP and port (default 8765), with a 5-second connect timeout.
- Android server now listens on all interfaces, so USB/ADB forwarding keeps working and the tablet is also reachable over the local network. There is no authentication; use only on a trusted home network.
- Android starts Desktop Deck automatically after boot (`RECEIVE_BOOT_COMPLETED`). Open the app once after installing so Android allows the receiver; some vendor firmwares require allowing autostart manually.
- While no Windows connection exists the tablet shows its local IP address and port in the centre of the screen; the header status is now transport-neutral ("Connected").
- Monitoring refresh interval is configurable in milliseconds (100–5000) for normal and game mode in the connection dialog. Settings are renamed to `TelemetryMilliseconds` / `GameTelemetryMilliseconds`; previous `*Seconds` values are not migrated and defaults (2000 / 5000 ms) apply. Heartbeat pings are now independent of the telemetry interval (every 2 seconds).
- Fix the Windows settings dialogs: text boxes and numeric fields no longer render white text on a white background in the dark theme.
- Windows and Android must both be updated to use Wi-Fi mode.

## 0.4.1 Windows mixer discovery fix

- Fix shared MMDeviceEnumerator COM activation when master volume monitoring and session enumeration run together.
- Preserve transition-only audio/session error diagnostics and add the coexistence regression check.
- Confirm discovery and app icons on the physical tablet without changing playback volume.
- Android 0.4.0 remains compatible.

## 0.4.0 public preview

- First public source import with MIT license and generic connection defaults.
- Native Android API19 client, WinForms tray application and grid editor.
- App/shortcut/RDP launch buttons, native icons, brightness and audio controls.
- Compact paginated per-app mixer with resizable 4/6/8 touch rows.
- CPU/GPU/RAM/disk widgets, Windows media-session controls, reconnect and bounded journals.
- One persistent portable profile directory across different launch contexts.
- Modules/Assets separation, capability negotiation and optional UART/COM transport.
- Windows public connection dialog exposes ADB path and device serial explicitly.
- Development session reports, personal profiles, signatures and device IDs excluded.

Known limitations: early preview, Russian editor labels, CPU/GPU temperatures unavailable, physical UART controller unverified. Hardware checks and long performance measurements are not part of the default test command.
