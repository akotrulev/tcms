using System.Diagnostics;
using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// The authentication surface over HTTP: signing in, using the session, and redeeming an invitation. Ported from
/// <c>backend/src/test/java/com/tcms/auth/AuthEndpointTest.java</c>.
/// </summary>
/// <remarks>
/// <para>Where the Java provisioned through <c>CompanyProvisioningService</c> and accepted through
/// <c>InvitationService</c>, <see cref="Seed.ProvisionedAdminAsync"/> and <see cref="Seed.PendingAdminAsync"/> write the
/// rows those leave; addresses and invitation tokens are fresh per test, so no limit counted by an earlier run
/// on the shared Java stack carries over.</para>
/// <para>Not ported: "leaves no company context behind on the thread". Its subject is the Java
/// <c>ThreadLocal</c>; the .NET company context is the request's DI scope, which ends with the request (plan 025
/// §5), and the tenancy tests own that.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class AuthEndpointTests : BothBackendsTest
{
    private const string Password = "correct-horse-battery";

    [Test]
    public async Task Should_ReturnATokenAndTheMembershipDisplayName_When_AnActiveAccountSignsIn()
    {
        var account = await Seed.ProvisionedAdminAsync("In User", Password, Cancellation);

        var session = await Api.Auth.LoginAsync(LoginOf(account), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(session.Token, Is.Not.Empty);
            Assert.That(session.ExpiresAt, Is.GreaterThan(TargetNow));
            Assert.That(session.User.DisplayName, Is.EqualTo("In User"),
                "the membership's name; provisioning names the account and the membership alike (§6u)");
            Assert.That(session.User.Email, Is.EqualTo(account.Email));
        });
    }

    [Test]
    public async Task Should_RefuseWithNoBody_When_TheAccountIsInvitedButNotActivated()
    {
        var pending = await Seed.PendingAdminAsync("Pending", SecretMint.Invitation(), TargetNow.AddDays(7), Cancellation);

        var refused = await Api.Auth.LoginRawAsync(new LoginRequestDto { Email = pending.Email, Password = Password }, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), refused.Content);
        Assert.That(refused.Content, Is.Empty,
            "a body telling 'not activated' from 'no such account' turns the form into an instance-wide directory");
    }

    [Test]
    public async Task Should_AnswerIdentically_When_ThePasswordIsWrongOrTheAddressUnknown()
    {
        var account = await Seed.ProvisionedAdminAsync("Same Answer", Password, Cancellation);

        var wrongPassword = await Api.Auth.LoginRawAsync(
            new LoginRequestDto { Email = account.Email, Password = "wrong-password-entirely" }, Cancellation);
        var unknownAddress = await Api.Auth.LoginRawAsync(
            new LoginRequestDto { Email = NewAddress("nobody"), Password = Password }, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(wrongPassword.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "wrong password");
            Assert.That(unknownAddress.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "unknown address");
            Assert.That(wrongPassword.Content, Is.Empty, "wrong password");
            Assert.That(unknownAddress.Content, Is.Empty, "unknown address");
        });
    }

    [Test]
    public async Task Should_SpendAHashsWorth_When_TheAddressIsUnknown()
    {
        var clock = Stopwatch.StartNew();
        var refused = await Api.Auth.LoginRawAsync(
            new LoginRequestDto { Email = NewAddress("definitely-nobody"), Password = Password }, Cancellation);
        clock.Stop();

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), refused.Content);
        Assert.That(clock.Elapsed, Is.GreaterThan(TimeSpan.FromMilliseconds(50)),
            "far below one hash and far above a bare row lookup: without the dummy hash an unknown address answers "
            + "two orders of magnitude faster than a wrong password");
    }

    [Test]
    public async Task Should_SignIn_When_TheAddressIsTypedInAnotherCase()
    {
        var account = await Seed.ProvisionedAdminAsync("Case User", Password, Cancellation);

        var session = await Api.Auth.LoginAsync(
            new LoginRequestDto { Email = account.Email.ToUpperInvariant(), Password = Password }, HttpStatusCode.OK, Cancellation);

        Assert.That(session.User.Email, Is.EqualTo(account.Email), "citext compares without case and stores as typed");
    }

    [Test]
    public async Task Should_RefuseMe_When_NoTokenIsPresented()
    {
        var response = await Api.Me(string.Empty).GetRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }

    [Test]
    public async Task Should_AnswerMeAndPermissionsFromTheTokensCompany_When_ASessionAsks()
    {
        var account = await Seed.ProvisionedAdminAsync("Me User", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var me = await Api.Me(token).GetAsync(HttpStatusCode.OK, Cancellation);
        var permissions = await Api.Me(token).PermissionKeysAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(me.DisplayName, Is.EqualTo("Me User"));
            Assert.That(permissions, Does.Contain("company:settings"),
                "the first Company Admin holds company-wide capability, resolved against the company in the token");
        });
    }

    [Test]
    public async Task Should_StopAcceptingTheToken_When_TheAccountIsDeactivated()
    {
        var account = await Seed.ProvisionedAdminAsync("Epoch User", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);
        await Api.Me(token).GetAsync(HttpStatusCode.OK, Cancellation);

        await Seed.DeactivateAsync(account.UserId, Cancellation);
        var response = await Api.Me(token).GetRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
            "without the epoch check an 8-hour session outlives the account being switched off");
    }

    [Test]
    public async Task Should_RefuseAStaleEpoch_When_TheAccountStaysActive()
    {
        var account = await Seed.ProvisionedAdminAsync("Epoch Only", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        await Seed.RevokeSessionsAsync(account.UserId, Cancellation);
        var stale = await Api.Me(token).GetRawAsync(Cancellation);
        var fresh = await Api.Me(await Api.Auth.SessionForAsync(account, Cancellation)).GetRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
                "a grant change moves pv and leaves the account ACTIVE: the old token must lose its old authority");
            Assert.That(fresh.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a new sign-in carries the new epoch");
        });
    }

    [Test]
    public async Task Should_Refuse_When_TheSignatureIsNotTheInstances()
    {
        const string Forged = "eyJhbGciOiJIUzI1NiJ9."
            + "eyJpc3MiOiJ0Y21zIiwic3ViIjoiMDAwMDAwMDAtMDAwMC0wMDAwLTAwMDAtMDAwMDAwMDAw"
            + "MDAxIiwicHYiOjAsImV4cCI6NDEwMjQ0NDgwMH0.this-signature-is-not-real";

        var response = await Api.Me(Forged).GetRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "if this is 200 nothing else here means anything");
    }

    [Test]
    public async Task Should_Refuse_When_ACorrectlySignedTokenNamesAnotherIssuer()
    {
        var account = await Seed.ProvisionedAdminAsync("Issuer User", Password, Cancellation);
        var foreign = SessionTokenForger.Sign(
            Suite.SessionSigningKey(),
            new SessionClaims(
                "some-other-deployment",
                account.UserId,
                account.CompanyId,
                await Identity.PermissionVersionAsync(account.UserId, Cancellation),
                Ids.NewId(),
                TargetNow,
                TargetNow.AddMinutes(10)));

        var response = await Api.Me(foreign).GetRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
            "signed with this instance's key and well formed in every claim but iss");
    }

    [Test]
    public async Task Should_AnswerNoContentAndLeaveTheTokenWorking_When_ASessionLogsOut()
    {
        var account = await Seed.ProvisionedAdminAsync("Logout User", Password, Cancellation);
        var token = await Api.Auth.SessionForAsync(account, Cancellation);

        var logout = await Api.Auth.LogoutRawAsync(token, Cancellation);
        var after = await Api.Me(token).GetRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(logout.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), logout.Content);
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.OK),
                "a stateless token has nothing server-side to revoke; asserting a comfortable fiction would hide that");
        });
    }

    [Test]
    public async Task Should_PreviewAcceptOnceAndAdmit_When_AnInvitationIsRedeemed()
    {
        var invitation = SecretMint.Invitation();
        var pending = await Seed.PendingAdminAsync("New Admin", invitation, TargetNow.AddDays(7), Cancellation);

        var preview = await Api.Auth.PreviewInvitationAsync(invitation.Secret, HttpStatusCode.OK, Cancellation);
        var accepted = await Api.Auth.AcceptInvitationRawAsync(invitation.Secret, new InvitationAcceptDto { Password = Password }, Cancellation);
        var spent = await Api.Auth.AcceptInvitationRawAsync(invitation.Secret, new InvitationAcceptDto { Password = Password }, Cancellation);
        var signIn = await Api.Auth.LoginRawAsync(new LoginRequestDto { Email = pending.Email, Password = Password }, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(preview.Email, Is.EqualTo(pending.Email));
            Assert.That(preview.PasswordRequired, Is.True);
            Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), accepted.Content);
            Assert.That(spent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound),
                "single-use, and a spent token is indistinguishable from a made-up one");
            Assert.That(signIn.StatusCode, Is.EqualTo(HttpStatusCode.OK), signIn.Content);
        });
    }

    [Test]
    public async Task Should_AnswerNotFoundWithNoBody_When_TheInvitationTokenIsMadeUp()
    {
        var response = await Api.Auth.PreviewInvitationRawAsync($"not-a-token-{Ids.NewId():N}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(response.Content, Is.Empty);
    }

    [Test]
    public async Task Should_ExplainTheRejection_When_TheChosenPasswordIsWeak()
    {
        var invitation = SecretMint.Invitation();
        await Seed.PendingAdminAsync("Weak Pass", invitation, TargetNow.AddDays(7), Cancellation);

        var response = await Api.Auth.AcceptInvitationRawAsync(invitation.Secret, new InvitationAcceptDto { Password = "short" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
        var problem = ApiClient.Deserialize<Tcms.Http.Contract.Problem>(response);
        Assert.That(problem.Detail, Does.Contain("at least"),
            "it describes the password just typed, not the account, so it leaks nothing");
    }

    [Test]
    public async Task Should_AnswerTheRoutesOwnNotFound_When_AnInvitationIsAskedAnonymously()
    {
        var response = await Api.Auth.PreviewInvitationRawAsync($"anything-{Ids.NewId():N}", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound),
            "/auth/** is open: someone accepting an invitation has nothing to authenticate with");
    }

    private static LoginRequestDto LoginOf(SeededAccount account) =>
        new() { Email = account.Email, Password = account.Password };
}
