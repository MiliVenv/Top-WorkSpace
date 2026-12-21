using Top.Workspace.Core.Models;

namespace Top.Workspace.Core.Validation;

/// <summary>
/// Валидатор долей вклада участников задачи.
/// Правило: сумма процентов у primary + co_executor должна быть ровно 100%.
/// Наблюдатели (watcher) не вносят вклад (contribution_pct = NULL).
/// </summary>
public sealed class ContributionValidator
{
    private const decimal TargetTotal = 100m;
    private const decimal Tolerance = 0.01m;

    /// <summary>
    /// Проверяет список участников перед сохранением.
    /// </summary>
    public ContributionCheckResult Validate(List<ParticipantAssignment> participants)
    {
        var result = new ContributionCheckResult { IsValid = true };

        // Проверяем, что есть ровно один primary
        var primaries = participants.Where(p => p.ParticipantRole == "primary").ToList();
        if (primaries.Count != 1)
        {
            result.IsValid = false;
            result.ErrorMessage = $"Должен быть ровно один основной исполнитель (primary), найдено: {primaries.Count}";
            return result;
        }

        // Проверяем, что нет дублей одного пользователя с одинаковой ролью
        var duplicates = participants
            .GroupBy(p => new { p.UserId, p.ParticipantRole })
            .Where(g => g.Count() > 1)
            .Select(g => g.Key.UserId)
            .ToList();

        if (duplicates.Any())
        {
            result.IsValid = false;
            result.ErrorMessage = $"Пользователь(и) повторяются с одной ролью: {string.Join(", ", duplicates)}";
            return result;
        }

        // Считаем сумму только для primary + co_executor
        var total = participants
            .Where(p => p.ParticipantRole is "primary" or "co_executor")
            .Sum(p => p.ContributionPct ?? 0m);

        result.TotalPercent = Math.Round(total, 2);

        if (Math.Abs(result.TotalPercent - TargetTotal) > Tolerance)
        {
            result.IsValid = false;
            result.ErrorMessage =
                $"Сумма долей вклада (primary + co_executor) = {result.TotalPercent}%, требуется ровно 100%.";
        }

        return result;
    }
}
