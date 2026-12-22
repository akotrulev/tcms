using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning;

/// <summary>
/// Grants SYSTEM-scope Instance Admin to an account that already exists — the Java <c>GrantInstanceAdminService</c>, and
/// the only path to that grant. Runs in the instance scope: an instance-wide power belongs to no company.
/// </summary>
/// <remarks>
/// An INVITED account is granted: <c>provision-company</c> leaves its first administrator INVITED, so refusing one would
/// leave no way to the first operator. <c>uq_instance_role_assignment</c> settles two racing runs.
/// </remarks>
internal sealed partial class GrantInstanceAdminService(
    TcmsDbContext db, IAppUserRepository users, TimeProvider time, IIdGenerator ids, ILogger<GrantInstanceAdminService> logger)
{
    /// <param name="grantedBy">The granting operator; null for the bootstrapped first one, whom nobody granted.</param>
    public async Task<GrantInstanceAdminResult> GrantAsync(string email, Guid? grantedBy, CancellationToken cancellationToken)
    {
        if (await users.FindByEmailAsync(email, cancellationToken) is not { } user || user.Id == ServerAgentAccount.UserId)
        {
            return new GrantInstanceAdminResult.NoSuchUser();
        }

        Activity.Current?.SetTag(TelemetryAttributes.UserId, user.Id);
        var held = await db.Set<InstanceRoleAssignment>()
            .AnyAsync(grant => grant.UserId == user.Id && grant.RoleId == Role.InstanceAdminId, cancellationToken);
        var (result, grant) = Decide(user, held, grantedBy, ids.NewId(), time.GetUtcNow());
        if (grant is not null)
        {
            db.Add(grant);
            await db.SaveChangesAsync(cancellationToken);
            Granted(user.Id, user.Status, grantedBy);
        }

        return result;
    }

    /// <summary>The outcome for <paramref name="user"/>, and the row to write when there is one.</summary>
    internal static (GrantInstanceAdminResult Result, InstanceRoleAssignment? Grant) Decide(
        AppUser user, bool alreadyHeld, Guid? grantedBy, Guid grantId, DateTimeOffset now)
    {
        if (user.Status == UserStatus.Deactivated)
        {
            return (new GrantInstanceAdminResult.UserDeactivated(), null);
        }

        return alreadyHeld
            ? (new GrantInstanceAdminResult.AlreadyHeld(user.Id, user.IsActive), null)
            : (new GrantInstanceAdminResult.Granted(user.Id, user.CanonicalName, user.IsActive),
                InstanceRoleAssignment.ForUser(grantId, Role.InstanceAdminId, user.Id, grantedBy, now));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Granted Instance Admin to user {UserId} (status {Status}); granted by {GrantedBy}")]
    private partial void Granted(Guid userId, string status, Guid? grantedBy);
}
