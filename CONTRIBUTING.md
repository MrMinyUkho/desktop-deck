# Contributing

Open an issue for bugs or substantial changes. Include Windows/Android versions, device model, connection mode, and reproduction steps. Do not attach unreviewed profiles, RDP files, tokens, keystores, personal paths, or financial documents.

Keep the Windows UI in WinForms and Android UI in Java/native Views with minSdk19. Preserve a single bounded NDJSON connection, local configured command IDs, session/sequence validation, and immediate rejection of offline commands. Never introduce adb reverse, Wi-Fi ADB, kill-server, screen streaming, or high-frequency idle loops.

Run scripts/test.ps1 for code changes. Hardware checks are explicit and opt-in; state exactly what was tested. Keep UART and USB transport changes separate from UI/rendering where possible. New visual widgets need matching Android/Preview geometry and validation. See docs/BUILD.md and protocol/v1.md.

Use small pull requests that describe the resulting behavior, relevant checks and limitations. Never commit generated profiles, signing keys, logs, .tools, bin/obj or runtime data. Contributions are licensed under the project's MIT license.
