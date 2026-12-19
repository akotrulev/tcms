using Microsoft.EntityFrameworkCore;
using Tcms.Tenancy.Persistence;
using VerificationLinkRow = Tcms.Tracker.Persistence.VerificationLink;

namespace Tcms.Tracker.Releases;

/// <summary>A board read's worth of linked cases.</summary>
/// <param name="CasesByIssue">Issue id to the live cases of the project linked to it.</param>
/// <param name="LastKindByCase">Case id to the kind of its newest result anywhere; no entry for a case never run.</param>
internal sealed record LinkedCases(ILookup<Guid, Guid> CasesByIssue, IReadOnlyDictionary<Guid, string> LastKindByCase);

/// <summary>
/// The Java <c>LinkedCaseFacts</c> (021 D-k): the cases linked to many issues and what each last did, in three reads however
/// many cards there are. Ungated: the caller has passed the project read that produced the ids.
/// </summary>
internal sealed class LinkedCaseFacts(TcmsDbContext db, ReleaseFacts facts)
{
    public async Task<LinkedCases> ForIssuesAsync(
        Guid projectId, IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        var held = await db.Set<VerificationLinkRow>().AsNoTracking()
            .Where(link => link.TargetType == VerificationLinkRow.TestCase && issueIds.Contains(link.IssueId))
            .ToListAsync(cancellationToken);
        var live = await facts.CasesOfAsync(projectId, held.Select(link => link.TargetId).ToHashSet(), cancellationToken);
        var last = await facts.LastResultsOfAsync(live.Keys.ToList(), cancellationToken);

        // A link has no foreign key to its case, so one can outlive it: counted, that card would say four cases when three exist.
        return new LinkedCases(
            held.Where(link => live.ContainsKey(link.TargetId)).ToLookup(link => link.IssueId, link => link.TargetId),
            last.Values
                .Where(result => result.StatusKind is not null)
                .ToDictionary(result => result.CaseId, result => result.StatusKind!));
    }
}
