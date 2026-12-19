using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using VerificationLinkRow = Tcms.Tracker.Persistence.VerificationLink;

namespace Tcms.Tracker.Releases;

/// <summary>
/// The Java <c>VerificationService</c> (story H7): an issue and the cases that prove it, read from either end. Linking a case edits
/// the issue, so writing is <c>issue:edit</c> and reading <c>issue:read</c>; there is no <c>link:*</c> key.
/// </summary>
internal sealed class VerificationService(
    TcmsDbContext db, ProjectScope scope, ReleaseFacts facts, ICompanyContext companyContext) : IVerificationService
{
    private const string ReadIssue = "issue:read";
    private const string EditIssue = "issue:edit";
    private const string LinkKey = "issue_link_pkey";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<IReadOnlyList<IssueTestCase>>> ListAsync(
        Guid userId, string key, CancellationToken cancellationToken) =>
        await db.LiveByKeyAsync(key, cancellationToken) is { } issue
            ? await scope.GatedAsync(
                userId, issue.ProjectId, ReadIssue,
                project => LinkedCasesOfAsync(project.Id, issue.Id, cancellationToken), cancellationToken)
            : new TrackerGate<IReadOnlyList<IssueTestCase>>.Unreachable();

    public async Task<TrackerGate<VerificationOutcome>> ReplaceAsync(
        Guid userId, string key, IssueTestCasesInput input, CancellationToken cancellationToken) =>
        await db.LiveByKeyAsync(key, cancellationToken) is { } issue
            ? await scope.GatedAsync(
                userId, issue.ProjectId, EditIssue,
                project => ApplyReplaceAsync(project.Id, issue.Id, input, cancellationToken), cancellationToken)
            : new TrackerGate<VerificationOutcome>.Unreachable();

    public Task<TrackerGate<IReadOnlyList<CaseVerification>>> VerificationsInAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, ReadIssue, project => VerificationsOfAsync(project.Id, cancellationToken), cancellationToken);

    /// <summary>
    /// The whole set, replaced. A case of another project, or a deleted one, is a field error and not a 404: the issue is there.
    /// </summary>
    private async Task<VerificationOutcome> ApplyReplaceAsync(
        Guid projectId, Guid issueId, IssueTestCasesInput input, CancellationToken cancellationToken)
    {
        var wanted = input.CaseIds.Distinct().ToList();
        var known = await facts.CasesOfAsync(projectId, wanted, cancellationToken);
        var foreign = wanted.Count(caseId => !known.ContainsKey(caseId));
        if (foreign > 0)
        {
            return new VerificationOutcome.Invalid(FieldErrors.One(
                "caseIds",
                $"{foreign} of those cases belong to another project, or have been deleted. Link only cases from this project."));
        }

        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);
        await db.Set<VerificationLinkRow>()
            .Where(link => link.IssueId == issueId && link.TargetType == VerificationLinkRow.TestCase)
            .ExecuteDeleteAsync(cancellationToken);
        db.AddRange(wanted.Select(caseId => VerificationLinkRow.ToCase(CompanyId, issueId, caseId)));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: LinkKey })
        {
            return new VerificationOutcome.Stale();
        }

        var views = await LinkedCasesOfAsync(projectId, issueId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new VerificationOutcome.Replaced(views);
    }

    private async Task<IReadOnlyList<IssueTestCase>> LinkedCasesOfAsync(
        Guid projectId, Guid issueId, CancellationToken cancellationToken)
    {
        var caseIds = await db.Set<VerificationLinkRow>()
            .Where(link => link.IssueId == issueId && link.TargetType == VerificationLinkRow.TestCase)
            .Select(link => link.TargetId)
            .ToListAsync(cancellationToken);
        var cases = await facts.CasesOfAsync(projectId, caseIds, cancellationToken);
        var results = await facts.LastResultsOfAsync(cases.Keys.ToList(), cancellationToken);
        return VerificationViews.LinkedCases(cases.Values, results);
    }

    private async Task<IReadOnlyList<CaseVerification>> VerificationsOfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var live = db.LiveIssues().Where(issue => issue.ProjectId == projectId).Select(issue => issue.Id);
        var links = await db.Set<VerificationLinkRow>().AsNoTracking()
            .Where(link => link.TargetType == VerificationLinkRow.TestCase && live.Contains(link.IssueId))
            .OrderBy(link => link.TargetId).ThenBy(link => link.IssueId)
            .ToListAsync(cancellationToken);
        if (links.Count == 0)
        {
            return [];
        }

        var refs = await IssueRefsOfAsync(links.Select(link => link.IssueId).Distinct().ToArray(), cancellationToken);
        return VerificationViews.ByCase(links.Select(link => (link.TargetId, link.IssueId)), refs);
    }

    private async Task<IReadOnlyDictionary<Guid, IssueRef>> IssueRefsOfAsync(
        Guid[] issueIds, CancellationToken cancellationToken)
    {
        // backend/src/main/java/com/tcms/tracker/release/VerificationService.java:205
        var rows = await db.Database.SqlQuery<IssueRefRow>(
            $"""
            SELECT i.id AS "Id", i.issue_key AS "Key", i.title AS "Title", t.level AS "Level"
              FROM issue      i
              JOIN issue_type t ON t.id = i.type_id
             WHERE i.id = ANY({issueIds})
               AND i.deleted_at IS NULL
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id, row => new IssueRef(row.Key, row.Title, Enum.Parse<IssueLevel>(row.Level)));
    }

    private sealed record IssueRefRow(Guid Id, string Key, string Title, string Level);
}
