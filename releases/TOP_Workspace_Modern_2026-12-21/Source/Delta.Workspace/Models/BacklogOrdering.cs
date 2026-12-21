namespace Delta.Workspace.Models;

// Порядок Product Backlog независим от SortOrder таблицы SprintBacklogItems.
public static class BacklogOrdering
{
    private static BacklogItem[] Ordered(IEnumerable<BacklogItem> items) =>
        items.OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToArray();

    private static int FindNeighbor(BacklogItem[] items, int index, int direction)
    {
        if (direction is not (-1 or 1) || index < 0 || index >= items.Length ||
            !BacklogRules.CanEdit(items[index])) return -1;
        for (int i = index + direction; i >= 0 && i < items.Length; i += direction)
            if (BacklogRules.CanEdit(items[i])) return i;
        return -1;
    }

    public static bool CanMove(IEnumerable<BacklogItem> projectItems, int itemId, int direction)
    {
        var items = Ordered(projectItems);
        int index = Array.FindIndex(items, x => x.Id == itemId);
        return FindNeighbor(items, index, direction) >= 0;
    }

    public static IReadOnlyList<BacklogItem>? Move(
        IEnumerable<BacklogItem> projectItems, int itemId, int direction)
    {
        var items = Ordered(projectItems);
        int index = Array.FindIndex(items, x => x.Id == itemId);
        int neighbor = FindNeighbor(items, index, direction);
        if (neighbor < 0) return null;
        (items[index], items[neighbor]) = (items[neighbor], items[index]);
        return Normalize(items);
    }

    public static IReadOnlyList<BacklogItem>? Prioritize(IEnumerable<BacklogItem> projectItems)
    {
        var items = Ordered(projectItems);
        // Стабильная сортировка: одинаковый приоритет сохраняет исходный порядок.
        var eligible = items.Where(BacklogRules.CanEdit).OrderBy(PriorityRank).ToArray();
        int index = 0;
        bool changed = false;
        for (int i = 0; i < items.Length; i++)
        {
            if (!BacklogRules.CanEdit(items[i])) continue;
            var next = eligible[index++];
            changed |= items[i].Id != next.Id;
            items[i] = next;
        }
        return changed ? Normalize(items) : null;
    }

    private static int PriorityRank(BacklogItem item) => item.Priority switch
    {
        "High" => 0, "Medium" => 1, "Low" => 2, _ => 3
    };

    private static IReadOnlyList<BacklogItem> Normalize(BacklogItem[] items) =>
        items.Select((x, i) => x with { SortOrder = i + 1 }).ToArray();

    public static bool TryParsePoints(string? text, out int? points)
    {
        points = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!int.TryParse(text, out int value) || value < 0) return false;
        points = value;
        return true;
    }

    public static (int Estimated, long Total) EstimateSummary(IEnumerable<BacklogItem> items)
    {
        var estimated = items.Where(x => x.StoryPoints.HasValue).ToArray();
        return (estimated.Length, estimated.Sum(x => (long)x.StoryPoints!.Value));
    }
}
