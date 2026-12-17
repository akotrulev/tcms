using TestCase = Tcms.Repository.Persistence.TestCase;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ConditionEntity = Tcms.Repository.Persistence.Condition;
using SuiteEntity = Tcms.Repository.Persistence.Suite;

namespace Tcms.Repository.Cases;

/// <summary>
/// The conditions a case shows — the Java <c>CaseConditions.forCase</c>: the ones its suite passes down, then its own, each kind
/// in order, a library entry once. The suite's attachments the case has declined are listed apart, so the editor can offer to
/// take them back. The write half a case save runs (the case's own attachments and its opt-outs) is here too: B4's create and update call it, so a
/// payload that names conditions is stored and never validated and dropped (plan 027 D25).
/// </summary>
/// <remarks>
/// A suite is flat since §98, so what a case inherits is its own suite's attachments and nothing above it. An attachment whose
/// library entry is retired renders nowhere, and so can be neither inherited nor declined.
/// </remarks>
internal sealed class CaseConditions(TcmsDbContext db, ConditionLibrary library, IIdGenerator ids, ICompanyContext companyContext)
{
    /// <summary>The attachment ids a suite imposes on a case: all of them, and the ones whose library entry is live (the only ones a case may decline).</summary>
    public sealed record Reaching(IReadOnlySet<Guid> All, IReadOnlySet<Guid> Declinable)
    {
        public static Reaching None { get; } = new(new HashSet<Guid>(), new HashSet<Guid>());
    }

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

    /// <summary>
    /// What the folder <paramref name="suiteId"/> imposes: every attachment reaching it, and the live subset a case may decline. An attachment
    /// whose library entry is retired renders nowhere, so declining it is not on offer, but it still counts as reaching.
    /// </summary>
    public async Task<Reaching> ReachingAtAsync(Guid? suiteId, IReadOnlyList<SuiteEntity> liveSuites, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(liveSuites);
        if (suiteId is not { } id || liveSuites.All(suite => suite.Id != id))
        {
            return Reaching.None;
        }

        var reaching = await SuiteConditionQueries.LibraryAttachments(db, [id]).AsNoTracking().ToListAsync(cancellationToken);
        var live = (await library.LiveByIdsAsync([.. reaching.Select(row => row.ConditionId).OfType<Guid>().Distinct()], cancellationToken)).Keys;
        return new Reaching(
            reaching.Select(row => row.Id).ToHashSet(),
            reaching.Where(row => row.ConditionId is { } conditionId && live.Contains(conditionId)).Select(row => row.Id).ToHashSet());
    }

    public async Task<IReadOnlyList<Guid>> StoredDeclinedIdsAsync(Guid caseId, CancellationToken cancellationToken) =>
        await db.Set<CaseConditionOptout>().AsNoTracking()
            .Where(row => row.CaseId == caseId)
            .Select(row => row.SuiteConditionId)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The declines a clone landing in its source's own folder carries (the Java <c>declinedAtSuite</c>): the stored opt-outs whose suite
    /// attachment belongs to <paramref name="suiteId"/>. Narrower than "every stored decline" on purpose, so it stays right if
    /// inheritance ever widens: a decision about one folder's rules does not travel to another.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> DeclinedAtSuiteAsync(Guid caseId, Guid? suiteId, CancellationToken cancellationToken)
    {
        if (suiteId is not { } suite)
        {
            return [];
        }

        var declined = (await StoredDeclinedIdsAsync(caseId, cancellationToken)).ToHashSet();
        if (declined.Count == 0)
        {
            return [];
        }

        var attached = await SuiteConditionQueries.LibraryAttachments(db, [suite]).AsNoTracking().Select(row => row.Id).ToListAsync(cancellationToken);
        return [.. attached.Where(declined.Contains)];
    }

    /// <summary>
    /// The case's own attachments of one kind, in order, restricted to entries the project still offers: the stored half of "acceptable", and
    /// the value an edit carries when the request omits the field.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> LiveAttachedIdsOfAsync(Guid caseId, string kind, CancellationToken cancellationToken)
    {
        var rows = await OwnRowsAsync(caseId, track: false, cancellationToken);
        var live = await LiveAmongAsync(rows, cancellationToken);
        return [.. rows.Where(row => row.Kind == kind && live.Contains(row.ConditionId!.Value)).Select(row => row.ConditionId!.Value)];
    }

    /// <summary>
    /// Brings the case's own attachments in line with two lists, rewriting rows in place where it can (an attachment keeps its id across a
    /// reorder). A retired entry is neither a candidate for removal — the first save of a case attaching one would silently drop it — nor
    /// reusable: validation would have refused it.
    /// </summary>
    public async Task ReconcileAsync(
        Guid caseId, IReadOnlyList<Guid> preconditions, IReadOnlyList<Guid> postconditions, CancellationToken cancellationToken)
    {
        var companyId = CompanyIdOf();
        var rows = await OwnRowsAsync(caseId, track: true, cancellationToken);
        var live = await LiveAmongAsync(rows, cancellationToken);
        var stale = new List<CaseCondition>();
        var added = new List<CaseCondition>();

        foreach (var (kind, wanted) in new[] { (SuiteCondition.Pre, preconditions), (SuiteCondition.Post, postconditions) })
        {
            var reusable = new Dictionary<Guid, CaseCondition>();
            var order = new List<Guid>();
            foreach (var row in rows.Where(row => row.Kind == kind && live.Contains(row.ConditionId!.Value)))
            {
                if (reusable.TryAdd(row.ConditionId!.Value, row))
                {
                    order.Add(row.ConditionId!.Value);
                }
                else
                {
                    stale.Add(row);
                }
            }

            var position = 0;
            foreach (var conditionId in wanted)
            {
                if (reusable.Remove(conditionId, out var existing))
                {
                    existing.MoveTo(position);
                }
                else
                {
                    added.Add(CaseCondition.Of(ids.NewId(), companyId, caseId, conditionId, kind, position));
                }

                position++;
            }

            stale.AddRange(order.Where(reusable.ContainsKey).Select(conditionId => reusable[conditionId]));
        }

        if (stale.Count > 0)
        {
            db.RemoveRange(stale);
            await db.SaveChangesAsync(cancellationToken);
        }

        db.AddRange(added);
    }

    /// <summary>
    /// The decisions a case has made to switch off inherited attachments. A stored decline outside <paramref name="retained"/> (the
    /// attachments still reaching the case's suite after this save) is deleted, because it is a decision about a rule nothing imposes. One
    /// outside <paramref name="declinable"/> is left alone: no list showed it, so its absence from <paramref name="wanted"/> says nothing.
    /// </summary>
    public async Task ReconcileOptoutsAsync(
        Guid caseId,
        IReadOnlySet<Guid> declinable,
        IReadOnlySet<Guid> retained,
        IReadOnlyList<Guid> wanted,
        CancellationToken cancellationToken)
    {
        var companyId = CompanyIdOf();
        var stored = await db.Set<CaseConditionOptout>().Where(row => row.CaseId == caseId).ToListAsync(cancellationToken);
        var keep = wanted.ToHashSet();
        var stale = stored
            .Where(row => !retained.Contains(row.SuiteConditionId) || (declinable.Contains(row.SuiteConditionId) && !keep.Contains(row.SuiteConditionId)))
            .ToList();
        var alreadyDeclined = stored.Select(row => row.SuiteConditionId).ToHashSet();

        if (stale.Count > 0)
        {
            db.RemoveRange(stale);
            await db.SaveChangesAsync(cancellationToken);
        }

        db.AddRange(wanted.Where(attachmentId => !alreadyDeclined.Contains(attachmentId))
            .Select(attachmentId => CaseConditionOptout.Of(companyId, caseId, attachmentId)));
    }

    private Guid CompanyIdOf() => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private async Task<IReadOnlyList<CaseCondition>> OwnRowsAsync(Guid caseId, bool track, CancellationToken cancellationToken)
    {
        var query = db.Set<CaseCondition>().Where(row => row.CaseId == caseId && row.ConditionId != null)
            .OrderBy(row => row.Kind).ThenBy(row => row.Position).ThenBy(row => row.Id);
        return await (track ? query : query.AsNoTracking()).ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlySet<Guid>> LiveAmongAsync(IReadOnlyList<CaseCondition> rows, CancellationToken cancellationToken) =>
        (await library.LiveByIdsAsync([.. rows.Select(row => row.ConditionId!.Value).Distinct()], cancellationToken)).Keys.ToHashSet();
}
