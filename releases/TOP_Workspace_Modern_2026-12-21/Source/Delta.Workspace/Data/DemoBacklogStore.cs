using Delta.Workspace.Models;

namespace Delta.Workspace.Data;

// Временный источник данных для демонстрации интерфейса. Не является SQL-адаптером.
public interface IBacklogStore
{
    IReadOnlyList<ProjectOption> Projects { get; }
    IReadOnlyList<BacklogItem> List(int projectId);
    int Save(BacklogItem item);
    void UpdatePlanning(int projectId, int itemId, int? points, string priority);
    bool Move(int projectId, int itemId, int direction);
    bool Prioritize(int projectId);
    bool CanManage(int projectId);
    void Archive(int projectId, int itemId);
}

public sealed class DemoBacklogStore : IBacklogStore
{
    public IReadOnlyList<ProjectOption> Projects { get; } =
        [
            new(1, "TOP Workspace — Delta"),
            new(2, "Демонстрационный проект"),
            new(3, "Пустой тестовый проект")
        ];

    private readonly List<BacklogItem> items = [
        new(1, 1, null, "Создание элемента бэклога", "Как участник команды, хочу добавлять элементы для планирования работы.", "Элемент сохраняется и появляется в списке выбранного проекта.", "Story", "High", 5, "Ready", 1, 1, DateTime.UtcNow),
        new(2, 1, null, "Оценка сложности", "Указание оценки в Story Points.", "При отрицательной оценке сохранение отклоняется.", "Story", "High", 3, "Ready", 2, 1, DateTime.UtcNow),
        new(3, 1, null, "Фильтрация элементов", "Поиск по названию и фильтр статуса.", null, "Task", "Medium", null, "New", 3, 1, DateTime.UtcNow),
        new(4, 1, null, "Навигация к спринтам", "Общий раздел планирования спринтов.", "Раздел спринтов открывается для текущего проекта.", "Story", "Medium", 2, "InSprint", 4, 1, DateTime.UtcNow),
        new(5, 2, null, "Настроить демо-проект", null, null, "Task", "Low", null, "New", 1, 1, DateTime.UtcNow),
        new(6, 2, null, "Исправить название проекта", "Исправление отображаемого названия.", "Название полностью отображается в списке.", "Bug", "High", 0, "Done", 2, 1, DateTime.UtcNow)
    ];

    public bool CanManage(int projectId) => true;

    public void Archive(int projectId, int itemId)
    {
        var item = items.FirstOrDefault(x => x.ProjectId == projectId && x.Id == itemId);
        if (item is null || !BacklogRules.CanEdit(item)) throw new InvalidOperationException("Архивировать можно только элементы вне спринта.");
        items.Remove(item);
    }

    public IReadOnlyList<BacklogItem> List(int projectId) =>
        items.Where(x => x.ProjectId == projectId).OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToArray();

    public int Save(BacklogItem item)
    {
        if (!Projects.Any(p => p.Id == item.ProjectId))
            throw new InvalidOperationException("Проект не найден.");
        string? error = BacklogRules.Validate(item);
        if (error is not null) throw new InvalidOperationException(error);
        if (item.Id == 0)
        {
            if (!BacklogRules.CanSetStatus("New", item.Status))
                throw new InvalidOperationException("Новый элемент должен иметь статус New или Ready.");
            int id = items.Select(x => x.Id).DefaultIfEmpty(0).Max() + 1;
            items.Add(item with { Id = id });
            return id;
        }
        int index = items.FindIndex(x => x.Id == item.Id && x.ProjectId == item.ProjectId);
        if (index < 0) throw new InvalidOperationException("Элемент не найден.");
        var existing = items[index];
        if (!BacklogRules.CanEdit(existing))
            throw new InvalidOperationException("Изменение данного элемента требует согласованной операции спринта.");
        if (!BacklogRules.CanSetStatus(existing.Status, item.Status))
            throw new InvalidOperationException("Недопустимый переход статуса.");

        // Редактирование формы не меняет принадлежность, общую задачу или автора.
        items[index] = item with
        {
            ProjectId = existing.ProjectId,
            TaskId = existing.TaskId,
            CreatedByUserId = existing.CreatedByUserId,
            CreatedAt = existing.CreatedAt
        };
        return item.Id;
    }

    public void UpdatePlanning(int projectId, int itemId, int? points, string priority)
    {
        var existing = List(projectId).FirstOrDefault(x => x.Id == itemId)
            ?? throw new InvalidOperationException("Элемент не найден в выбранном проекте.");
        Save(existing with { StoryPoints = points, Priority = priority });
    }

    public bool Move(int projectId, int itemId, int direction)
    {
        var source = List(projectId);
        var existing = source.FirstOrDefault(x => x.Id == itemId);
        if (existing is null || !BacklogRules.CanEdit(existing))
            throw new InvalidOperationException("Можно перемещать только New/Ready выбранного проекта.");
        if (direction is not (-1 or 1))
            throw new InvalidOperationException("Некорректное направление перемещения.");
        return ApplyOrder(projectId, BacklogOrdering.Move(source, itemId, direction));
    }

    public bool Prioritize(int projectId)
    {
        if (!Projects.Any(p => p.Id == projectId))
            throw new InvalidOperationException("Проект не найден.");
        return ApplyOrder(projectId, BacklogOrdering.Prioritize(List(projectId)));
    }

    private bool ApplyOrder(int projectId, IReadOnlyList<BacklogItem>? newOrder)
    {
        if (newOrder is null) return false;
        var positions = newOrder.ToDictionary(x => x.Id, x => x.SortOrder);
        // Все позиции рассчитываются до изменения списка. Другие проекты и поля не затрагиваются.
        for (int i = 0; i < items.Count; i++)
            if (items[i].ProjectId == projectId && positions.TryGetValue(items[i].Id, out int order))
                items[i] = items[i] with { SortOrder = order };
        return true;
    }
}
