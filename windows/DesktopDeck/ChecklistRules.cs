namespace DesktopDeck;

public static class ChecklistRules {
    public static string[] Items(Widget widget) => widget.Text.Replace("\r", "").Split('\n');

    public static void Validate(Widget widget) {
        NotesContract.Validate(widget);
        if (widget.Type != FeatureContract.Checklist) {
            return;
        }
        int count = Items(widget).Length;
        if (count > FeatureContract.MaxTasks || widget.Completed == null
                || widget.Completed.Distinct().Count() != widget.Completed.Count
                || widget.Completed.Any(index => index < 0 || index >= count)) {
            throw new InvalidDataException(FeatureText.TooManyTasks);
        }
    }

    public static void Toggle(Widget widget, double index) {
        if (!double.IsFinite(index) || index != Math.Truncate(index) || index < 0
                || index >= Items(widget).Length || string.IsNullOrWhiteSpace(Items(widget)[(int)index])) {
            throw new InvalidDataException(FeatureText.TaskNotFound);
        }
        if (!widget.Completed.Remove((int)index)) {
            widget.Completed.Add((int)index);
        }
    }
}
