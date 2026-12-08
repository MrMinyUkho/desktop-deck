# Contributing

Open an issue for bugs or substantial changes. Include Windows/Android versions, device model, connection mode, and reproduction steps. Do not attach unreviewed profiles, RDP files, tokens, keystores, personal paths, or financial documents.

Keep the Windows UI in WinForms and Android UI in Java/native Views with minSdk19. Preserve a single bounded NDJSON connection, local configured command IDs, session/sequence validation, and immediate rejection of offline commands. Never introduce adb reverse, Wi-Fi ADB, kill-server, screen streaming, or high-frequency idle loops.

Run scripts/test.ps1 for code changes. Hardware checks are explicit and opt-in; state exactly what was tested. Keep UART and USB transport changes separate from UI/rendering where possible. New visual widgets need matching Android/Preview geometry and validation. See docs/BUILD.md and protocol/v1.md.

Write commit messages in [Conventional Commits](https://www.conventionalcommits.org/) format: `<type>(<optional scope>): <short imperative summary>`, for example `feat(windows): add Wi-Fi TCP transport` or `fix(android): show tablet IP while disconnected`. Use the types `feat`, `fix`, `docs`, `style`, `refactor`, `perf`, `test`, `build`, `ci` and `chore`; suggested scopes are `windows`, `android`, `protocol`, `uart`, `docs` and `scripts`. Mark breaking changes with `!` after the type/scope and a `BREAKING CHANGE:` footer. Keep the summary under about 72 characters, lowercase, without a trailing period.

Use small pull requests that describe the resulting behavior, relevant checks and limitations. Never commit generated profiles, signing keys, logs, .tools, bin/obj or runtime data. Contributions are licensed under the project's MIT license.
