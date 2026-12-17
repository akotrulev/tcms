using TestCase = Tcms.Repository.Persistence.TestCase;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy.Persistence;
using ConditionEntity = Tcms.Repository.Persistence.Condition;
using SuiteEntity = Tcms.Repository.Persistence.Suite;

namespace Tcms.Repository.Cases;

/// <summary>
/// The conditions a case shows — the Java <c>CaseConditions.forCase</c>: the ones its suite passes down, then its own, each kind
/// in order, a library entry once. The suite's attachments the case has declined are listed apart, so the editor can offer to
/// take them back. The write half (reconcile, opt-outs) is B4's and B6's.
/// </summary>
/// <remarks>
/// A suite is flat since §98, so what a case inherits is its own suite's attachments and nothing above it. An attachment whose
/// library entry is retired renders nowhere, and so can be neither inherited nor declined.
/// </remarks>
internal sealed class CaseConditions(TcmsDbContext db, ConditionLibrary library)
{
    public sealed record Resolved(
        IReadOnlyList<CaseConditionRef> Preconditions,
        IReadOnlyList<CaseConditionRef> Postconditions,
        IReadOnlyList<CaseConditionRef> DeclinedPreconditions,
        IReadOnlyList<CaseConditionRef> DeclinedPostconditions);

    public async Task<Resolved> ForCaseAsync(
        TestCase testCase, IReadOnlyList<SuiteEntity> liveSuites, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(testCase);
        var suite = testCase.SuiteId is { } suiteId ? liveSuites.FirstOrDefault(candidate => candidate.Id == suiteId) : null;
        var reaching = suite is null
            ? []
            : await SuiteConditionQueries.LibraryAttachments(db, [suite.Id]).AsNoTracking().ToListAsync(cancellationToken);
        var declined = await DeclinedAmongAsync(testCase.Id, reaching, cancellationToken);
        var own = await db.Set<CaseCondition>().AsNoTracking()
            .Where(row => row.CaseId == testCase.Id && row.ConditionId != null)
            .OrderBy(row => row.Kind).ThenBy(row => row.Position).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        var resolved = await library.LiveByIdsAsync(
            [.. reaching.Select(row => row.ConditionId).Concat(own.Select(row => row.ConditionId)).OfType<Guid>().Distinct()],
            cancellationToken);

        var inheritedRows = reaching.Where(row => !declined.Contains(row.Id)).ToList();
        var declinedRows = reaching.Where(row => declined.Contains(row.Id)).ToList();
        return new Resolved(
            Listed(SuiteCondition.Pre, suite, inheritedRows, own, resolved),
            Listed(SuiteCondition.Post, suite, inheritedRows, own, resolved),
            Declined(SuiteCondition.Pre, suite, declinedRows, resolved),
            Declined(SuiteCondition.Post, suite, declinedRows, resolved));
    }

    private async Task<HashSet<Guid>> DeclinedAmongAsync(
        Guid caseId, IReadOnlyList<SuiteCondition> attachments, CancellationToken cancellationToken)
    {
        if (attachments.Count == 0)
        {
            return [];
        }

        var stored = await db.Set<CaseConditionOptout>().AsNoTracking()
            .Where(row => row.CaseId == caseId)
            .Select(row => row.SuiteConditionId)
            .ToListAsync(cancellationToken);
        return [.. attachments.Select(row => row.Id).Where(stored.Contains)];
    }

    private static List<CaseConditionRef> Listed(
        string kind,
        SuiteEntity? suite,
        List<SuiteCondition> inheritedRows,
        List<CaseCondition> own,
        IReadOnlyDictionary<Guid, ConditionEntity> resolved)
    {
        var entries = new List<CaseConditionRef>();
        var emitted = new HashSet<Guid>();
        foreach (var attachment in inheritedRows.Where(row => row.Kind == kind))
        {
            if (resolved.TryGetValue(attachment.ConditionId ?? Guid.Empty, out var condition) && emitted.Add(condition.Id))
            {
                entries.Add(Inherited(attachment, condition, suite));
            }
        }

        foreach (var attachment in own.Where(row => row.Kind == kind))
        {
            if (resolved.TryGetValue(attachment.ConditionId ?? Guid.Empty, out var condition) && emitted.Add(condition.Id))
            {
                entries.Add(Own(attachment, condition));
            }
        }

        return entries;
    }

    private static List<CaseConditionRef> Declined(
        string kind, SuiteEntity? suite, List<SuiteCondition> declinedRows, IReadOnlyDictionary<Guid, ConditionEntity> resolved) =>
        [.. declinedRows
            .Where(row => row.Kind == kind)
            .Select(row => resolved.TryGetValue(row.ConditionId ?? Guid.Empty, out var condition) ? Inherited(row, condition, suite) : null)
            .OfType<CaseConditionRef>()];

    private static CaseConditionRef Own(CaseCondition attachment, ConditionEntity condition) =>
        new(
            body: BodyOf(condition),
            conditionId: condition.Id,
            declineCount: 0,
            id: attachment.Id,
            inherited: false,
            inheritedFrom: null,
            inline: false,
            position: attachment.Position,
            title: condition.Title);

    private static CaseConditionRef Inherited(SuiteCondition attachment, ConditionEntity condition, SuiteEntity? suite) =>
        new(
            body: BodyOf(condition),
            conditionId: condition.Id,
            declineCount: 0,
            id: attachment.Id,
            inherited: true,
            inheritedFrom: suite?.Name,
            inline: false,
            position: attachment.Position,
            title: condition.Title);

    private static string[] BodyOf(ConditionEntity condition) => JsonSerializer.Deserialize<string[]>(condition.Body) ?? [];
}
