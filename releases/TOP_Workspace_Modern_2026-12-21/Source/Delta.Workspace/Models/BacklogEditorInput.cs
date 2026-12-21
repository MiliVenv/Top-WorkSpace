namespace Delta.Workspace.Models;

// Модель формы, отделённая от WPF, чтобы проверить преобразование и валидацию.
public sealed record BacklogEditorInput(
    string Title, string Description, string AcceptanceCriteria,
    string ItemType, string Priority, string Status, string Points, string Order)
{
    public (BacklogItem? Item, string? Error) Build(BacklogItem original)
    {
        if (!BacklogRules.CanEdit(original) || !BacklogRules.CanSetStatus(original.Status, Status))
            return (null, "Недопустимый переход статуса. Управление InSprint и Done выполняется через спринт.");

        if (!BacklogOrdering.TryParsePoints(Points, out int? points))
            return (null, "Story Points: введите целое число не меньше нуля.");
        if (!int.TryParse(Order, out int order) || order < 1)
            return (null, "Порядок: введите целое положительное число.");

        var item = original with
        {
            Title = Title.Trim(),
            Description = EmptyToNull(Description),
            AcceptanceCriteria = EmptyToNull(AcceptanceCriteria),
            ItemType = ItemType,
            Priority = Priority,
            Status = Status,
            StoryPoints = points,
            SortOrder = order
        };

        string? error = BacklogRules.Validate(item);
        return error is null ? (item, null) : (null, error);
    }

    private static string? EmptyToNull(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public sealed record EditorChoice(string Code, string Label);
