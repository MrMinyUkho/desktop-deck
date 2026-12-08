# Changelog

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
