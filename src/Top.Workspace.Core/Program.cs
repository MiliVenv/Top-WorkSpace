using Top.Workspace.Core.Data;
using Top.Workspace.Core.Models;
using Top.Workspace.Core.Services;

Console.WriteLine("=== TOP Workspace — День 1: Модель задачи, CRUD, доли вклада ===\n");

using var db = new DatabaseConnection();
using var svc = new TaskService(db);

// 1. Создание задачи
var newTask = new TaskDto
{
    ProjectId = 1,
    BoardColumnId = 2, // "В работе"
    StatusId = 2,      // in_progress
    Title = "Тестовая задача из кода (День 1)",
    Description = "Создана через TaskService.CreateTaskAsync",
    ReporterId = 2,
    PrimaryAssigneeId = 3,
    Priority = "high",
    DueDate = "2026-12-22"
};

int taskId = await svc.CreateTaskAsync(newTask, changedByUserId: 2);
Console.WriteLine($"[OK] Задача создана, Id = {taskId}");

// 2. Назначение участников с долями (сумма = 100%)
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

// 3. Попытка назначить с неверной суммой (должно упасть, старые участники должны остаться)
var badParticipants = new List<ParticipantAssignment>
{
    new() { UserId = 3, ParticipantRole = "primary", ContributionPct = 50m },
    new() { UserId = 4, ParticipantRole = "co_executor", ContributionPct = 30m }
};

var badCheck = await svc.AssignParticipantsAsync(taskId, badParticipants, changedByUserId: 2);
Console.WriteLine(badCheck.IsValid
    ? $"[WARN] Неожиданно прошло. Сумма = {badCheck.TotalPercent}%"
    : $"[OK] Валидация сработала: {badCheck.ErrorMessage}");

// 4. Проверяем, что старые участники сохранились после неудачной попытки
var afterBad = await svc.GetTaskByIdAsync(taskId);
Console.WriteLine($"[Проверка] После неудачной валидации участников: {afterBad?.Participants.Count} (должно быть 3)");

// 5. Получение задачи и вывод
var task = await svc.GetTaskByIdAsync(taskId);
Console.WriteLine("\n--- Задача ---");
Console.WriteLine($"Id: {task?.Id}, Название: {task?.Title}, Статус: {task?.StatusName}");
Console.WriteLine($"Участники: {string.Join(", ", task?.Participants.Select(p => $"{p.UserLogin} ({p.ParticipantRole})={p.ContributionPct}%") ?? Enumerable.Empty<string>())}");

// 5. Проверка через представление БД
var viewCheck = await svc.CheckContributionAsync(taskId);
Console.WriteLine($"\n[БД] Проверка суммы: {(viewCheck.IsValid ? "OK" : "INVALID")}, {viewCheck.TotalPercent}%");

Console.WriteLine("\n=== Готово ===");
