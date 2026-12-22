using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Identity;

/// <summary>
/// Inviting a colleague into the company — the Java <c>MembershipInviteService</c>, behind <c>company:members</c> at COMPANY
/// scope, asked before the payload is read (a refused caller must not learn whether an address is a member here).
/// </summary>
/// <remarks>
/// <para>The response cannot say whether the account already existed: the account is found by email or created and nothing
/// downstream knows which, the membership takes the name the inviter typed (never the account's, which may be another
/// client's wording), and the rendered status is the membership's.</para>
/// <para>201 means exactly "a new link was minted". The <c>company:read</c> baseline is not granted here: redemption grants
/// it, at the moment the person joins.</para>
/// </remarks>
internal sealed partial class MembershipInviteService(
    TcmsDbContext db,
    AdminDirectory directory,
    InvitationService invitations,
    IAppUserRepository users,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IMembershipInviteService
{
    private const string AuditInvited = "company_membership.invited";
    private const string AuditTarget = "company_membership";
    private const int EmailMax = 320;
    private const int DisplayNameMax = 200;

    public async Task<MembershipInvite> InviteAsync(Guid callerId, UserInvitationInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        if (!(await directory.ReachOfAsync(callerId, cancellationToken)).CompanyWide)
        {
            return new MembershipInvite.Forbidden();
        }

        if (Validate(input) is { } errors)
        {
            return new MembershipInvite.Invalid(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (membership, issued) = await FindOrInviteAsync(
            callerId, input.Email.Trim(), input.DisplayName.Trim(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var view = new UserInvitation(
            invitations.Delivered(companyId, membership.UserId),
            issued.ExpiresAt,
            issued.Issued,
            await directory.UserViewOfAsync(membership, true, cancellationToken));
        return issued.Issued ? new MembershipInvite.Invited(view) : new MembershipInvite.Unchanged(view);
    }

    /// <summary>
    /// Finds or creates the account and this company's membership, and mints a link when one is due — what a company invitation
    /// and a project invitation (<see cref="ProjectInviteService"/>) share. An active member gets no link. Runs in the
    /// caller's transaction, after the caller's gate and with both values validated and trimmed.
    /// </summary>
    internal async Task<(CompanyMembership Membership, InvitationIssue Issue)> FindOrInviteAsync(
        Guid callerId, string email, string displayName, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var now = time.GetUtcNow();
        var account = await users.FindByEmailAsync(email, cancellationToken);
        if (account is null)
        {
            account = AppUser.Invite(ids.NewId(), email, displayName, now);
            db.Add(account);
            await db.SaveChangesAsync(cancellationToken);
        }

        var membership = await db.Set<CompanyMembership>()
            .SingleOrDefaultAsync(row => row.CompanyId == companyId && row.UserId == account.Id, cancellationToken);
        var rejoining = membership is not null;
        if (membership is null)
        {
            membership = CompanyMembership.Invite(companyId, account.Id, displayName, callerId, now);
            db.Add(membership);
            await db.SaveChangesAsync(cancellationToken);
        }
        else if (membership.Status == MembershipStatus.Removed)
        {
            membership.Reinvite(displayName, callerId, now);
            await db.SaveChangesAsync(cancellationToken);
        }

        var issued = await invitations.IssueIfPendingAsync(companyId, account.Id, callerId, cancellationToken);
        if (issued.Issued)
        {
            Audit(companyId, account.Id, displayName, rejoining, callerId, now);
            await db.SaveChangesAsync(cancellationToken);
        }

        return (membership, issued);
    }

    /// <summary>
    /// Everything wrong with the payload at once, or null. Nothing here consults the database: "already a member" is the
    /// 200 above, and as a field error it would restore the oracle the class is arranged to avoid.
    /// </summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>>? Validate(UserInvitationInput input)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var email = input.Email?.Trim() ?? string.Empty;
        if (email.Length == 0)
        {
            errors["email"] = ["Enter the email address to invite."];
        }
        else if (email.Length > EmailMax)
        {
            errors["email"] = ["That email address is too long."];
        }
        else if (!EmailShape().IsMatch(email))
        {
            errors["email"] = ["Enter a valid email address."];
        }
        else if (string.Equals(email, ServerAgentAccount.Email, StringComparison.OrdinalIgnoreCase))
        {
            errors["email"] = ["That address is reserved by the system and cannot be invited."];
        }

        var displayName = input.DisplayName?.Trim() ?? string.Empty;
        if (displayName.Length == 0)
        {
            errors["displayName"] = ["Enter the name to show for this person."];
        }
        else if (displayName.Length > DisplayNameMax)
        {
            errors["displayName"] = [$"Keep the name to {DisplayNameMax} characters or fewer."];
        }

        return errors.Count == 0 ? null : errors;
    }

    /// <summary>One row, only when a link was minted: no link in it, and nothing about whether the account already existed.</summary>
    private void Audit(Guid companyId, Guid invitedUserId, string displayName, bool rejoining, Guid actorId, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(),
            companyId,
            null,
            actorId,
            token.Token?.TokenId,
            AuditInvited,
            AuditTarget,
            [invitedUserId],
            new JsonObject { ["userId"] = invitedUserId.ToString(), ["displayName"] = displayName, ["rejoining"] = rejoining }.ToJsonString(),
            now));

    /// <summary>Permissive on purpose: catches a typo and a pasted name, and leaves RFC 5322 to the invitation arriving.</summary>
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailShape();
}
