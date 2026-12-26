using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// Offboarding — the Java <c>MembershipRemovalService</c>, gated as the invite is. The membership goes to REMOVED (the
/// account is instance-level and stays), its grants become inert rather than deleted, an outstanding invitation is
/// cancelled, and the account's <c>pv</c> epoch moves so a live session is refused on its next request.
/// </summary>
/// <remarks>
/// The gate runs before the self check, so a caller with no right to ask gets 403, not a 400 that answers them; a caller
/// may not remove themselves, which is also what keeps a company administrable without counting administrators.
/// </remarks>
internal sealed partial class MembershipRemovalService(
    TcmsDbContext db,
    AdminDirectory directory,
    IPermissionEvaluator permissions,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<MembershipRemovalService> logger)
{
    private const string AuditRemoved = "company_membership.removed";
    private const string AuditTarget = "company_membership";

    public async Task<MembershipRemoval> RemoveAsync(Guid callerId, Guid userId, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).CompanyWide)
        {
            return MembershipRemoval.Forbidden;
        }

        if (callerId == userId)
        {
            return MembershipRemoval.SelfRemoval;
        }

        var membership = await db.Set<CompanyMembership>()
            .SingleOrDefaultAsync(row => row.CompanyId == companyId && row.UserId == userId, cancellationToken);
        if (membership is null || membership.Status == MembershipStatus.Removed)
        {
            return MembershipRemoval.Removed;
        }

        var wasPending = membership.Status == MembershipStatus.Invited;
        membership.Remove();
        var outstanding = await db.Set<MembershipInvitation>().SingleOrDefaultAsync(
            row => row.CompanyId == companyId && row.UserId == userId && row.ConsumedAt == null, cancellationToken);
        if (outstanding is not null)
        {
            db.Remove(outstanding);
        }

        if (await db.Set<AppUser>().SingleOrDefaultAsync(user => user.Id == userId, cancellationToken) is { } account)
        {
            account.RevokeSessions();
        }

        var invitationCancelled = outstanding is not null;
        db.Add(AuditEvent.Record(
            ids.NewId(),
            companyId,
            null,
            callerId,
            token.Token?.TokenId,
            AuditRemoved,
            AuditTarget,
            [userId],
            new JsonObject
            {
                ["userId"] = userId.ToString(),
                ["displayName"] = membership.DisplayName,
                ["wasPending"] = wasPending,
                ["invitationCancelled"] = invitationCancelled,
            }.ToJsonString(),
            time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);
        permissions.ForgetMemoizedAnswers();
        Removed(userId, companyId, callerId, wasPending, invitationCancelled);
        return MembershipRemoval.Removed;
    }

    [LoggerMessage(Level = LogLevel.Information, Message =
        "User {UserId} removed from company {CompanyId} by {CallerId} (pending: {WasPending}, invitation cancelled: {InvitationCancelled})")]
    private partial void Removed(Guid userId, Guid companyId, Guid callerId, bool wasPending, bool invitationCancelled);
}
