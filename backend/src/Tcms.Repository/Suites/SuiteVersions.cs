using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Repository.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>
/// A suite's <strong>composition</strong> history — the Java <c>SuiteVersions</c>. A version is the resolved membership
/// (<see cref="SuiteComposition"/>), written exactly when its hash differs from the newest stored one: a rename writes
/// nothing, saving the dialog unchanged writes nothing, and filing a case into a suite that already held it by tag writes
/// nothing, because what the suite holds did not change.
/// </summary>
/// <remarks>
/// Every act that changes a resolved set has to reach <see cref="ReconcileAsync"/> — the case write paths as well as the two
/// on the suite — which is why <see cref="HoldersBeforeAsync"/> must be read <em>before</em> a case write: a suite that loses a
/// case cannot be found afterwards. Runs once per transaction over a set, so a bulk move of five hundred cases writes one row
/// per affected suite. Saves what is staged before it resolves anything, because the resolve is raw SQL and a stale session
/// would answer with the membership this transaction just replaced.
/// </remarks>
internal sealed class SuiteVersions(TcmsDbContext db, SuiteMembership membership, ICompanyContext companyContext, IIdGenerator ids)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// Writes v1 for a newly created suite, in the caller's transaction. Not a <c>Decide</c> call: its answer is
    /// <c>current + 1</c>, which on a fresh row whose column default is 1 would give a created row v2 and no v1. The membership
    /// is resolved here, after the caller's reconcile, because a suite can be born with members.
    /// </summary>
    public async Task WriteInitialAsync(Suite suite, Guid projectId, Guid? authorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(suite);
        await db.SaveChangesAsync(cancellationToken);
        var composition = new SuiteComposition(await membership.CaseIdsInAsync(CompanyId, projectId, suite.Id, cancellationToken));
        db.Add(SuiteVersion.Of(ids.NewId(), CompanyId, suite.Id, 1, composition.Serialize(), composition.Hash(), authorId, now));
    }

    /// <summary>Which suites hold these cases now. Read before a case write, never after; an empty input (a create) holds nothing.</summary>
    public async Task<IReadOnlySet<Guid>> HoldersBeforeAsync(IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken) =>
        await HoldersAsync(caseIds, cancellationToken);

    /// <summary>
    /// The case-write form: reconciles every suite that held these cases before the write plus every suite that holds them now.
    /// Reconciling only the after-set would leave each suite a case left pinned to a composition it no longer has.
    /// </summary>
    public async Task ReconcileAfterCaseWriteAsync(
        Guid projectId,
        IReadOnlySet<Guid> before,
        IReadOnlyCollection<Guid> caseIds,
        Guid? authorId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(before);
        await db.SaveChangesAsync(cancellationToken);
        var touched = new HashSet<Guid>(before);
        touched.UnionWith(await HoldersAsync(caseIds, cancellationToken));
        await ReconcileAsync(projectId, touched, authorId, now, cancellationToken);
    }

    /// <summary>
    /// Advances the version of every named suite whose resolved membership has changed. Idempotent and order-independent, so a
    /// caller may over-declare: an unchanged suite costs one resolve and one hash. A suite that is gone is skipped, not refused.
    /// </summary>
    public async Task ReconcileAsync(
        Guid projectId, IReadOnlyCollection<Guid> suiteIds, Guid? authorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(suiteIds);
        if (suiteIds.Count == 0)
        {
            return;
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var suiteId in suiteIds)
        {
            var suite = await db.Set<Suite>().FirstOrDefaultAsync(
                found => found.Id == suiteId && found.ProjectId == projectId && found.DeletedAt == null, cancellationToken);
            if (suite is not null)
            {
                await ReconcileOneAsync(projectId, suite, authorId, now, cancellationToken);
            }
        }
    }

    private async Task ReconcileOneAsync(Guid projectId, Suite suite, Guid? authorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var composition = new SuiteComposition(await membership.CaseIdsInAsync(CompanyId, projectId, suite.Id, cancellationToken));
        var newestHash = await db.Set<SuiteVersion>().AsNoTracking()
            .Where(version => version.SuiteId == suite.Id)
            .OrderByDescending(version => version.VersionNo)
            .Select(version => version.ContentHash)
            .FirstOrDefaultAsync(cancellationToken);
        var decision = composition.Decide(newestHash, suite.CurrentVersionNo);
        if (!decision.IsNew)
        {
            return;
        }

        // The counter and the row together: a suite whose current_version_no names a version row that does not exist is a
        // review pinned to nothing.
        suite.ApplyCompositionVersion(decision.VersionNo);
        db.Add(SuiteVersion.Of(ids.NewId(), CompanyId, suite.Id, decision.VersionNo, composition.Serialize(), decision.ContentHash, authorId, now));
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<IReadOnlySet<Guid>> HoldersAsync(IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken) =>
        caseIds.Count == 0
            ? new HashSet<Guid>()
            : (await membership.SuitesByCaseAsync(CompanyId, caseIds, cancellationToken)).Values.SelectMany(held => held).ToHashSet();
}
