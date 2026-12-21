using Microsoft.Data.Sqlite;
using Top.Workspace.Core.Data;
using Top.Workspace.Core.Models;
using Top.Workspace.Core.Validation;

namespace Top.Workspace.Core.Services;

/// <inheritdoc cref="ITaskService"/>
public sealed class TaskService : ITaskService, IDisposable
{
    private readonly DatabaseConnection _db;
    private readonly ContributionValidator _validator = new();

    public TaskService(DatabaseConnection db)
    {
        _db = db;
        _db.Open();
    }

    public async Task<int> CreateTaskAsync(TaskDto dto, int changedByUserId)
    {
        if (string.IsNullOrWhiteSpace(dto.Title))
            throw new ArgumentException("Название задачи не может быть пустым.", nameof(dto.Title));
        if (dto.ReporterId != changedByUserId)
            throw new InvalidOperationException("Автор новой задачи должен совпадать с текущим пользователем.");

        const string sql = @"
            INSERT INTO tasks (project_id, board_column_id, status_id, title, description,
                               reporter_id, primary_assignee_id, priority, due_date, created_at, updated_at)
            VALUES (@projectId, @boardColumnId, @statusId, @title, @description,
                    @reporterId, @primaryAssigneeId, @priority, @dueDate, datetime('now'), datetime('now'));
            SELECT last_insert_rowid();";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@projectId", dto.ProjectId);
        cmd.Parameters.AddWithValue("@boardColumnId", (object?)dto.BoardColumnId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@statusId", dto.StatusId);
        cmd.Parameters.AddWithValue("@title", dto.Title);
        cmd.Parameters.AddWithValue("@description", (object?)dto.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@reporterId", dto.ReporterId);
        cmd.Parameters.AddWithValue("@primaryAssigneeId", (object?)dto.PrimaryAssigneeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@priority", dto.Priority);
        cmd.Parameters.AddWithValue("@dueDate", (object?)dto.DueDate ?? DBNull.Value);

        var id = Convert.ToInt32(await cmd.ExecuteScalarAsync());

        await MirrorToBacklogAsync(id, dto, changedByUserId);

        // Теги, если переданы
        if (dto.TagNames is { Count: > 0 })
        {
            await AssignTagsAsync(id, dto.TagNames, changedByUserId);
        }

        // Запись в историю создания
        await WriteHistoryAsync(id, changedByUserId, "created", null, $"Задача создана: {dto.Title}");

        return id;
    }

    public async Task<TaskView?> GetTaskByIdAsync(int taskId)
    {
        const string sql = @"
            SELECT t.id, t.project_id, t.board_column_id, t.status_id,
                   ts.code AS status_code, ts.name AS status_name,
                   t.title, t.description, t.reporter_id,
                   u1.login AS reporter_login,
                   t.primary_assignee_id,
                   u2.login AS primary_assignee_login,
                   t.priority, t.due_date, t.created_at, t.updated_at
            FROM tasks t
            JOIN task_statuses ts ON ts.id = t.status_id
            LEFT JOIN users u1 ON u1.id = t.reporter_id
            LEFT JOIN users u2 ON u2.id = t.primary_assignee_id
            WHERE t.id = @id AND t.is_archived = 0";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@id", taskId);

        using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        var view = new TaskView
        {
            Id = reader.GetInt32(reader.GetOrdinal("id")),
            ProjectId = reader.GetInt32(reader.GetOrdinal("project_id")),
            BoardColumnId = reader.IsDBNull(reader.GetOrdinal("board_column_id")) ? null : reader.GetInt32(reader.GetOrdinal("board_column_id")),
            StatusId = reader.GetInt32(reader.GetOrdinal("status_id")),
            StatusCode = reader.GetString(reader.GetOrdinal("status_code")),
            StatusName = reader.GetString(reader.GetOrdinal("status_name")),
            Title = reader.GetString(reader.GetOrdinal("title")),
            Description = reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString(reader.GetOrdinal("description")),
            ReporterId = reader.GetInt32(reader.GetOrdinal("reporter_id")),
            ReporterLogin = reader.GetString(reader.GetOrdinal("reporter_login")),
            PrimaryAssigneeId = reader.IsDBNull(reader.GetOrdinal("primary_assignee_id")) ? null : reader.GetInt32(reader.GetOrdinal("primary_assignee_id")),
            PrimaryAssigneeLogin = reader.IsDBNull(reader.GetOrdinal("primary_assignee_login")) ? null : reader.GetString(reader.GetOrdinal("primary_assignee_login")),
            Priority = reader.GetString(reader.GetOrdinal("priority")),
            DueDate = reader.IsDBNull(reader.GetOrdinal("due_date")) ? null : reader.GetString(reader.GetOrdinal("due_date")),
            CreatedAt = reader.GetString(reader.GetOrdinal("created_at")),
            UpdatedAt = reader.GetString(reader.GetOrdinal("updated_at")),
        };

        // Участники
        await LoadParticipantsAsync(view, taskId);

        // Теги
        await LoadTagsAsync(view, taskId);

        return view;
    }

    public async Task<List<TaskView>> GetAllTasksAsync(int projectId)
    {
        const string sql = @"
            SELECT t.id, t.project_id, t.board_column_id, t.status_id, ts.code AS status_code, ts.name AS status_name,
                   t.title, t.description, t.due_date, t.reporter_id, u1.login AS reporter_login,
                   t.primary_assignee_id, u2.login AS primary_assignee_login,
                   t.priority, t.created_at
            FROM tasks t
            JOIN task_statuses ts ON ts.id = t.status_id
            LEFT JOIN users u1 ON u1.id = t.reporter_id
            LEFT JOIN users u2 ON u2.id = t.primary_assignee_id
            WHERE t.project_id = @projectId AND t.is_archived = 0
            ORDER BY t.created_at DESC";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@projectId", projectId);

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<TaskView>();
        while (await reader.ReadAsync())
        {
            var view = new TaskView
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                ProjectId = projectId,
                BoardColumnId = reader.IsDBNull(reader.GetOrdinal("board_column_id")) ? null : reader.GetInt32(reader.GetOrdinal("board_column_id")),
                Description = reader.IsDBNull(reader.GetOrdinal("description")) ? null : reader.GetString(reader.GetOrdinal("description")),
                DueDate = reader.IsDBNull(reader.GetOrdinal("due_date")) ? null : reader.GetString(reader.GetOrdinal("due_date")),
                StatusId = reader.GetInt32(reader.GetOrdinal("status_id")),
                StatusCode = reader.GetString(reader.GetOrdinal("status_code")),
                StatusName = reader.GetString(reader.GetOrdinal("status_name")),
                Title = reader.GetString(reader.GetOrdinal("title")),
                ReporterId = reader.GetInt32(reader.GetOrdinal("reporter_id")),
                ReporterLogin = reader.GetString(reader.GetOrdinal("reporter_login")),
                PrimaryAssigneeId = reader.IsDBNull(reader.GetOrdinal("primary_assignee_id")) ? null : reader.GetInt32(reader.GetOrdinal("primary_assignee_id")),
                PrimaryAssigneeLogin = reader.IsDBNull(reader.GetOrdinal("primary_assignee_login")) ? null : reader.GetString(reader.GetOrdinal("primary_assignee_login")),
                Priority = reader.GetString(reader.GetOrdinal("priority")),
                CreatedAt = reader.GetString(reader.GetOrdinal("created_at")),
                Participants = new(),
                Tags = new()
            };

            await LoadParticipantsAsync(view, view.Id);
            await LoadTagsAsync(view, view.Id);

            list.Add(view);
        }
        return list;
    }

    public async Task<bool> UpdateTaskAsync(int taskId, TaskDto dto, int changedByUserId)
    {
        var existing = await GetTaskByIdAsync(taskId);
        if (existing is null)
            return false;
        if (!await CanModifyAsync(existing, changedByUserId))
            throw new InvalidOperationException("Изменять задачу может её автор, исполнитель или руководитель Scrum-проекта.");

        var changes = new List<(string Field, string? OldValue, string? NewValue)>();

        if (existing.Title != dto.Title) changes.Add(("title", existing.Title, dto.Title));
        if (existing.Description != dto.Description) changes.Add(("description", existing.Description, dto.Description));
        if (existing.StatusId != dto.StatusId) changes.Add(("status_id", existing.StatusId.ToString(), dto.StatusId.ToString()));
        if (existing.BoardColumnId != dto.BoardColumnId)
            changes.Add(("board_column_id", existing.BoardColumnId?.ToString(), dto.BoardColumnId?.ToString()));
        if (existing.PrimaryAssigneeId != dto.PrimaryAssigneeId)
            changes.Add(("primary_assignee_id", existing.PrimaryAssigneeId?.ToString(), dto.PrimaryAssigneeId?.ToString()));
        if (existing.Priority != dto.Priority) changes.Add(("priority", existing.Priority, dto.Priority));
        if (existing.DueDate != dto.DueDate) changes.Add(("due_date", existing.DueDate, dto.DueDate));

        const string sql = @"
            UPDATE tasks
            SET board_column_id = @boardColumnId,
                status_id = @statusId,
                title = @title,
                description = @description,
                primary_assignee_id = @primaryAssigneeId,
                priority = @priority,
                due_date = @dueDate,
                updated_at = datetime('now')
            WHERE id = @id";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@id", taskId);
        cmd.Parameters.AddWithValue("@boardColumnId", (object?)dto.BoardColumnId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@statusId", dto.StatusId);
        cmd.Parameters.AddWithValue("@title", dto.Title);
        cmd.Parameters.AddWithValue("@description", (object?)dto.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@primaryAssigneeId", (object?)dto.PrimaryAssigneeId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@priority", dto.Priority);
        cmd.Parameters.AddWithValue("@dueDate", (object?)dto.DueDate ?? DBNull.Value);

        var rows = await cmd.ExecuteNonQueryAsync();

        foreach (var (field, oldVal, newVal) in changes)
        {
            await WriteHistoryAsync(taskId, changedByUserId, field, oldVal, newVal);
        }

        await MirrorToBacklogAsync(taskId, dto, changedByUserId);

        // Обновить теги, если переданы
        if (dto.TagNames is not null)
        {
            await AssignTagsAsync(taskId, dto.TagNames, changedByUserId);
        }

        return rows > 0;
    }

    public async Task<bool> DeleteTaskAsync(int taskId, int changedByUserId)
    {
        var existing = await GetTaskByIdAsync(taskId);
        if (existing is null) return false;
        if (existing.ReporterId != changedByUserId && !await IsPlannerAsync(existing.ProjectId, changedByUserId))
            throw new InvalidOperationException("Архивировать задачу может её автор или руководитель Scrum-проекта.");
        if (await HasTableAsync("BacklogItems"))
        {
            using var check = _db.Connection.CreateCommand();
            check.CommandText = "SELECT count(*) FROM SprintBacklogItems s JOIN BacklogItems b ON b.Id=s.BacklogItemId WHERE b.TaskId=@id AND s.IsCurrentPlacement=1";
            check.Parameters.AddWithValue("@id", taskId);
            if (Convert.ToInt32(await check.ExecuteScalarAsync()) > 0)
                throw new InvalidOperationException("Нельзя архивировать задачу, включённую в спринт.");
        }
        const string sql = "UPDATE tasks SET is_archived = 1, updated_at = datetime('now') WHERE id = @id AND is_archived = 0";
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@id", taskId);
        var rows = await cmd.ExecuteNonQueryAsync();
        if (rows > 0)
        {
            if (await HasTableAsync("BacklogItems"))
            {
                using var backlog = _db.Connection.CreateCommand();
                backlog.CommandText = "UPDATE BacklogItems SET IsArchived=1 WHERE TaskId=@id";
                backlog.Parameters.AddWithValue("@id", taskId);
                await backlog.ExecuteNonQueryAsync();
            }
            await WriteHistoryAsync(taskId, changedByUserId, "archived", "0", "1");
        }
        return rows > 0;
    }

    public async Task<ContributionCheckResult> AssignParticipantsAsync(
        int taskId,
        List<ParticipantAssignment> participants,
        int changedByUserId)
    {
        var task = await GetTaskByIdAsync(taskId) ?? throw new InvalidOperationException("Задача не найдена.");
        if (task.ReporterId != changedByUserId && !await IsPlannerAsync(task.ProjectId, changedByUserId))
            throw new InvalidOperationException("Назначать участников может автор задачи или руководитель Scrum-проекта.");
        // Сначала валидируем — если не прошло, старые участники остаются нетронутыми
        var check = _validator.Validate(participants);
        if (!check.IsValid)
            return check;

        // Удаляем старых участников
        using (var delCmd = _db.Connection.CreateCommand())
        {
            delCmd.CommandText = "DELETE FROM task_participants WHERE task_id = @taskId";
            delCmd.Parameters.AddWithValue("@taskId", taskId);
            await delCmd.ExecuteNonQueryAsync();
        }

        // Вставляем новых участников
        foreach (var p in participants)
        {
            const string sql = @"
                INSERT INTO task_participants (task_id, user_id, participant_role, contribution_pct)
                VALUES (@taskId, @userId, @role, @pct)";
            using var cmd = _db.Connection.CreateCommand();
            cmd.CommandText = sql;
            cmd.Parameters.AddWithValue("@taskId", taskId);
            cmd.Parameters.AddWithValue("@userId", p.UserId);
            cmd.Parameters.AddWithValue("@role", p.ParticipantRole);
            cmd.Parameters.AddWithValue("@pct", (object?)p.ContributionPct ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        // История изменения состава участников
        await WriteHistoryAsync(taskId, changedByUserId, "participants", null,
            $"Обновлён состав участников: {participants.Count} человек");

        return check;
    }

    public async Task<ContributionCheckResult> CheckContributionAsync(int taskId)
    {
        const string sql = @"
            SELECT task_id, total_pct, check_status
            FROM v_task_contribution_check
            WHERE task_id = @taskId";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@taskId", taskId);

        using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return new ContributionCheckResult
            {
                IsValid = false,
                TotalPercent = 0,
                ErrorMessage = "Задача не найдена"
            };
        }

        var total = reader.GetDecimal(reader.GetOrdinal("total_pct"));
        var status = reader.GetString(reader.GetOrdinal("check_status"));

        return new ContributionCheckResult
        {
            IsValid = status == "OK",
            TotalPercent = total,
            ErrorMessage = status == "OK" ? null : $"Сумма долей = {total}%, требуется 100%"
        };
    }

    public async Task<bool> AssignTagsAsync(int taskId, List<string> tagNames, int changedByUserId)
    {
        var task = await GetTaskByIdAsync(taskId) ?? throw new InvalidOperationException("Задача не найдена.");
        if (!await CanModifyAsync(task, changedByUserId))
            throw new InvalidOperationException("Изменять теги может автор, исполнитель или руководитель Scrum-проекта.");
        // Удаляем старые теги задачи
        using (var delCmd = _db.Connection.CreateCommand())
        {
            delCmd.CommandText = "DELETE FROM task_tags WHERE task_id = @taskId";
            delCmd.Parameters.AddWithValue("@taskId", taskId);
            await delCmd.ExecuteNonQueryAsync();
        }

        foreach (var tagName in tagNames)
        {
            // Находим или создаём тег
            int tagId;
            using (var selCmd = _db.Connection.CreateCommand())
            {
                selCmd.CommandText = "SELECT id FROM tags WHERE name = @name";
                selCmd.Parameters.AddWithValue("@name", tagName);
                var result = await selCmd.ExecuteScalarAsync();
                if (result is null)
                {
                    using var insCmd = _db.Connection.CreateCommand();
                    insCmd.CommandText = "INSERT INTO tags (name, color_hex) VALUES (@name, '#64748B'); SELECT last_insert_rowid();";
                    insCmd.Parameters.AddWithValue("@name", tagName);
                    tagId = Convert.ToInt32(await insCmd.ExecuteScalarAsync());
                }
                else
                {
                    tagId = Convert.ToInt32(result);
                }
            }

            using var linkCmd = _db.Connection.CreateCommand();
            linkCmd.CommandText = "INSERT OR IGNORE INTO task_tags (task_id, tag_id) VALUES (@taskId, @tagId)";
            linkCmd.Parameters.AddWithValue("@taskId", taskId);
            linkCmd.Parameters.AddWithValue("@tagId", tagId);
            await linkCmd.ExecuteNonQueryAsync();
        }

        await WriteHistoryAsync(taskId, changedByUserId, "tags", null,
            $"Обновлены теги: {string.Join(", ", tagNames)}");

        return true;
    }

    public async Task<List<TagView>> GetAllTagsAsync()
    {
        const string sql = "SELECT id, name, color_hex FROM tags ORDER BY name";
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<TagView>();
        while (await reader.ReadAsync())
        {
            list.Add(new TagView
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                Name = reader.GetString(reader.GetOrdinal("name")),
                ColorHex = reader.GetString(reader.GetOrdinal("color_hex"))
            });
        }
        return list;
    }

    public async Task<List<ProjectTeamView>> GetProjectTeamsAsync()
    {
        const string sql = @"
            SELECT p.id AS project_id, p.name AS project_name,
                   t.id AS team_id, t.name AS team_name,
                   pt.access_role
            FROM project_teams pt
            JOIN projects p ON p.id = pt.project_id
            JOIN teams t ON t.id = pt.team_id
            ORDER BY p.name, t.name";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<ProjectTeamView>();
        while (await reader.ReadAsync())
        {
            list.Add(new ProjectTeamView
            {
                ProjectId = reader.GetInt32(reader.GetOrdinal("project_id")),
                ProjectName = reader.GetString(reader.GetOrdinal("project_name")),
                TeamId = reader.GetInt32(reader.GetOrdinal("team_id")),
                TeamName = reader.GetString(reader.GetOrdinal("team_name")),
                AccessRole = reader.GetString(reader.GetOrdinal("access_role"))
            });
        }
        return list;
    }

    public async Task<List<TaskView>> SearchTasksAsync(string query)
    {
        const string sql = @"
            SELECT t.id, t.project_id, t.board_column_id, t.status_id, ts.code AS status_code, ts.name AS status_name,
                   t.title, t.description, t.due_date, t.reporter_id, u1.login AS reporter_login,
                   t.primary_assignee_id, u2.login AS primary_assignee_login,
                   t.priority, t.due_date, t.created_at
            FROM tasks t
            JOIN task_statuses ts ON ts.id = t.status_id
            LEFT JOIN users u1 ON u1.id = t.reporter_id
            LEFT JOIN users u2 ON u2.id = t.primary_assignee_id
            WHERE t.is_archived=0 AND (t.title LIKE @query OR t.description LIKE @query)";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@query", $"%{query}%");

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<TaskView>();
        while (await reader.ReadAsync())
        {
            list.Add(new TaskView
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                ProjectId = 0,
                StatusId = reader.GetInt32(reader.GetOrdinal("status_id")),
                StatusCode = reader.GetString(reader.GetOrdinal("status_code")),
                StatusName = reader.GetString(reader.GetOrdinal("status_name")),
                Title = reader.GetString(reader.GetOrdinal("title")),
                ReporterId = reader.GetInt32(reader.GetOrdinal("reporter_id")),
                ReporterLogin = reader.GetString(reader.GetOrdinal("reporter_login")),
                PrimaryAssigneeId = reader.IsDBNull(reader.GetOrdinal("primary_assignee_id")) ? null : reader.GetInt32(reader.GetOrdinal("primary_assignee_id")),
                PrimaryAssigneeLogin = reader.IsDBNull(reader.GetOrdinal("primary_assignee_login")) ? null : reader.GetString(reader.GetOrdinal("primary_assignee_login")),
                Priority = reader.GetString(reader.GetOrdinal("priority")),
                DueDate = reader.IsDBNull(reader.GetOrdinal("due_date")) ? null : reader.GetString(reader.GetOrdinal("due_date")),
                CreatedAt = reader.GetString(reader.GetOrdinal("created_at")),
                Participants = new(),
                Tags = new()
            });
        }
        return list;
    }

    public async Task<List<TaskView>> FilterByAssigneeAsync(int userId)
    {
        const string sql = @"
            SELECT t.id, t.project_id, t.board_column_id, t.status_id, ts.code AS status_code, ts.name AS status_name,
                   t.title, t.description, t.due_date, t.reporter_id, u1.login AS reporter_login,
                   t.primary_assignee_id, u2.login AS primary_assignee_login,
                   t.priority, t.due_date, t.created_at
            FROM tasks t
            JOIN task_statuses ts ON ts.id = t.status_id
            LEFT JOIN users u1 ON u1.id = t.reporter_id
            LEFT JOIN users u2 ON u2.id = t.primary_assignee_id
            WHERE t.primary_assignee_id = @userId AND t.is_archived=0";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@userId", userId);

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<TaskView>();
        while (await reader.ReadAsync())
        {
            list.Add(new TaskView
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                ProjectId = 0,
                StatusId = reader.GetInt32(reader.GetOrdinal("status_id")),
                StatusCode = reader.GetString(reader.GetOrdinal("status_code")),
                StatusName = reader.GetString(reader.GetOrdinal("status_name")),
                Title = reader.GetString(reader.GetOrdinal("title")),
                ReporterId = reader.GetInt32(reader.GetOrdinal("reporter_id")),
                ReporterLogin = reader.GetString(reader.GetOrdinal("reporter_login")),
                PrimaryAssigneeId = reader.IsDBNull(reader.GetOrdinal("primary_assignee_id")) ? null : reader.GetInt32(reader.GetOrdinal("primary_assignee_id")),
                PrimaryAssigneeLogin = reader.IsDBNull(reader.GetOrdinal("primary_assignee_login")) ? null : reader.GetString(reader.GetOrdinal("primary_assignee_login")),
                Priority = reader.GetString(reader.GetOrdinal("priority")),
                DueDate = reader.IsDBNull(reader.GetOrdinal("due_date")) ? null : reader.GetString(reader.GetOrdinal("due_date")),
                CreatedAt = reader.GetString(reader.GetOrdinal("created_at")),
                Participants = new(),
                Tags = new()
            });
        }
        return list;
    }

    public async Task<List<TaskView>> FilterByPriorityAsync(string priority)
    {
        const string sql = @"
            SELECT t.id, t.project_id, t.board_column_id, t.status_id, ts.code AS status_code, ts.name AS status_name,
                   t.title, t.description, t.due_date, t.reporter_id, u1.login AS reporter_login,
                   t.primary_assignee_id, u2.login AS primary_assignee_login,
                   t.priority, t.due_date, t.created_at
            FROM tasks t
            JOIN task_statuses ts ON ts.id = t.status_id
            LEFT JOIN users u1 ON u1.id = t.reporter_id
            LEFT JOIN users u2 ON u2.id = t.primary_assignee_id
            WHERE t.priority = @priority AND t.is_archived=0";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@priority", priority);

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<TaskView>();
        while (await reader.ReadAsync())
        {
            list.Add(new TaskView
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                ProjectId = 0,
                StatusId = reader.GetInt32(reader.GetOrdinal("status_id")),
                StatusCode = reader.GetString(reader.GetOrdinal("status_code")),
                StatusName = reader.GetString(reader.GetOrdinal("status_name")),
                Title = reader.GetString(reader.GetOrdinal("title")),
                ReporterId = reader.GetInt32(reader.GetOrdinal("reporter_id")),
                ReporterLogin = reader.GetString(reader.GetOrdinal("reporter_login")),
                PrimaryAssigneeId = reader.IsDBNull(reader.GetOrdinal("primary_assignee_id")) ? null : reader.GetInt32(reader.GetOrdinal("primary_assignee_id")),
                PrimaryAssigneeLogin = reader.IsDBNull(reader.GetOrdinal("primary_assignee_login")) ? null : reader.GetString(reader.GetOrdinal("primary_assignee_login")),
                Priority = reader.GetString(reader.GetOrdinal("priority")),
                DueDate = reader.IsDBNull(reader.GetOrdinal("due_date")) ? null : reader.GetString(reader.GetOrdinal("due_date")),
                CreatedAt = reader.GetString(reader.GetOrdinal("created_at")),
                Participants = new(),
                Tags = new()
            });
        }
        return list;
    }

    public async Task<List<TaskView>> FilterByDueDateAsync(string dueDate)
    {
        const string sql = @"
            SELECT t.id, t.project_id, t.board_column_id, t.status_id, ts.code AS status_code, ts.name AS status_name,
                   t.title, t.description, t.due_date, t.reporter_id, u1.login AS reporter_login,
                   t.primary_assignee_id, u2.login AS primary_assignee_login,
                   t.priority, t.due_date, t.created_at
            FROM tasks t
            JOIN task_statuses ts ON ts.id = t.status_id
            LEFT JOIN users u1 ON u1.id = t.reporter_id
            LEFT JOIN users u2 ON u2.id = t.primary_assignee_id
            WHERE t.due_date = @dueDate AND t.is_archived=0";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@dueDate", dueDate);

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<TaskView>();
        while (await reader.ReadAsync())
        {
            list.Add(new TaskView
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                ProjectId = 0,
                StatusId = reader.GetInt32(reader.GetOrdinal("status_id")),
                StatusCode = reader.GetString(reader.GetOrdinal("status_code")),
                StatusName = reader.GetString(reader.GetOrdinal("status_name")),
                Title = reader.GetString(reader.GetOrdinal("title")),
                ReporterId = reader.GetInt32(reader.GetOrdinal("reporter_id")),
                ReporterLogin = reader.GetString(reader.GetOrdinal("reporter_login")),
                PrimaryAssigneeId = reader.IsDBNull(reader.GetOrdinal("primary_assignee_id")) ? null : reader.GetInt32(reader.GetOrdinal("primary_assignee_id")),
                PrimaryAssigneeLogin = reader.IsDBNull(reader.GetOrdinal("primary_assignee_login")) ? null : reader.GetString(reader.GetOrdinal("primary_assignee_login")),
                Priority = reader.GetString(reader.GetOrdinal("priority")),
                DueDate = reader.IsDBNull(reader.GetOrdinal("due_date")) ? null : reader.GetString(reader.GetOrdinal("due_date")),
                CreatedAt = reader.GetString(reader.GetOrdinal("created_at")),
                Participants = new(),
                Tags = new()
            });
        }
        return list;
    }

    public async Task<bool> MoveTaskToColumnAsync(int taskId, int columnId, int statusId, int changedByUserId)
    {
        // Сохраняем старый статус для истории
        var existingTask = await GetTaskByIdAsync(taskId);
        if (existingTask is null)
            return false;
        if (!await CanModifyAsync(existingTask, changedByUserId))
            throw new InvalidOperationException("Перемещать задачу может её автор, исполнитель или руководитель Scrum-проекта.");

        int? sprintPlacementId = null, sprintId = null, backlogId = null;
        string? previousBoardStatus = null;
        if (await HasTableAsync("SprintBacklogItems"))
        {
            using var sprintCheck = _db.Connection.CreateCommand();
            sprintCheck.CommandText = """
                SELECT s.Id,s.SprintId,s.BacklogItemId,s.BoardStatus,s.AssigneeUserId
                FROM SprintBacklogItems s JOIN BacklogItems b ON b.Id=s.BacklogItemId
                JOIN Sprints sp ON sp.Id=s.SprintId
                WHERE b.TaskId=@task AND s.IsCurrentPlacement=1 AND sp.Status='Active'
                """;
            sprintCheck.Parameters.AddWithValue("@task", taskId);
            using var reader = await sprintCheck.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                if (reader.IsDBNull(4) || reader.GetInt32(4) != changedByUserId)
                    throw new InvalidOperationException("Статус задачи активного спринта меняет её исполнитель.");
                sprintPlacementId=reader.GetInt32(0);sprintId=reader.GetInt32(1);
                backlogId=reader.GetInt32(2);previousBoardStatus=reader.GetString(3);
            }
        }

        var oldStatusId = existingTask.StatusId;
        var oldBoardColumnId = existingTask.BoardColumnId;

        const string sql = @"
            UPDATE tasks
            SET board_column_id = @columnId,
                status_id = @statusId,
                updated_at = datetime('now')
            WHERE id = @taskId";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@taskId", taskId);
        cmd.Parameters.AddWithValue("@columnId", (object?)columnId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@statusId", statusId);
        var rows = await cmd.ExecuteNonQueryAsync();

        if (rows > 0)
        {
            if (sprintPlacementId is int placement && sprintId is int sprint && backlogId is int backlog)
            {
                string newStatus = statusId switch { 2 => "в работе", 3 => "на проверке", 4 => "выполнен", _ => "не начат" };
                using var sync = _db.Connection.CreateCommand();
                sync.CommandText = """
                    UPDATE SprintBacklogItems SET BoardStatus=@board WHERE Id=@placement;
                    UPDATE BacklogItems SET Status=@backlogStatus WHERE Id=@backlog;
                    INSERT INTO SprintItemHistory(SprintBacklogItemId,SprintId,ChangedByUserId,FieldName,OldValue,NewValue)
                    SELECT @placement,@sprint,@actor,'BoardStatus',@old,@board WHERE @old<>@board;
                    INSERT INTO SprintDailyBurndown(SprintId,RecordDate,RemainingStoryPoints,CompletedStoryPoints,RemainingTasksCount)
                    SELECT @sprint,date('now'),
                           coalesce(sum(CASE WHEN BoardStatus<>'выполнен' THEN StoryPointsAtPlanning ELSE 0 END),0),
                           coalesce(sum(CASE WHEN BoardStatus='выполнен' THEN StoryPointsAtPlanning ELSE 0 END),0),
                           coalesce(sum(CASE WHEN BoardStatus<>'выполнен' THEN 1 ELSE 0 END),0)
                    FROM SprintBacklogItems WHERE SprintId=@sprint AND IsCurrentPlacement=1
                    ON CONFLICT(SprintId,RecordDate) DO UPDATE SET
                    RemainingStoryPoints=excluded.RemainingStoryPoints,CompletedStoryPoints=excluded.CompletedStoryPoints,
                    RemainingTasksCount=excluded.RemainingTasksCount;
                    """;
                sync.Parameters.AddWithValue("@board", newStatus);
                sync.Parameters.AddWithValue("@placement", placement);
                sync.Parameters.AddWithValue("@backlogStatus", statusId==4 ? "Done" : "InSprint");
                sync.Parameters.AddWithValue("@backlog", backlog);
                sync.Parameters.AddWithValue("@sprint", sprint);
                sync.Parameters.AddWithValue("@actor", changedByUserId);
                sync.Parameters.AddWithValue("@old", previousBoardStatus ?? "не начат");
                await sync.ExecuteNonQueryAsync();
            }
            // История изменения статуса и колонки
            await WriteHistoryAsync(taskId, changedByUserId, "status_id", oldStatusId.ToString(), statusId.ToString());
            await WriteHistoryAsync(taskId, changedByUserId, "board_column_id", oldBoardColumnId?.ToString(), columnId.ToString());
        }

        return rows > 0;
    }

    public async Task<bool> AddCommentAsync(int taskId, int authorId, string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return false;
        var task = await GetTaskByIdAsync(taskId) ?? throw new InvalidOperationException("Задача не найдена.");
        if (!await CanModifyAsync(task, authorId))
            throw new InvalidOperationException("Добавлять комментарии может участник задачи или руководитель Scrum-проекта.");

        const string sql = @"
            INSERT INTO task_comments (task_id, author_id, body, created_at)
            VALUES (@taskId, @authorId, @body, datetime('now'))";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@taskId", taskId);
        cmd.Parameters.AddWithValue("@authorId", authorId);
        cmd.Parameters.AddWithValue("@body", body);
        var rows = await cmd.ExecuteNonQueryAsync();

        if (rows > 0)
        {
            await WriteHistoryAsync(taskId, authorId, "comment_added", null, $"Добавлен комментарий: {body}");
        }

        return rows > 0;
    }

    public async Task<List<string>> GetCommentsAsync(int taskId)
    {
        const string sql = @"
            SELECT body FROM task_comments WHERE task_id = @taskId ORDER BY created_at";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@taskId", taskId);

        using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<string>();
        while (await reader.ReadAsync())
        {
            list.Add(reader.GetString(reader.GetOrdinal("body")));
        }
        return list;
    }

    private async Task LoadParticipantsAsync(TaskView view, int taskId)
    {
        const string partSql = @"
            SELECT tp.user_id, u.login, u.full_name, tp.participant_role, tp.contribution_pct
            FROM task_participants tp
            JOIN users u ON u.id = tp.user_id
            WHERE tp.task_id = @taskId";

        using var partCmd = _db.Connection.CreateCommand();
        partCmd.CommandText = partSql;
        partCmd.Parameters.AddWithValue("@taskId", taskId);

        using var partReader = await partCmd.ExecuteReaderAsync();
        while (await partReader.ReadAsync())
        {
            view.Participants.Add(new TaskParticipantView
            {
                UserId = partReader.GetInt32(partReader.GetOrdinal("user_id")),
                UserLogin = partReader.GetString(partReader.GetOrdinal("login")),
                UserFullName = partReader.GetString(partReader.GetOrdinal("full_name")),
                ParticipantRole = partReader.GetString(partReader.GetOrdinal("participant_role")),
                ContributionPct = partReader.IsDBNull(partReader.GetOrdinal("contribution_pct"))
                    ? null
                    : partReader.GetDecimal(partReader.GetOrdinal("contribution_pct"))
            });
        }
    }

    private async Task LoadTagsAsync(TaskView view, int taskId)
    {
        const string tagSql = @"
            SELECT t.name
            FROM task_tags tt
            JOIN tags t ON t.id = tt.tag_id
            WHERE tt.task_id = @taskId
            ORDER BY t.name";

        using var tagCmd = _db.Connection.CreateCommand();
        tagCmd.CommandText = tagSql;
        tagCmd.Parameters.AddWithValue("@taskId", taskId);

        using var tagReader = await tagCmd.ExecuteReaderAsync();
        while (await tagReader.ReadAsync())
        {
            view.Tags.Add(tagReader.GetString(tagReader.GetOrdinal("name")));
        }
    }

    private async Task WriteHistoryAsync(int taskId, int? changedBy, string fieldName, string? oldValue, string? newValue)
    {
        const string sql = @"
            INSERT INTO task_history (task_id, changed_by, field_name, old_value, new_value, changed_at)
            VALUES (@taskId, @changedBy, @fieldName, @oldValue, @newValue, datetime('now'))";

        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@taskId", taskId);
        cmd.Parameters.AddWithValue("@changedBy", (object?)changedBy ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@fieldName", fieldName);
        cmd.Parameters.AddWithValue("@oldValue", (object?)oldValue ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@newValue", (object?)newValue ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync();
    }

    private async Task<bool> HasTableAsync(string table)
    {
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND lower(name)=lower(@name)";
        cmd.Parameters.AddWithValue("@name", table);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }

    private async Task<bool> IsPlannerAsync(int projectId, int userId)
    {
        if (!await HasTableAsync("ScrumProjects")) return false;
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = "SELECT count(*) FROM ScrumProjects WHERE ProjectId=@project AND (ProductOwnerUserId=@user OR ScrumMasterUserId=@user)";
        cmd.Parameters.AddWithValue("@project", projectId);
        cmd.Parameters.AddWithValue("@user", userId);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
    }

    private async Task<bool> CanModifyAsync(TaskView task, int userId) =>
        task.ReporterId == userId || task.PrimaryAssigneeId == userId || await IsPlannerAsync(task.ProjectId, userId);

    private async Task MirrorToBacklogAsync(int taskId, TaskDto dto, int actorId)
    {
        if (!await HasTableAsync("BacklogItems")) return;
        using var cmd = _db.Connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO BacklogItems(ProjectId,TaskId,Title,Description,ItemType,Priority,Status,SortOrder,CreatedByUserId,IsArchived)
            SELECT @project,@task,@title,@description,'Task',@priority,'New',
                   (SELECT coalesce(max(SortOrder),0)+1 FROM BacklogItems WHERE ProjectId=@project),@actor,0
            WHERE NOT EXISTS(SELECT 1 FROM BacklogItems WHERE TaskId=@task);
            UPDATE BacklogItems SET Title=@title,Description=@description,Priority=@priority
            WHERE TaskId=@task AND IsArchived=0;
            """;
        cmd.Parameters.AddWithValue("@project", dto.ProjectId);
        cmd.Parameters.AddWithValue("@task", taskId);
        cmd.Parameters.AddWithValue("@title", dto.Title);
        cmd.Parameters.AddWithValue("@description", (object?)dto.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@priority", dto.Priority switch { "high" => "High", "low" => "Low", _ => "Medium" });
        cmd.Parameters.AddWithValue("@actor", actorId);
        await cmd.ExecuteNonQueryAsync();
    }

    public void Dispose()
    {
        _db.Dispose();
    }
}
