using Top.Workspace.Core.Data;
using Top.Workspace.Core.Models;
using Top.Workspace.Core.Services;

Console.WriteLine("=== TOP Workspace — День 1: Модель задачи, CRUD, доли вклада (новая БД) ===\n");

var dbPath = "/Users/davidkac/Downloads/TOP_Workspace/top_workspace.db";
using var db = new DatabaseConnection(dbPath);
using var svc = new TaskService(db);

// 1. Показать связи проект-команда (новинка в новой БД)
Console.WriteLine("--- Связи проект-команда ---");
var projectTeams = await svc.GetProjectTeamsAsync();
foreach (var pt in projectTeams)
{
    Console.WriteLine($"  Проект: {pt.ProjectName} | Команда: {pt.TeamName} | Роль: {pt.AccessRole}");
}

// 2. Показать все теги
Console.WriteLine("\n--- Теги в базе ---");
var allTags = await svc.GetAllTagsAsync();
foreach (var tag in allTags)
{
    Console.WriteLine($"  #{tag.Name} ({tag.ColorHex})");
}

// 3. Создание задачи с тегами
Console.WriteLine("\n--- Создание задачи ---");
var newTask = new TaskDto
{
    ProjectId = 1,
    BoardColumnId = 2,
    StatusId = 2,
    Title = "Новая задача из обновлённого кода",
    Description = "Создана через TaskService с новой БД (project_teams, tags, task_tags)",
    ReporterId = 2,
    PrimaryAssigneeId = 3,
    Priority = "high",
    DueDate = "2026-12-22",
    TagNames = new List<string> { "kanban", "backend", "urgent" }
};

int taskId = await svc.CreateTaskAsync(newTask, changedByUserId: 2);
Console.WriteLine($"[OK] Задача создана, Id = {taskId}");

// 4. Назначение участников с долями (сумма = 100%)
var participants = new List<ParticipantAssignment>
{
    new() { UserId = 3, ParticipantRole = "primary", ContributionPct = 70m },
    new() { UserId = 4, ParticipantRole = "co_executor", ContributionPct = 30m },
    new() { UserId = 5, ParticipantRole = "watcher", ContributionPct = null }
};

var check = await svc.AssignParticipantsAsync(taskId, participants, changedByUserId: 2);
Console.WriteLine(check.IsValid
    ? $"[OK] Участники назначены. Сумма вклада = {check.TotalPercent}%"
    : $"[FAIL] {check.ErrorMessage}");

// 5. Попытка назначить с неверной суммой (должно упасть, старые участники должны остаться)
var badParticipants = new List<ParticipantAssignment>
{
    new() { UserId = 3, ParticipantRole = "primary", ContributionPct = 50m },
    new() { UserId = 4, ParticipantRole = "co_executor", ContributionPct = 30m }
};

var badCheck = await svc.AssignParticipantsAsync(taskId, badParticipants, changedByUserId: 2);
Console.WriteLine(badCheck.IsValid
    ? $"[WARN] Неожиданно прошло. Сумма = {badCheck.TotalPercent}%"
    : $"[OK] Валидация сработала: {badCheck.ErrorMessage}");

// 6. Проверяем, что старые участники сохранились после неудачной попытки
var afterBad = await svc.GetTaskByIdAsync(taskId);
Console.WriteLine($"[Проверка] После неудачной валидации участников: {afterBad?.Participants.Count} (должно быть 3)");

// 7. Получение задачи и вывод
var task = await svc.GetTaskByIdAsync(taskId);
Console.WriteLine("\n--- Задача ---");
Console.WriteLine($"Id: {task?.Id}, Название: {task?.Title}, Статус: {task?.StatusName}");
Console.WriteLine($"Участники: {string.Join(", ", task?.Participants.Select(p => $"{p.UserLogin} ({p.ParticipantRole})={p.ContributionPct}%") ?? Enumerable.Empty<string>())}");
Console.WriteLine($"Теги: {string.Join(", ", task?.Tags ?? Enumerable.Empty<string>())}");

// 8. Проверка через представление БД
var viewCheck = await svc.CheckContributionAsync(taskId);
Console.WriteLine($"\n[БД] Проверка суммы: {(viewCheck.IsValid ? "OK" : "INVALID")}, {viewCheck.TotalPercent}%");

Console.WriteLine("\n=== Готово ===");
