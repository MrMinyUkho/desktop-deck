# Changelog

## 0.6.2 Android mixer sliders

- Mixer widget now uses vertical sliders like the master volume widget, with the app icon under each slider (the master volume column is removed; use the Master volume widget) and a horizontal scroll when columns do not fit. Slider colour is the dominant hue of the app icon at full saturation. Names are shown only for apps without an icon (cut to 10 characters plus "..."). Tap the icon to mute.
- Audio output picker uses an app-drawn dialog that looks the same on every Android version.

## 0.6.1 Windows audio-output discovery fix

- Correct IMMDeviceCollection IID used by the new mixer output selector. Opening a mixer screen previously raised InvalidCastException and reconnected the whole tablet session.
- Contain audio-output COM discovery failures and log only transitions; the remaining controls stay connected if enumeration fails.
- Add an opt-in read-only output coexistence check (`CoreTests --output-check`); Android 0.6.0 remains compatible.

## 0.6.0 Configurator and daily workflow

- Add bounded Ctrl+Z/Ctrl+Y history for layout edits, including text, move, resize and deletion.
- Replace the widget type list with illustrated cards and short descriptions.
- Add named independent profiles: create empty or copy, rename, select on Windows; a tablet header selector appears only when multiple profiles exist. Switching from the tablet is blocked while the configurator is open to protect its draft.
- Add a separate resizable Checklist widget; each line is a task, tap to mark, drag to scroll. Marks are stored on Windows.
- Add an audio output picker in the mixer header. It switches the Windows default playback output; communications output is preserved. Some applications use an explicitly configured output and may not follow the system default.
- Explain USB/Wi-Fi/COM connection failures in context. No authentication, pinned sessions or screen lock added.
- Keep native API19 rendering and bounded messages; profile catalog is negotiated for backwards compatibility.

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
