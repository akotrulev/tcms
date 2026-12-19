using Microsoft.EntityFrameworkCore;
using Tcms.Repository.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Suites;

/// <summary>
/// Reconciles the two membership arms a suite <em>owns</em> — its tag rules and the cases added to it individually. It does
/// not touch the third arm: filing is <c>test_case.suite_id</c> and belongs to the case's own write path, so a suite may claim
/// a case and may never move one. Set semantics and no update arm, since both tables are keyed by their whole content.
/// </summary>
/// <remarks>Stages changes on the context; the caller saves, inside its transaction.</remarks>
internal sealed class SuiteMembershipWriter(TcmsDbContext db)
{
    /// <param name="submittedTagRules">The rules afterwards, or null for "leave them alone" — what a rename sends by not mentioning them.</param>
    /// <param name="submittedCaseIds">The individually-added cases afterwards, or null on the same terms; already bounded to this project.</param>
    /// <param name="companyId">Written onto every row: RLS refuses an insert whose value is not the open company.</param>
    public async Task ReconcileAsync(
        Guid suiteId,
        IReadOnlyList<string>? submittedTagRules,
        IReadOnlyList<Guid>? submittedCaseIds,
        Guid companyId,
        Guid? userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (submittedTagRules is not null)
        {
            var stored = await db.Set<SuiteTagRule>().Where(rule => rule.SuiteId == suiteId).ToListAsync(cancellationToken);
            var diff = SetDiff<string>.Of(stored.Select(rule => rule.Tag), submittedTagRules);
            db.RemoveRange(stored.Where(rule => diff.Stale.Contains(rule.Tag)));
            db.AddRange(diff.Added.Select(tag => SuiteTagRule.Of(companyId, suiteId, tag)));
        }

        if (submittedCaseIds is not null)
        {
            var stored = await db.Set<SuiteCase>().Where(member => member.SuiteId == suiteId).ToListAsync(cancellationToken);
            var diff = SetDiff<Guid>.Of(stored.Select(member => member.CaseId), submittedCaseIds);
            db.RemoveRange(stored.Where(member => diff.Stale.Contains(member.CaseId)));
            db.AddRange(diff.Added.Select(caseId => SuiteCase.Of(companyId, suiteId, caseId, userId, now)));
        }
    }
}
