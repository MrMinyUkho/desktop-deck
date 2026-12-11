using System.Text.Json;

namespace DesktopDeck;

public sealed class EditHistory {
    readonly List<string> snapshots = [];
    int position = -1;
    long lastEdit;
    public bool CanUndo => position > 0;
    public bool CanRedo => position < snapshots.Count - 1;

    public void Reset(DeckConfig config) {
        snapshots.Clear();
        position = -1;
        lastEdit = 0;
        Record(config);
    }

    public void Record(DeckConfig config, bool coalesce = false) {
        string json = JsonSerializer.Serialize(config, DeckConfig.Json);
        if (position >= 0 && snapshots[position] == json) {
            return;
        }
        bool replacing = coalesce && position > 0 && position == snapshots.Count - 1
            && Environment.TickCount64 - lastEdit < 600;
        snapshots.RemoveRange(position + 1, snapshots.Count - position - 1);
        if (replacing) {
            snapshots[position] = json;
        } else {
            snapshots.Add(json);
            position++;
        }
        if (snapshots.Count > 40) {
            snapshots.RemoveAt(0);
            position--;
        }
        lastEdit = coalesce ? Environment.TickCount64 : 0;
    }

    public DeckConfig? Move(int direction) {
        int next = position + direction;
        if (next < 0 || next >= snapshots.Count) {
            return null;
        }
        position = next;
        lastEdit = 0;
        return JsonSerializer.Deserialize<DeckConfig>(snapshots[position], DeckConfig.Json);
    }
}
