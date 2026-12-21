namespace Top.Workspace.Core.Models;

/// <summary>
/// Данные задачи для создания или обновления (DTO).
/// Соответствует таблице <c>tasks</c> в защищённой базе данных.
/// </summary>
public sealed class TaskDto
{
    public int? Id { get; set; }
    public int ProjectId { get; set; }
    public int? BoardColumnId { get; set; }
    public int StatusId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int ReporterId { get; set; }
    public int? PrimaryAssigneeId { get; set; }
    public string Priority { get; set; } = "medium";
    public string? DueDate { get; set; }
    public List<string>? TagNames { get; set; }
}

/// <summary>
/// Полное представление задачи с участниками и тегами (для чтения).
/// </summary>
public sealed class TaskView
{
    public int Id { get; set; }
    public int ProjectId { get; set; }
    public int? BoardColumnId { get; set; }
    public int StatusId { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int ReporterId { get; set; }
    public string ReporterLogin { get; set; } = string.Empty;
    public int? PrimaryAssigneeId { get; set; }
    public string? PrimaryAssigneeLogin { get; set; }
    public string Priority { get; set; } = string.Empty;
    public string? DueDate { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string UpdatedAt { get; set; } = string.Empty;
    public List<TaskParticipantView> Participants { get; set; } = new();
    public List<string> Tags { get; set; } = new();
}

/// <summary>
/// Участник задачи с долей вклада.
/// Соответствует таблице <c>task_participants</c>.
/// </summary>
public sealed class TaskParticipantView
{
    public int UserId { get; set; }
    public string UserLogin { get; set; } = string.Empty;
    public string UserFullName { get; set; } = string.Empty;
    public string ParticipantRole { get; set; } = string.Empty; // primary, co_executor, watcher
    public decimal? ContributionPct { get; set; }
}

/// <summary>
/// Назначение участника на задачу (входные данные).
/// </summary>
public sealed class ParticipantAssignment
{
    public int UserId { get; set; }
    public string ParticipantRole { get; set; } = string.Empty;
    public decimal? ContributionPct { get; set; }
}

/// <summary>
/// Результат проверки суммы процентов вклада.
/// </summary>
public sealed class ContributionCheckResult
{
    public bool IsValid { get; set; }
    public decimal TotalPercent { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Информация о теге.
/// Соответствует таблице <c>tags</c>.
/// </summary>
public sealed class TagView
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = string.Empty;
}

/// <summary>
/// Информация о связи проекта с командой.
/// Соответствует таблице <c>project_teams</c>.
/// </summary>
public sealed class ProjectTeamView
{
    public int ProjectId { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public int TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string AccessRole { get; set; } = string.Empty;
}
