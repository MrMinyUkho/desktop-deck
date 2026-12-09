using Windows.Media.Control;

namespace DesktopDeck;

/// <summary>Reads Windows' current media session; never starts a player.</summary>
public sealed class NowPlaying : IDisposable {
    GlobalSystemMediaTransportControlsSessionManager? manager;
    GlobalSystemMediaTransportControlsSession? session;
    readonly SemaphoreSlim gate = new(1, 1);
    bool disposed;
    public event Action<bool>? PlaybackChanged;
    void PlaybackUpdated(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args) {
        if (disposed)
            return;
        try {
            PlaybackChanged?.Invoke(sender.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
        } catch (Exception e) { DiagnosticLog.Write("media.notification", e.GetType().Name); }
    }
    public static bool ValidControl(string control) => control is "previous" or "play_pause" or "next";
    public async Task ReadAsync(Dictionary<string, object?> values) {
        await gate.WaitAsync();
        try {
            if (disposed)
                return;
            manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            var current = manager.GetCurrentSession();
            if (!ReferenceEquals(current, session)) {
                if (session != null)
                    session.PlaybackInfoChanged -= PlaybackUpdated;
                session = current;
                if (session != null)
                    session.PlaybackInfoChanged += PlaybackUpdated;
            }
            if (session == null) {
                values["mediaTitle"] = "Нет активного плеера";
                values["mediaArtist"] = "";
                values["mediaPlaying"] = false;
                return;
            }
            var properties = await session.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            values["mediaTitle"] = string.IsNullOrWhiteSpace(properties.Title) ? "Без названия" : Bound(properties.Title, 160);
            values["mediaArtist"] = Bound(properties.Artist, 120);
            values["mediaSource"] = Bound(session.SourceAppUserModelId, 120);
            values["mediaPlaying"] = session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        } catch (Exception e) { values["mediaTitle"] = "Медиаданные недоступны"; DiagnosticLog.Write("media.read", e.GetType().Name); } finally { gate.Release(); }
    }
    static string Bound(string? text, int max) => text == null ? "" : text[..Math.Min(max, text.Length)];
    public async Task<bool?> ControlAsync(string control) {
        if (!ValidControl(control))
            throw new InvalidDataException("Invalid media control");
        await gate.WaitAsync();
        try {
            if (disposed)
                throw new ObjectDisposedException(nameof(NowPlaying));
            manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            var target = manager.GetCurrentSession() ?? throw new IOException("Нет активного медиаплеера Windows");
            bool wasPlaying = target.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool ok = control switch {
                "previous" => await target.TrySkipPreviousAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3)),
                "next" => await target.TrySkipNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3)),
                _ => await target.TryTogglePlayPauseAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3))
            };
            if (!ok)
                throw new IOException("Плеер не поддерживает эту команду");
            return control == "play_pause" ? !wasPlaying : null;
        } finally { gate.Release(); }
    }
    public void Dispose() {
        disposed = true;
        if (session != null)
            session.PlaybackInfoChanged -= PlaybackUpdated;
        session = null;
        manager = null;
    }
}
