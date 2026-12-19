using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// Issues and redeems company invitations — the Java <c>InvitationService</c>. Everything that can be wrong with a
/// presented token (unknown, expired, spent, membership removed, account deactivated) is one answer,
/// <see cref="InvitationRefusal.NotRedeemable"/>, so the surface a stranger can reach is no oracle.
/// </summary>
/// <remarks>
/// <para>Issuing runs in the caller's company scope and transaction; the mail goes out through <see cref="AfterCommit"/>
/// (plan 026 D16). Preview and redemption run before authentication: the invitation is found by digest in a child
/// instance scope, and its company — server-side data the verified secret resolved, never a request value — is opened in a
/// child scope of its own (<see cref="ChildScopes"/>, D24).</para>
/// <para>Scoped. <see cref="Delivered"/> answers, for the scope that issued, whether the mail actually left: it is what
/// <c>POST /users</c> reports as <c>emailed</c> (plan 026 D36).</para>
/// </remarks>
internal sealed partial class InvitationService(
    TcmsDbContext db,
    ChildScopes scopes,
    AfterCommit afterCommit,
    IInvitationMailer mailer,
    PasswordPolicy passwordPolicy,
    PasswordHasher passwordHasher,
    IOptions<InvitationOptions> options,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<InvitationService> logger) : IInvitationService
{
    private const string AlreadyHasPassword =
        "This account already has a password. Accept without one, then sign in with your existing password.";

    private static readonly InvitationAcceptance NotRedeemable = new InvitationAcceptance.Refused(InvitationRefusal.NotRedeemable, null);

    private readonly HashSet<(Guid CompanyId, Guid UserId)> delivered = [];

    public async Task<InvitationIssue> IssueIfPendingAsync(
        Guid companyId, Guid userId, Guid? issuedBy, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var membership = await db.Set<CompanyMembership>()
            .SingleOrDefaultAsync(row => row.CompanyId == companyId && row.UserId == userId, cancellationToken);
        if (membership is null || membership.IsActive)
        {
            return new InvitationIssue(null, null, false);
        }

        var outstanding = await OutstandingAsync(companyId, userId, cancellationToken);
        if (outstanding is not null)
        {
            if (outstanding.IsRedeemable(now))
            {
                return new InvitationIssue(null, new DateTimeOffset(outstanding.ExpiresAt, TimeSpan.Zero), false);
            }

            db.Remove(outstanding);
            await db.SaveChangesAsync(cancellationToken);
        }

        return await MintAsync(companyId, membership, issuedBy, now, cancellationToken);
    }

    public async Task<InvitationIssue> ReissueAsync(
        Guid companyId, Guid userId, Guid? issuedBy, CancellationToken cancellationToken)
    {
        await using var own = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await db.Set<MembershipInvitation>()
            .Where(row => row.CompanyId == companyId && row.UserId == userId && row.ConsumedAt == null)
            .ExecuteDeleteAsync(cancellationToken);
        var issued = await IssueIfPendingAsync(companyId, userId, issuedBy, cancellationToken);
        if (own is not null)
        {
            await own.CommitAsync(cancellationToken);
        }

        return issued;
    }

    public async Task<InvitationDescription?> PreviewAsync(string? secret, CancellationToken cancellationToken)
    {
        if (await FindRedeemableAsync(secret, cancellationToken) is not { } invitation)
        {
            return null;
        }

        return await scopes.InCompanyAsync(invitation.CompanyId, async services =>
        {
            var scoped = services.GetRequiredService<TcmsDbContext>();
            var user = await scoped.Set<AppUser>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == invitation.UserId, cancellationToken);
            var membership = await scoped.Set<CompanyMembership>().AsNoTracking().SingleOrDefaultAsync(
                row => row.CompanyId == invitation.CompanyId && row.UserId == invitation.UserId, cancellationToken);
            return user is null || membership is null || membership.Status != MembershipStatus.Invited || user.Status == UserStatus.Deactivated
                ? null
                : new InvitationDescription(user.Email, membership.DisplayName, user.PasswordHash is null);
        });
    }

    public async Task<InvitationAcceptance> AcceptAsync(string? secret, string? password, CancellationToken cancellationToken)
    {
        if (await FindRedeemableAsync(secret, cancellationToken) is not { } invitation)
        {
            return NotRedeemable;
        }

        try
        {
            return await scopes.InCompanyAsync(
                invitation.CompanyId,
                services => RedeemAsync(services.GetRequiredService<TcmsDbContext>(), invitation.Id, password, cancellationToken));
        }
        catch (DbUpdateConcurrencyException)
        {
            LostTheRace(invitation.Id);
            return NotRedeemable;
        }
    }

    /// <summary>Whether this scope sent <paramref name="userId"/>'s invitation to <paramref name="companyId"/> to a relay that took it.</summary>
    public bool Delivered(Guid companyId, Guid userId) => delivered.Contains((companyId, userId));

    private Task<MembershipInvitation?> OutstandingAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        db.Set<MembershipInvitation>().SingleOrDefaultAsync(
            row => row.CompanyId == companyId && row.UserId == userId && row.ConsumedAt == null, cancellationToken);

    /// <summary>Mints, stores and queues a fresh invitation: the one place a token is created.</summary>
    private async Task<InvitationIssue> MintAsync(
        Guid companyId, CompanyMembership membership, Guid? issuedBy, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var token = InvitationTokens.Generate();
        var expiresAt = now + options.Value.Validity;
        db.Add(MembershipInvitation.Issue(ids.NewId(), companyId, membership.UserId, token.Hash, expiresAt, issuedBy, now));
        await db.SaveChangesAsync(cancellationToken);
        var acceptUrl = options.Value.AcceptUrl(token.Secret);
        await SendAfterCommitAsync(companyId, membership, acceptUrl, expiresAt, cancellationToken);
        return new InvitationIssue(acceptUrl, expiresAt, true);
    }

    private async Task SendAfterCommitAsync(
        Guid companyId, CompanyMembership membership, string acceptUrl, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        var email = await db.Set<AppUser>().Where(user => user.Id == membership.UserId).Select(user => user.Email)
            .SingleOrDefaultAsync(cancellationToken);
        if (email is null)
        {
            AccountMissing(membership.UserId);
            return;
        }

        var companyName = await db.Set<Company>().Where(company => company.Id == companyId).Select(company => company.DisplayName)
            .SingleOrDefaultAsync(cancellationToken) ?? "your company";
        var message = new InvitationMessage(email, membership.DisplayName, companyName, acceptUrl, expiresAt);
        await afterCommit.RunAsync(db, token => SendAsync(companyId, membership.UserId, message, token), cancellationToken);
    }

    private async Task SendAsync(Guid companyId, Guid userId, InvitationMessage message, CancellationToken cancellationToken)
    {
        using var activity = IdentityTelemetry.Source.StartActivity(IdentityTelemetry.InvitationSendSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var delivery = await mailer.SendAsync(message, cancellationToken);
        var outcome = IdentityTelemetry.OutcomeOf(delivery);
        activity?.SetTag(TelemetryAttributes.Outcome, outcome);
        if (delivery == InvitationDelivery.Failed)
        {
            activity?.SetStatus(ActivityStatusCode.Error, "The relay did not take the invitation mail.");
        }
        else if (delivery == InvitationDelivery.Sent)
        {
            delivered.Add((companyId, userId));
        }

        IdentityTelemetry.InvitationsSent.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
    }

    /// <summary>
    /// Re-reads the invitation inside the company's transaction — the redeemability check that matters is this one; the
    /// earlier read only said which company to open.
    /// </summary>
    private async Task<InvitationAcceptance> RedeemAsync(
        TcmsDbContext scoped, Guid invitationId, string? password, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var transaction = await scoped.Database.BeginTransactionAsync(cancellationToken);
        var invitation = await scoped.Set<MembershipInvitation>().SingleOrDefaultAsync(row => row.Id == invitationId, cancellationToken);
        if (invitation is null || !invitation.IsRedeemable(now))
        {
            return NotRedeemable;
        }

        var user = await scoped.Set<AppUser>().SingleOrDefaultAsync(row => row.Id == invitation.UserId, cancellationToken);
        var membership = await scoped.Set<CompanyMembership>().SingleOrDefaultAsync(
            row => row.CompanyId == invitation.CompanyId && row.UserId == invitation.UserId, cancellationToken);
        if (user is null || membership is null || user.Status == UserStatus.Deactivated || membership.Status != MembershipStatus.Invited)
        {
            return NotRedeemable;
        }

        var passwordRequired = user.PasswordHash is null;
        if (passwordRequired && (password is null || passwordPolicy.RejectionReason(password) is not null))
        {
            return new InvitationAcceptance.Refused(InvitationRefusal.PasswordUnacceptable, passwordPolicy.RejectionReason(password));
        }

        if (!passwordRequired && !string.IsNullOrEmpty(password))
        {
            return new InvitationAcceptance.Refused(InvitationRefusal.PasswordNotRequired, AlreadyHasPassword);
        }

        invitation.Consume(now);
        membership.Accept(now);
        if (password is not null && passwordRequired)
        {
            user.Activate(passwordHasher.Hash(password), now);
        }
        else
        {
            user.RevokeSessions();
        }

        await scoped.SaveChangesAsync(cancellationToken);
        await scoped.Database.ExecuteSqlAsync(
            $"SELECT tcms_grant_company_read_baseline({invitation.CompanyId})", cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        Redeemed(invitationId, user.Id, invitation.CompanyId, passwordRequired);
        return new InvitationAcceptance.Accepted(user.Id, invitation.CompanyId, user.Email, passwordRequired);
    }

    /// <summary>
    /// A presented secret to an unconsumed, unexpired invitation, read in a child instance scope: <c>membership_invitation</c>
    /// is instance-level (ERD §0.1, plan 026 D10), which is what makes this possible with no company known.
    /// </summary>
    private async Task<MembershipInvitation?> FindRedeemableAsync(string? secret, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return null;
        }

        var hash = InvitationTokens.Hash(secret);
        var now = time.GetUtcNow();
        var found = await scopes.InInstanceAsync(services => services.GetRequiredService<TcmsDbContext>()
            .Set<MembershipInvitation>().AsNoTracking().SingleOrDefaultAsync(row => row.TokenHash == hash, cancellationToken));
        return found is not null && found.IsRedeemable(now) ? found : null;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Invitation issued for user {UserId}, which no longer exists; not sending")]
    private partial void AccountMissing(Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Concurrent redemption of invitation {InvitationId} lost the race")]
    private partial void LostTheRace(Guid invitationId);

    [LoggerMessage(Level = LogLevel.Information, Message =
        "Invitation {InvitationId} redeemed by user {UserId} for company {CompanyId} (password set: {PasswordSet})")]
    private partial void Redeemed(Guid invitationId, Guid userId, Guid companyId, bool passwordSet);
}
