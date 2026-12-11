using System.Text.Json;

namespace DesktopDeck;

public sealed partial class DeckRuntime {
    async Task ExecuteWidget(DeckConfig current, Widget widget, JsonElement root, Dictionary<string, object?> ackState) {
            switch (widget.Type) {
                case "media_controls":
                    var playing = await nowPlaying.ControlAsync(root.GetProperty("application").GetString() ?? "");
                    await nowPlaying.ReadAsync(ackState);
                    if (playing.HasValue)
                        ackState["mediaPlaying"] = playing.Value;
                    break;
                case "action_button":
                    ActionEngine.Execute(current.Actions.Single(a => a.Id == widget.ActionId));
                    break;
                case "master_volume":
                    double value = root.GetProperty("value").GetDouble();
                    if (!double.IsFinite(value) || value is < 0 or > 100)
                        throw new InvalidDataException("Invalid volume");
                    CoreAudio.Set((float)value / 100);
                    var playback = audioEndpoints.ReadFresh();
                    ackState["volume"] = playback?.Volume * 100;
                    ackState["muted"] = playback?.Muted;
                    break;
                case "application_volume":
                case "audio_mixer":
                    double sessionVolume = root.GetProperty("value").GetDouble();
                    if (!double.IsFinite(sessionVolume) || sessionVolume is < 0 or > 100)
                        throw new InvalidDataException("Invalid session volume");
                    var name = widget.Type == "application_volume" ? widget.Application : root.GetProperty("application").GetString()!;
                    var operation = root.TryGetProperty("operation", out var operationValue) ? operationValue.GetString() : "set_volume";
                    if (operation is not ("set_volume" or "toggle_mute"))
                        throw new InvalidDataException("Invalid mixer operation");
                    if (widget.Type == "audio_mixer" && name == "__master__") {
                        if (operation == "toggle_mute")
                            CoreAudio.Set(muted: !(CoreAudio.Read()?.Muted ?? throw new IOException("No audio endpoint")));
                        else
                            CoreAudio.Set((float)sessionVolume / 100);
                        var master = audioEndpoints.ReadFresh();
                        ackState["volume"] = master?.Volume * 100;
                        ackState["muted"] = master?.Muted;
                        break;
                    }
                    var selectedSession = audioSessions.Snapshot().FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidDataException("Session unavailable");
                    if (operation == "toggle_mute")
                        audioSessions.SetMuted(name, !selectedSession.Muted);
                    else
                        audioSessions.Set(name, (float)sessionVolume);
                    var app = audioSessions.Snapshot().FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                    ackState["application"] = name;
                    ackState["applicationVolume"] = app?.Volume;
                    ackState["applicationMuted"] = app?.Muted;
                    break;
                case "mute":
                    CoreAudio.Set(muted: !(CoreAudio.Read()?.Muted ?? throw new IOException("No audio endpoint")));
                    var muted = audioEndpoints.ReadFresh();
                    ackState["volume"] = muted?.Volume * 100;
                    ackState["muted"] = muted?.Muted;
                    break;
                case "microphone":
                    CoreAudio.Set(muted: !(CoreAudio.Read(true)?.Muted ?? throw new IOException("No microphone")), microphone: true);
                    ackState["micMuted"] = audioEndpoints.ReadFresh(true)?.Muted;
                    break;
                case "game_mode":
                    GameMode = !GameMode;
                    ackState["gameMode"] = GameMode;
                    Changed?.Invoke();
                    break;
                case "monitoring":
                    Monitoring = !Monitoring;
                    ackState["monitoring"] = Monitoring;
                    Changed?.Invoke();
                    break;
                default:
                    throw new InvalidDataException("Widget has no Windows action");
            }
    }
}
