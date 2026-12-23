using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using VerificationLinkRow = Tcms.Tracker.Persistence.VerificationLink;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// The cases linked to one issue (<c>issue_link</c>, target <c>TEST_CASE</c>): what every link write answers, and adding to
/// them without replacing them. Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class IssueCaseLinks(TcmsDbContext db, ReleaseFacts facts, ICompanyContext companyContext)
{
    /// <summary>The constraint two writers of one link meet on.</summary>
    public const string LinkKey = "issue_link_pkey";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The ids the issue's links name; one can outlive its case.</summary>
    public async Task<IReadOnlyList<Guid>> LinkedIdsAsync(Guid issueId, CancellationToken cancellationToken) =>
        await db.Set<VerificationLinkRow>()
            .Where(link => link.IssueId == issueId && link.TargetType == VerificationLinkRow.TestCase)
            .Select(link => link.TargetId)
            .ToListAsync(cancellationToken);

    /// <summary>Adds the links the issue does not have yet to the unit of work; the caller saves.</summary>
    public async Task AddMissingAsync(Guid issueId, IEnumerable<Guid> caseIds, CancellationToken cancellationToken)
    {
        var held = await LinkedIdsAsync(issueId, cancellationToken);
        db.AddRange(caseIds.Except(held).Select(caseId => VerificationLinkRow.ToCase(CompanyId, issueId, caseId)));
    }

    /// <summary>The issue's live linked cases, as the link operations answer them.</summary>
    public async Task<IReadOnlyList<IssueTestCase>> ViewsAsync(
        Guid projectId, Guid issueId, CancellationToken cancellationToken)
    {
        var caseIds = await LinkedIdsAsync(issueId, cancellationToken);
        var cases = await facts.CasesOfAsync(projectId, caseIds, cancellationToken);
        var results = await facts.LastResultsOfAsync(cases.Keys.ToList(), cancellationToken);
        return VerificationViews.LinkedCases(cases.Values, results);
    }
}
