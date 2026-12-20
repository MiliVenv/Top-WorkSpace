using Top.Workspace.Core.Models;

namespace Top.Workspace.Core.Services;

/// <summary>
/// Сервис для работы с задачами: CRUD, назначение участников, теги, контроль долей вклада.
/// </summary>
public interface ITaskService
{
    /// <summary>Создать новую задачу.</summary>
    Task<int> CreateTaskAsync(TaskDto dto, int changedByUserId);

    /// <summary>Получить задачу по идентификатору с участниками и тегами.</summary>
    Task<TaskView?> GetTaskByIdAsync(int taskId);

    /// <summary>Получить все задачи проекта.</summary>
    Task<List<TaskView>> GetAllTasksAsync(int projectId);

    /// <summary>Обновить поля задачи.</summary>
    Task<bool> UpdateTaskAsync(int taskId, TaskDto dto, int changedByUserId);

    /// <summary>Удалить задачу и все связанные записи (участники, комментарии, история, теги).</summary>
    Task<bool> DeleteTaskAsync(int taskId);

    /// <summary>
    /// Назначить участников задачи.
    /// Основной исполнитель — ровно один. Соисполнителей и наблюдателей может быть несколько.
    /// Сумма процентов вклада primary + co_executor должна быть ровно 100%.
    /// </summary>
    Task<ContributionCheckResult> AssignParticipantsAsync(
        int taskId,
        List<ParticipantAssignment> participants,
        int changedByUserId);

    /// <summary>Получить текущую проверку суммы долей вклада для задачи.</summary>
    Task<ContributionCheckResult> CheckContributionAsync(int taskId);

    /// <summary>Назначить теги на задачу.</summary>
    Task<bool> AssignTagsAsync(int taskId, List<string> tagNames, int changedByUserId);

    /// <summary>Получить все теги.</summary>
    Task<List<TagView>> GetAllTagsAsync();

    /// <summary>Переместить задачу в колонку Kanban (обновляет board_column_id и status_id).</summary>
    Task<bool> MoveTaskToColumnAsync(int taskId, int columnId, int statusId, int changedByUserId);

    /// <summary>Добавить комментарий к задаче.</summary>
    Task<bool> AddCommentAsync(int taskId, int authorId, string body);

    /// <summary>Получить список комментариев к задаче.</summary>
    Task<List<string>> GetCommentsAsync(int taskId);

    /// <summary>Поиск задач по названию или описанию.</summary>
    Task<List<TaskView>> SearchTasksAsync(string query);

    /// <summary>Фильтр задач по исполнителю.</summary>
    Task<List<TaskView>> FilterByAssigneeAsync(int userId);

    /// <summary>Фильтр задач по приоритету.</summary>
    Task<List<TaskView>> FilterByPriorityAsync(string priority);

    /// <summary>Фильтр задач по сроку (дедлайну).</summary>
    Task<List<TaskView>> FilterByDueDateAsync(string dueDate);

    /// <summary>Получить связи проект-команда.</summary>
    Task<List<ProjectTeamView>> GetProjectTeamsAsync();
}
