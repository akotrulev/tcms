using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using LinkRow = Tcms.Tracker.Persistence.IssuePullRequest;

namespace Tcms.Tracker.PullRequests;

internal sealed class PullRequestSeed(
    TcmsDbContext db, TrackerAudit audit, ICompanyContext companyContext, IIdGenerator ids, TimeProvider time) : IPullRequestSeed
{
    private const string Base = "main";

    public async Task<bool> LinkAsync(string issueKey, SeededPullRequest pull, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pull);
        if (await db.LiveByKeyAsync(issueKey, cancellationToken) is not { } issue)
        {
            return false;
        }

        var url = $"https://github.com/{pull.Repository}/pull/{pull.Number}";
        if (await db.Set<LinkRow>().AnyAsync(link => link.IssueId == issue.Id && link.Url == url, cancellationToken))
        {
            return false;
        }

        var now = time.GetUtcNow();
        var link = LinkRow.Linked(
            ids.NewId(), companyContext.CompanyId ?? throw new CompanyContextMissingException(), issue.ProjectId, issue.Id, url, pull.Repository,
            pull.Number, pull.Title, Base, pull.AuthorLogin, pull.State, pull.Delivers, intoDefault: true, fromFork: false, now, now);
        db.Add(link);
        audit.Record(
            issue.ProjectId, null, "issue.pull_request_linked", "issue_pull_request", link.Id,
            new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["repository"] = link.RepositoryName,
                ["number"] = link.Number,
                ["state"] = link.State,
                ["delivers"] = link.Delivers,
            },
            now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> WaitAsync(string issueKey, MergeWaitingReason reason, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(issueKey, cancellationToken) is not { } issue)
        {
            return false;
        }

        var now = time.GetUtcNow();
        if (issue.WaitForMerge(reason, now))
        {
            audit.Record(
                issue.ProjectId, null, "issue.merge_waiting", "issue", issue.Id,
                new JsonObject { ["key"] = issue.IssueKey, ["reason"] = reason.ToString() }, now);
            await db.SaveChangesAsync(cancellationToken);
        }

        return true;
    }
}
