namespace Delta.Workspace.Models;

// Логика чтения списка не зависит от WPF и способа хранения данных.
public sealed record BacklogListResult(
    IReadOnlyList<BacklogItem> Items,
    int ProjectItemCount)
{
    public bool IsProjectEmpty => ProjectItemCount == 0;
    public bool HasNoMatches => ProjectItemCount > 0 && Items.Count == 0;
}

public static class BacklogListQuery
{
    public static BacklogListResult Apply(
        IEnumerable<BacklogItem> source, int projectId,
        string? search = null, string? status = null, bool onlyUnestimated = false, string? priority = null)
    {
        // Повторная проверка ProjectId исключает отображение чужих элементов
        // даже если источник вернул записи нескольких проектов.
        var projectItems = source.Where(x => x.ProjectId == projectId)
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Id)
            .ToArray();

        string query = search?.Trim() ?? "";
        bool allStatuses = string.IsNullOrEmpty(status) || status == "All";

        var visibleItems = projectItems.Where(x =>
            (!onlyUnestimated || x.StoryPoints is null) &&
            (allStatuses || x.Status == status) &&
            (string.IsNullOrEmpty(priority) || priority == "All" || x.Priority == priority) &&
            (query.Length == 0 ||
             x.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             x.Code.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        return new BacklogListResult(visibleItems, projectItems.Length);
    }
}
