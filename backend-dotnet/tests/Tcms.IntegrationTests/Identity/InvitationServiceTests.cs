using System.Text.RegularExpressions;
using Tcms.Identity;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The invitation and activation path, the only way into a company: one single-use secret, stored as a digest, that
/// opens exactly one membership, costs nothing when an attempt fails, and tells a stranger nothing. Ported from
/// <c>backend/src/test/java/com/tcms/identity/InvitationServiceTest.java</c>; drives <see cref="IInvitationService"/>
/// (B5). Its nested groups (Issuing, Accepting, SecondCompany, Preview) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>DotnetOnly on the run's host, which has no mail relay (plan 026 D16): the service is the subject, and the Java
/// drove the bean.</para>
/// <para>The Java issued through <c>CompanyProvisioningService.provision</c>, which calls
/// <c>InvitationService.issueIfPending</c>. Provisioning is plan 026 Q7's subject (the operator verbs, B9), so the
/// Issuing group seeds what provisioning leaves before it issues (<see cref="Seed.UninvitedAdminAsync"/>) and calls the
/// issue directly; the provisioning-only assertions — <c>wasNoOp</c> and the account reused for a second company's
/// administrator — are Q7's. The Accepting, SecondCompany and Preview groups start from what provisioning leaves after
/// it issues (<see cref="Seed.PendingAdminAsync"/>, its token minted by <see cref="SecretMint"/>). Expiry is the host's
/// clock.</para>
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed partial class InvitationServiceTests : DotnetOnlyTest
{
    private const string GoodPassword = "correct-horse-battery";

    private static readonly InvitationAcceptance NotRedeemable = new InvitationAcceptance.Refused(InvitationRefusal.NotRedeemable, null);

    private InvitationFlow Invitations => new(App);

    private AccessProbe Access => new(Postgres.OwnerConnectionString);

    private DateTimeOffset Now => App.Time.GetUtcNow();

    [Test]
    public async Task Issuing_Should_MintALinkAndAnExpiry_When_ThePendingAdministratorHasNoInvitation()
    {
        var admin = await Seed.UninvitedAdminAsync(await Seed.CompanyAsync(Cancellation), "Inv Admin", Cancellation);

        var issued = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issued.Issued, Is.True);
            Assert.That(issued.AcceptUrl, Does.StartWith("http://localhost:5173/accept-invitation?token="),
                "a pending administrator with no link is a company nobody can enter");
            Assert.That(issued.ExpiresAt, Is.Not.Null);
        });
    }

    [Test]
    public async Task Issuing_Should_StoreADigestAndNeverTheToken_When_AnInvitationIsMinted()
    {
        var admin = await Seed.UninvitedAdminAsync(await Seed.CompanyAsync(Cancellation), "Inv Admin", Cancellation);

        var issued = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);

        var hashes = await Access.OutstandingInvitationHashesAsync(admin.CompanyId, admin.UserId, Cancellation);
        Assert.That(hashes, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(hashes[0], Is.Not.EqualTo(InvitationFlow.SecretOf(issued)), "a database read must not be enough to become an administrator");
            Assert.That(hashes[0], Does.Match(HexDigest()));
        });
    }

    [Test]
    public async Task Issuing_Should_LeaveTheLiveLinkAlone_When_IssuedAgain()
    {
        var admin = await Seed.UninvitedAdminAsync(await Seed.CompanyAsync(Cancellation), "Inv Admin", Cancellation);
        var first = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);

        var second = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);

        var accepted = await Invitations.AcceptAsync(InvitationFlow.SecretOf(first), GoodPassword, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.AcceptUrl, Is.Null, "a replacement would invalidate the link already in someone's inbox");
            Assert.That(second.Issued, Is.False);
            Assert.That(second.ExpiresAt, Is.EqualTo(first.ExpiresAt));
            Assert.That(accepted, Is.InstanceOf<InvitationAcceptance.Accepted>());
        });
    }

    [Test]
    public async Task Issuing_Should_ReissueAndKeepTheLapsedTokenDead_When_TheInvitationExpired()
    {
        var admin = await Seed.UninvitedAdminAsync(await Seed.CompanyAsync(Cancellation), "Inv Admin", Cancellation);
        var first = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);
        await Seed.ExpireInvitationAsync(admin.CompanyId, admin.UserId, Now.AddDays(-1), Cancellation);

        var second = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);

        var lapsed = await Invitations.AcceptAsync(InvitationFlow.SecretOf(first), GoodPassword, Cancellation);
        var fresh = await Invitations.AcceptAsync(InvitationFlow.SecretOf(second), GoodPassword, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.Issued, Is.True);
            Assert.That(lapsed, Is.EqualTo(NotRedeemable));
            Assert.That(fresh, Is.InstanceOf<InvitationAcceptance.Accepted>());
        });
    }

    [Test]
    public async Task Issuing_Should_IssueNothing_When_TheAdministratorHasAccepted()
    {
        var admin = await Seed.UninvitedAdminAsync(await Seed.CompanyAsync(Cancellation), "Inv Admin", Cancellation);
        var first = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);
        await Invitations.AcceptAsync(InvitationFlow.SecretOf(first), GoodPassword, Cancellation);

        var second = await Invitations.IssueAsync(admin.CompanyId, admin.UserId, Cancellation);

        Assert.That(second, Is.EqualTo(new InvitationIssue(null, null, false)));
    }

    [Test]
    public async Task Accepting_Should_ActivateBothRowsAndSetThePassword_When_TheTokenIsRedeemed()
    {
        var invitation = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);
        var before = (await Access.AccountAsync(admin.UserId, Cancellation)).PermissionVersion;

        var outcome = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);

        var account = await Access.AccountAsync(admin.UserId, Cancellation);
        var membership = await Access.MembershipAsync(admin.CompanyId, admin.UserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<InvitationAcceptance.Accepted>().With.Property("PasswordSet").True);
            Assert.That(account.Status, Is.EqualTo("ACTIVE"));
            Assert.That(account.PasswordHash, Does.StartWith("{bcrypt}"), "the algorithm is written into the hash");
            Assert.That(account.PermissionVersion, Is.GreaterThan(before), "every token issued before activation must stop working");
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Active));
            Assert.That(membership?.AcceptedAt, Is.Not.Null);
        });
    }

    [Test]
    public async Task Accepting_Should_GrantTheCompanyReadBaseline_When_TheMembershipLacksOne()
    {
        var invitation = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);
        await Seed.DeleteCompanyReadBaselineAsync(admin.CompanyId, admin.UserId, Cancellation);

        var outcome = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);

        Assert.That(outcome, Is.InstanceOf<InvitationAcceptance.Accepted>());
        Assert.That(await Access.BaselineGrantCountAsync(admin.CompanyId, admin.UserId, Cancellation), Is.EqualTo(1),
            "accepting is the moment a person joins, and every member holds company:read");
    }

    [Test]
    public async Task Accepting_Should_RefuseTheSecondAttempt_When_TheTokenWasRedeemed()
    {
        var invitation = SecretMint.Invitation();
        await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);

        var first = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);
        var second = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.InstanceOf<InvitationAcceptance.Accepted>());
            Assert.That(second, Is.EqualTo(NotRedeemable));
        });
    }

    [Test]
    public async Task Accepting_Should_StaySpent_When_TheMembershipIsInvitedAgain()
    {
        var invitation = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);
        await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);
        await Seed.ForceMembershipStateAsync(admin.CompanyId, admin.UserId, MembershipState.Invited, Cancellation);

        var again = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);

        var outstanding = await Access.OutstandingInvitationIdsAsync(admin.CompanyId, admin.UserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(NotRedeemable), "single use must rest on consumed_at, not on the membership leaving INVITED");
            Assert.That(outstanding, Is.Empty, "a spent invitation reading as outstanding blocks the next issue");
        });
    }

    [Test]
    public async Task Accepting_Should_GiveOneAnswer_When_TheTokenIsUnknownEmptyOrMissing()
    {
        var unknown = await Invitations.AcceptAsync("not-a-real-token", GoodPassword, Cancellation);
        var empty = await Invitations.AcceptAsync(string.Empty, GoodPassword, Cancellation);
        var missing = await Invitations.AcceptAsync(null, GoodPassword, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unknown, Is.EqualTo(NotRedeemable), "unknown");
            Assert.That(empty, Is.EqualTo(NotRedeemable), "empty");
            Assert.That(missing, Is.EqualTo(NotRedeemable), "missing");
        });
    }

    [Test]
    public async Task Accepting_Should_KeepTheInvitation_When_ThePasswordIsRejected()
    {
        var invitation = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);

        var tooShort = await Invitations.AcceptAsync(invitation.Secret, "short", Cancellation);

        var account = await Access.AccountAsync(admin.UserId, Cancellation);
        var retried = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(tooShort, Is.InstanceOf<InvitationAcceptance.Refused>()
                .With.Property("Reason").EqualTo(InvitationRefusal.PasswordUnacceptable));
            Assert.That(account.Status, Is.EqualTo("INVITED"));
            Assert.That(retried, Is.InstanceOf<InvitationAcceptance.Accepted>(), "a typo must not burn the only way in");
        });
    }

    [Test]
    public async Task Accepting_Should_RefuseAPassword_When_ItIsPastBcryptsSeventyTwoBytes()
    {
        var invitation = SecretMint.Invitation();
        await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);

        var outcome = await Invitations.AcceptAsync(invitation.Secret, new string('x', 73), Cancellation);

        Assert.That(outcome, Is.InstanceOf<InvitationAcceptance.Refused>().With.Property("Reason").EqualTo(InvitationRefusal.PasswordUnacceptable),
            "accepting it would verify only the first 72 bytes");
    }

    [Test]
    public async Task Accepting_Should_RefuseAndStayRemoved_When_TheMembershipWasOffboarded()
    {
        var invitation = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);
        await Seed.ForceMembershipStateAsync(admin.CompanyId, admin.UserId, MembershipState.Removed, Cancellation);

        var outcome = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);

        var membership = await Access.MembershipAsync(admin.CompanyId, admin.UserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(NotRedeemable), "offboarding must not be undone by a link still in the mailbox");
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Removed));
        });
    }

    [Test]
    public async Task Accepting_Should_Refuse_When_TheAccountIsDeactivated()
    {
        var invitation = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);
        await Seed.ForceDeactivatedAsync(admin.UserId, Cancellation);

        var outcome = await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);

        Assert.That(outcome, Is.EqualTo(NotRedeemable), "deactivation is the instance-wide off switch");
    }

    [Test]
    public async Task SecondCompany_Should_JoinWithoutTouchingThePassword_When_TheAccountAlreadyHasOne()
    {
        var first = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Two A", first, Now.AddDays(7), Cancellation);
        await Invitations.AcceptAsync(first.Secret, GoodPassword, Cancellation);
        var hashAfterFirst = (await Access.AccountAsync(admin.UserId, Cancellation)).PasswordHash;
        var second = SecretMint.Invitation();
        var companyB = await Seed.CompanyInvitingAsync(admin.UserId, "Two B", second, Now.AddDays(7), Cancellation);

        var outcome = await Invitations.AcceptAsync(second.Secret, null, Cancellation);

        var account = await Access.AccountAsync(admin.UserId, Cancellation);
        var membership = await Access.MembershipAsync(companyB, admin.UserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<InvitationAcceptance.Accepted>().With.Property("PasswordSet").False);
            Assert.That(account.PasswordHash, Is.EqualTo(hashAfterFirst));
            Assert.That(membership?.State, Is.EqualTo(MembershipState.Active));
        });
    }

    [Test]
    public async Task SecondCompany_Should_RefuseANewPassword_When_TheAccountAlreadyHasOne()
    {
        var first = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Pw A", first, Now.AddDays(7), Cancellation);
        await Invitations.AcceptAsync(first.Secret, GoodPassword, Cancellation);
        var second = SecretMint.Invitation();
        await Seed.CompanyInvitingAsync(admin.UserId, "Two B", second, Now.AddDays(7), Cancellation);

        var outcome = await Invitations.AcceptAsync(second.Secret, "a-brand-new-password", Cancellation);

        Assert.That(outcome, Is.InstanceOf<InvitationAcceptance.Refused>().With.Property("Reason").EqualTo(InvitationRefusal.PasswordNotRequired),
            "an invitation to a second company must not overwrite an existing credential, nor silently ignore the field");
    }

    [Test]
    public async Task Preview_Should_SayWhoTheHolderIsAndWhetherAPasswordIsNeeded_When_TheTokenIsRedeemable()
    {
        var invitation = SecretMint.Invitation();
        var admin = await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);

        var preview = await Invitations.PreviewAsync(invitation.Secret, Cancellation);

        Assert.That(preview, Is.EqualTo(new InvitationDescription(admin.Email, "Inv Admin", true)));
    }

    [Test]
    public async Task Preview_Should_SayNothing_When_TheTokenIsUnknownOrMissing()
    {
        var unknown = await Invitations.PreviewAsync("nope", Cancellation);
        var missing = await Invitations.PreviewAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unknown, Is.Null);
            Assert.That(missing, Is.Null);
        });
    }

    [Test]
    public async Task Preview_Should_SayNothing_When_TheTokenWasRedeemed()
    {
        var invitation = SecretMint.Invitation();
        await Seed.PendingAdminAsync("Inv Admin", invitation, Now.AddDays(7), Cancellation);
        await Invitations.AcceptAsync(invitation.Secret, GoodPassword, Cancellation);

        Assert.That(await Invitations.PreviewAsync(invitation.Secret, Cancellation), Is.Null);
    }

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex HexDigest();
}
