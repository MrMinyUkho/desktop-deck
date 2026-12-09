# windows/AGENTS.md — Windows-клиент

Применяются также правила из `../AGENTS.md`.

## Факты
- `windows/DesktopDeck/DesktopDeck.csproj`: `WinExe`, `net10.0-windows10.0.19041.0`, WinForms, `Nullable` и `ImplicitUsings` включены, namespace `DesktopDeck`, пакет `System.IO.Ports`.
- Файлы: `Program`, `DeckRuntime`, `Configurator`, `Configuration`, `DeckTransport`, `PacketProtocol`, `WidgetRules`, `Preview`/`PreviewPainter`, `AudioSessions`/`CoreAudioMonitor`/`AudioInterop`, `NowPlaying`, `CpuUtility`/`GpuMetrics`/`DiskMetrics`, `IconProcessor`, `WindowsApis`, `ProfileLocation`, `DiagnosticLog`.
- `TransportProbe` (`net10.0`) — клиент проверки протокола; `Ndjson.cs` линкуется из него в DesktopDeck.
- `tests/ProtocolTests` и `tests/CoreTests` линкуют файлы из `windows/DesktopDeck/` (`PacketProtocol`, `DeckTransport`, `NowPlaying`, `DiagnosticLog`, `DiskMetrics`, `ProfileLocation`, `AudioInterop`). Перед переименованием/переносом/расщеплением этих файлов обнови `<Compile Include>`; линкуемые файлы не должны зависеть от WinForms.

## UI без Designer.cs
- `.Designer.cs` не создавать и не использовать визуальный дизайнер. UI строится кодом.
- Построение контролов/лейаута отделено от логики: отдельные классы/методы `Build*` создают контролы и возвращают их; бизнес-логика, I/O, сеть, фоновые потоки — в других классах, без ссылок на `Control` внутри.
- `Invoke`/`BeginInvoke` — только на границе UI (один хелпер маршалинга), не в доменных классах. Доменные классы публикуют события/колбэки, форма подписывается и маршалит.
- Длинные операции (сеть, диск, COM) — не на UI-потоке; `async/await` с `CancellationToken`, без `.Result`/`.Wait()` на UI.
- UI-строки: один язык на экран, вынесены в константы/класс строк; не смешивать ru/en внутри одного экрана.

## Разделение Runtime / Configurator / Actions
- `DeckRuntime` — оркестратор, не монолит. Выносить в отдельные классы: сессия соединения, handshake/capabilities, цикл чтения кадров, диспетчер входящих команд (таблица `тип → обработчик`), публикация телеметрии, отправка конфига/иконок. `RunAsync` дробить на короткие методы/классы; новые типы сообщений = новый обработчик, регистрируемый в диспетчере.
- `Configurator` — только композиция. Каждый экран/вкладка настроек = отдельный `UserControl`/класс-билдер в своём файле (подпапка `Configurator/` или `UI/`); общие контролы — в отдельных хелперах. Новые настройки — в новую вкладку/контрол, а не в `Configurator.cs`.
- `Actions` — каждый тип действия в изолированном обработчике с общим интерфейсом (например `IActionHandler`: `Id`, `Execute(context)`) и реестре: медиа-клавиши, запуск процессов, микшер громкости, мьют микрофона и т. д. Один файл — один обработчик. Win32/COM вызовы — через `WindowsApis`/`AudioInterop`-слой, а не внутри обработчиков напрямую по месту. Новый экшен = новый класс + регистрация (одна строка); `switch` по типу в существующих классах не наращивать.
- `Configuration`: модель, загрузка/сохранение (атомарная запись с откатом), валидация — раздельные классы. Валидация ссылается на `WidgetRules` и константы, согласована с Android.

## Протокол и транспорт
- Константы протокола (порт `8765`, таймауты, лимиты, типы сообщений/виджетов, ключи JSON) — в одном классе констант; никаких литералов в логике.
- Не менять handshake, capabilities, лимиты кадров, контракт `DeckTransport` без обновления `protocol/v1.md`, Android-стороны, `TransportProbe` и тестов. Новый транспорт — новая реализация `DeckTransport`.
- Любое изменение `PacketProtocol`/`DeckTransport`/`Ndjson` → собрать и прогнать `TransportProbe`, `tests/ProtocolTests`, `tests/CoreTests`.

## Тестируемость
- Логика (диспетчер, валидация, парсинг, расчёты метрик, обработчики экшенов) — без зависимости от WinForms, с внедрением зависимостей через конструктор/интерфейсы (транспорт, часы, процесс-запуск, аудио) для подмены в тестах.
- Статические вызовы Win32/COM скрывать за интерфейсом; новую логику сопровождать тестом в `tests/CoreTests` или `tests/ProtocolTests` (`scripts/test.ps1`).
- Ресурсы (`IDisposable`, COM, сокеты, GDI-объекты) освобождать; подписки на события отписывать.
