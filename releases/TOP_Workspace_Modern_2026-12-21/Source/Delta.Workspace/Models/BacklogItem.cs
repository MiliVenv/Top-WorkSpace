namespace Delta.Workspace.Models;

// Названия полей и кодов соответствуют проекту структуры БД Delta v3.
public sealed record ProjectOption(int Id, string Name);

public sealed record BacklogItem(
    int Id, int ProjectId, int? TaskId, string Title, string? Description,
    string? AcceptanceCriteria, string ItemType, string Priority, int? StoryPoints,
    string Status, int SortOrder, int CreatedByUserId, DateTime CreatedAt)
{
    public string Code => $"PBI-{Id:000}";
    public string PointsText => StoryPoints?.ToString() ?? "—";
    public string TypeText => ItemType switch { "Story" => "История", "Bug" => "Ошибка", _ => "Задача" };
    public string PriorityText => Priority switch { "High" => "Высокий", "Low" => "Низкий", _ => "Средний" };
    public string StatusText => Status switch {
        "Ready" => "Готов", "InSprint" => "В спринте", "Done" => "Выполнен", _ => "Новый"
    };
}

public static class BacklogRules
{
    public static readonly string[] Types = ["Story", "Bug", "Task"];
    public static readonly string[] Priorities = ["Low", "Medium", "High"];
    public static readonly string[] Statuses = ["New", "Ready", "InSprint", "Done"];

    public static bool CanEdit(BacklogItem item) => item.Status is "New" or "Ready";

    // Статусы InSprint/Done меняются модулем спринтов, а не формой бэклога.
    public static bool CanSetStatus(string previous, string next) =>
        (previous, next) is ("New", "New") or ("New", "Ready") or ("Ready", "Ready");

    public static string? Validate(BacklogItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Length > 300)
            return "Введите название (до 300 символов).";
        if ((item.Description?.Length ?? 0) > 2000 || (item.AcceptanceCriteria?.Length ?? 0) > 2000)
            return "Описание и критерии приёмки: не более 2000 символов каждое.";
        if (!Types.Contains(item.ItemType) || !Priorities.Contains(item.Priority) || !Statuses.Contains(item.Status))
            return "Выберите допустимые тип, приоритет и статус.";
        if (item.StoryPoints is < 0)
            return "Story Points не могут быть отрицательными.";
        if (item.Status != "New" && item.StoryPoints is null)
            return "Для статуса, отличного от New, необходимо указать Story Points.";
        if (item.Status != "New" && string.IsNullOrWhiteSpace(item.AcceptanceCriteria))
            return "Критерии приёмки обязательны для любого элемента со статусом, отличным от New.";
        if (item.SortOrder < 1)
            return "Порядок должен быть положительным.";
        return null;
    }
}
