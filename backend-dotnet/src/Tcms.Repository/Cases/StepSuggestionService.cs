using TestCase = Tcms.Repository.Persistence.TestCase;
using TestStep = Tcms.Repository.Persistence.TestStep;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// Step wordings already used in a project, most reused first — the Java <c>StepSuggestionService</c>: a type-ahead over a
/// step's action, so an author reuses a phrase instead of paraphrasing it. A phrase is its action, test data and expected
/// result together; two cases using it are one suggestion with a count of two. At most <see cref="MaxSuggestions"/>.
/// </summary>
internal sealed class StepSuggestionService(TcmsDbContext db, ProjectScope scope)
{
    public const int MaxSuggestions = 50;

    public async Task<IReadOnlyList<StepSuggestion>?> FindSuggestionsAsync(
        Guid userId, Guid projectId, string? q, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var needle = NeedleOf(q);
        var suggestions = await db.Set<TestStep>().AsNoTracking()
            .Join(
                db.Set<TestCase>().Where(row => row.ProjectId == projectId && row.DeletedAt == null),
                step => step.CaseId,
                row => row.Id,
                (step, row) => new { step.Action, step.TestData, step.ExpectedResult, CaseId = row.Id })
            .Where(step => EF.Functions.Like(step.Action.ToLower(), needle, "\\"))
            .GroupBy(step => new { step.Action, step.TestData, step.ExpectedResult })
            .Select(group => new { group.Key.Action, group.Key.TestData, group.Key.ExpectedResult, UseCount = group.Select(step => step.CaseId).Distinct().Count() })
            .OrderByDescending(entry => entry.UseCount).ThenBy(entry => entry.Action)
            .ThenBy(entry => entry.TestData).ThenBy(entry => entry.ExpectedResult)
            .Take(MaxSuggestions)
            .ToListAsync(cancellationToken);
        return [.. suggestions.Select(entry => new StepSuggestion(entry.Action, entry.ExpectedResult, entry.TestData, entry.UseCount))];
    }

    /// <summary>A blank <c>q</c> is every action; otherwise a contains-match with <c>%</c>, <c>_</c> and <c>\</c> literal.</summary>
    internal static string NeedleOf(string? q)
    {
        var trimmed = q?.Trim();
        return string.IsNullOrEmpty(trimmed) ? "%" : "%" + CaseSpecifications.EscapeLike(trimmed.ToLowerInvariant()) + "%";
    }
}
