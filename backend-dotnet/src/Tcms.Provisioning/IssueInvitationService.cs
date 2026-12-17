using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning;

/// <summary>
/// Replaces a member's outstanding invitation and hands back the new link — the Java <c>IssueInvitationService</c>. Only a
/// digest of a token is stored, so on an instance with no mail relay this is the one way to a link that works.
/// </summary>
internal sealed partial class IssueInvitationService(
    TcmsDbContext db,
    ICompanyContext companyContext,
    IAppUserRepository users,
    IInvitationService invitations,
    ILogger<IssueInvitationService> logger)
{
    /// <summary>For <paramref name="email"/>'s membership of the scope's company.</summary>
    public async Task<IssueInvitationResult> IssueAsync(string email, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        Activity.Current?.SetTag(TelemetryAttributes.CompanyId, companyId);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await users.FindByEmailAsync(email, cancellationToken) is not { } user
            || await MembershipAsync(companyId, user.Id, cancellationToken) is not { } membership)
        {
            return new IssueInvitationResult.NotAMember();
        }

        Activity.Current?.SetTag(TelemetryAttributes.UserId, user.Id);
        if (membership.IsActive)
        {
            return new IssueInvitationResult.AlreadyActive();
        }

        await db.Set<MembershipInvitation>()
            .Where(row => row.CompanyId == companyId && row.UserId == user.Id && row.ConsumedAt == null)
            .ExecuteDeleteAsync(cancellationToken);
        if (await invitations.IssueIfPendingAsync(companyId, user.Id, null, cancellationToken)
            is not { AcceptUrl: { } link, ExpiresAt: { } expiresAt })
        {
            throw new InvalidOperationException(
                $"No invitation was issued for user {user.Id} in company {companyId}, whose membership is not active and whose previous one was just deleted.");
        }

        await transaction.CommitAsync(cancellationToken);
        Reissued(user.Id, companyId);
        return new IssueInvitationResult.Issued(companyId, user.Id, membership.DisplayName, link, expiresAt);
    }

    private Task<CompanyMembership?> MembershipAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        db.Set<CompanyMembership>().SingleOrDefaultAsync(
            row => row.CompanyId == companyId && row.UserId == userId, cancellationToken);

    [LoggerMessage(Level = LogLevel.Information, Message =
        "Re-issued the invitation for user {UserId} in company {CompanyId} on operator instruction; any previous token is dead")]
    private partial void Reissued(Guid userId, Guid companyId);
}
