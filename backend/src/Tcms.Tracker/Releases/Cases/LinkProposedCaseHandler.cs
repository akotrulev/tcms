using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// Links the case an accepted proposal became to the issue it was proposed for (plan 047). A link the issue already has, which
/// the web app adds at once and a repeated delivery finds, is left as it is; an issue deleted since is skipped, because no retry
/// brings it back.
/// </summary>
internal sealed partial class LinkProposedCaseHandler(
    TcmsDbContext db, IssueCaseLinks links, ILogger<LinkProposedCaseHandler> logger)
    : IOutboxHandler<ProposedCaseAccepted>
{
    public async Task HandleAsync(OutboxMessage message, ProposedCaseAccepted payload, CancellationToken cancellationToken)
    {
        if (payload.IssueId is not { } issueId)
        {
            return;
        }

        if (!await db.LiveIssues().AnyAsync(
                issue => issue.Id == issueId && issue.ProjectId == payload.ProjectId, cancellationToken))
        {
            LogIssueGone(payload.ProposalId, issueId);
            return;
        }

        await links.AddMissingAsync(issueId, [payload.CaseId], cancellationToken);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IssueCaseLinks.LinkKey })
        {
            db.ChangeTracker.Clear();
        }

        LogLinked(payload.ProposalId, issueId);
    }

    [LoggerMessage(LogLevel.Information, "Accepted proposal {ProposalId}: its case is linked to issue {IssueId}")]
    private partial void LogLinked(Guid proposalId, Guid issueId);

    [LoggerMessage(LogLevel.Information, "Accepted proposal {ProposalId}: issue {IssueId} is gone, so nothing was linked")]
    private partial void LogIssueGone(Guid proposalId, Guid issueId);
}
