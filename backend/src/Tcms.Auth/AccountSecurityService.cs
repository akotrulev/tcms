using Tcms.Identity;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth;

/// <summary>
/// The two self-service acts on the calling account — the Java <c>AccountSecurityService</c>: set or change the password,
/// and end every other session.
/// </summary>
/// <remarks>
/// <para>Possession of a session is not possession of the credential: an account with a password must present it to
/// change it. One with none (social- or SSO-only) sets one with <c>currentPassword: null</c>. The current password is
/// checked before the policy, so a caller who cannot prove possession learns nothing about the candidate.</para>
/// <para>Sign-out-others is the <c>pv</c> epoch: bumping it ends <em>every</em> session, the caller's included, so the
/// caller gets a fresh one minted after the bump. Nothing records sessions; all-or-nothing is what the mechanism is.</para>
/// </remarks>
internal sealed class AccountSecurityService(
    IAppUserRepository users,
    ICompanyMembershipRepository memberships,
    PasswordHasher hasher,
    PasswordPolicy policy,
    SessionTokens tokens,
    TcmsDbContext db,
    TimeProvider time)
{
    public async Task<PasswordChange> ChangePasswordAsync(
        Guid userId, string? currentPassword, string newPassword, CancellationToken cancellationToken)
    {
        var user = await RequireAccountAsync(userId, cancellationToken);
        if (user.PasswordHash is { } hash && (currentPassword is null || !hasher.Matches(currentPassword, hash)))
        {
            return new PasswordChange(PasswordChangeOutcome.WrongCurrent);
        }

        if (policy.RejectionReason(newPassword) is { } rejection)
        {
            return new PasswordChange(PasswordChangeOutcome.Unacceptable, rejection);
        }

        user.ChangePassword(hasher.Hash(newPassword), time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return new PasswordChange(PasswordChangeOutcome.Changed);
    }

    /// <param name="companyId">The caller's company, carried into the replacement so signing everybody else out does not
    /// also move the caller to another company.</param>
    public async Task<Session> SignOutOthersAsync(Guid userId, Guid? companyId, CancellationToken cancellationToken)
    {
        var user = await RequireAccountAsync(userId, cancellationToken);
        user.RevokeSessions();
        await db.SaveChangesAsync(cancellationToken);
        var company = companyId ?? (await memberships.FindCompanyIdsForUserAsync(userId, cancellationToken)).Cast<Guid?>().FirstOrDefault();
        return tokens.Issue(userId, company, user.PermissionVersion, rememberMe: false);
    }

    private async Task<AppUser> RequireAccountAsync(Guid userId, CancellationToken cancellationToken) =>
        await users.FindByIdAsync(userId, cancellationToken) ?? throw new InvalidOperationException(
            $"Authenticated user {userId} does not exist. A session outliving its account means deletion happened somewhere "
            + "that should only deactivate.");
}
