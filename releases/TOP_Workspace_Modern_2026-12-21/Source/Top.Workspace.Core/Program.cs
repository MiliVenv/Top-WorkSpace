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

// === День 2: Канбан-доска и комментарии ===
Console.WriteLine("\n--- День 2: Перемещение задачи и комментарии ---");

// 1. Перемещение задачи в другую колонку
// СurrTaskId = 4 (создана на Дне 1), перемещаем в колонку "Ревью" (id=3), статус "На проверке" (id=3)
var moveResult = await svc.MoveTaskToColumnAsync(taskId: 4, columnId: 3, statusId: 3, changedByUserId: 2);
Console.WriteLine(moveResult
    ? "[OK] Задача перемещена в колонку 'Ревью', статус обновлен"
    : "[FAIL] Не удалось переместить задачу");

// 2. Проверяем, что участники сохранились после перемещения
var taskAfterMove = await svc.GetTaskByIdAsync(4);
Console.WriteLine($"[Проверка] Участников после перемещения: {taskAfterMove?.Participants.Count} (должно быть 3)");

// 3. Добавление комментария
var commentResult = await svc.AddCommentAsync(taskId: 4, authorId: 2, body: "Начата работа по доске Kanban");
Console.WriteLine(commentResult
    ? "[OK] Комментарий добавлен"
    : "[FAIL] Не удалось добавить комментарий");

// 4. Получение списка комментариев
var comments = await svc.GetCommentsAsync(taskId: 4);
Console.WriteLine($"Комментарии к задаче: {string.Join(" | ", comments)}");

// 5. Полная информация о задаче
var updatedTask = await svc.GetTaskByIdAsync(4);
Console.WriteLine("\n--- Обновленная задача ---");
Console.WriteLine($"Id: {updatedTask?.Id}, Название: {updatedTask?.Title}, Статус: {updatedTask?.StatusName}");
Console.WriteLine($"Колонка: {updatedTask?.BoardColumnId}");
Console.WriteLine($"Участники: {string.Join(", ", updatedTask?.Participants.Select(p => $"{p.UserLogin} ({p.ParticipantRole})={p.ContributionPct}%") ?? Enumerable.Empty<string>())}");
Console.WriteLine($"Комментарии: {string.Join(" | ", updatedTask?.Tags ?? Enumerable.Empty<string>())}"); // Tags shown from creation

// 6. Проверка суммы вклада
var dbCheck = await svc.CheckContributionAsync(4);
Console.WriteLine($"\n[БД] Сумма долей: {(dbCheck.IsValid ? "OK" : "INVALID")}, {dbCheck.TotalPercent}%");

// === День 3: Поиск и фильтрация задач ===
Console.WriteLine("\n--- День 3: Поиск и фильтрация ---");

// 1. Поиск по ключевому слову
var searchResults = await svc.SearchTasksAsync("Канбан");
Console.WriteLine($"Поск по слову 'Канбан': найдено {searchResults.Count} задач");
foreach (var t in searchResults.Take(3))
{
    Console.WriteLine($"  - {t.Title} (приоритет: {t.Priority})");
}

// 2. Фильтр по исполнителю (dev_one - Петров)
var filteredByUser = await svc.FilterByAssigneeAsync(3);
Console.WriteLine($"\nФильтр по исполнителю dev_one (3): найдено {filteredByUser.Count} задач");
foreach (var t in filteredByUser)
{
    Console.WriteLine($"  - {t.Title} (статус: {t.StatusName})");
}

// 3. Фильтр по приоритету
var filteredByPriority = await svc.FilterByPriorityAsync("high");
Console.WriteLine($"\nФильтр по приоритету 'high': найдено {filteredByPriority.Count} задач");
foreach (var t in filteredByPriority)
{
    Console.WriteLine($"  - {t.Title} (дата срока: {t.DueDate})");
}

// 4. Фильтр по дедлайну
var filteredByDate = await svc.FilterByDueDateAsync("2026-12-22");
Console.WriteLine($"\nФильтр по дедлайну '2026-12-22': найдено {filteredByDate.Count} задач");
foreach (var t in filteredByDate)
{
    Console.WriteLine($"  - {t.Title}");
}

// 5. Проверка валидации после всех операций
var finalCheck = await svc.CheckContributionAsync(4);
Console.WriteLine($"\n[БД] Сумма долей: {(finalCheck.IsValid ? "OK" : "INVALID")}, {finalCheck.TotalPercent}%");

Console.WriteLine("\n=== Готово (День 3) ===");
