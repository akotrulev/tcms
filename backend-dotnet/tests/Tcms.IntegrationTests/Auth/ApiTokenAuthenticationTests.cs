using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// A CI job authenticating — the second way into the API: the credential resolves with no company open, the token
/// is capped by its role AND its owner, and revocation and expiry are enforced on the policed row. Ported from
/// <c>backend/src/test/java/com/tcms/auth/ApiTokenAuthenticationTest.java</c>.
/// </summary>
/// <remarks>
/// <para>The project-scoped read is <c>GET /projects/{projectId}</c>, where the Java read
/// <c>/projects/{projectId}/cases</c> (plan 026 D12): the subject is the credential, not the cases, and the cases
/// list is plan 027's to port, so the Java path would leave this class red until then.</para>
/// <para>Each test seeds its own two companies, so a test that deactivates the owner or deletes tokens touches no
/// other test's rows; the Java's re-activation and <c>DELETE FROM api_token</c> resets have nothing to undo.</para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ApiTokenAuthenticationTests : BothBackendsTest
{
    private const string Password = "correct-horse-battery";

    private Guid north;
    private Guid south;
    private Guid atlas;
    private Guid boreas;
    private Guid southProject;
    private Guid engineer;
    private SeededAccount admin = new(Guid.Empty, Guid.Empty, string.Empty, string.Empty);
    private string adminSession = string.Empty;

    [SetUp]
    public async Task SeedTwoCompaniesAndSignInTheAdmin()
    {
        north = await Seed.CompanyAsync(Cancellation);
        south = await Seed.CompanyAsync(Cancellation);
        atlas = await Seed.ProjectAsync(north, "ATA", Cancellation);
        boreas = await Seed.ProjectAsync(north, "BOR", Cancellation);
        southProject = await Seed.ProjectAsync(south, "STA", Cancellation);

        var adminEmail = NewAddress("admin-north");
        var adminId = await Seed.AccountAsync(adminEmail, "A. Admin", Password, Cancellation);
        engineer = await Seed.AccountAsync(NewAddress("engineer-north"), "E. Engineer", null, Cancellation);
        var southAdmin = await Seed.AccountAsync(NewAddress("admin-south"), "S. Admin", null, Cancellation);
        admin = new SeededAccount(north, adminId, adminEmail, Password);

        await Seed.MembershipAsync(north, adminId, "A. Admin", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(north, engineer, "E. Engineer", MembershipState.Active, Cancellation);
        await Seed.CompanyGrantAsync(north, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.TestEngineer, engineer, atlas, Cancellation);
        await Seed.CompanyReadBaselineAsync(north, Cancellation);

        await Seed.MembershipAsync(south, southAdmin, "S. Admin", MembershipState.Active, Cancellation);
        await Seed.CompanyGrantAsync(south, RoleIds.CompanyAdmin, southAdmin, Cancellation);
        await Seed.CompanyReadBaselineAsync(south, Cancellation);

        adminSession = await Api.Auth.SessionForAsync(admin, Cancellation);
    }

    [Test]
    public async Task Should_ReachAProjectScopedRead_When_ALiveTokenIsPresented()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation)).Secret;

        var response = await Api.Projects(secret).GetRawAsync(atlas, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK),
            "api_token is under FORCE RLS: only the instance-level lookup lets a credential resolve before a company is open");
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheTokenAsksForTheSiblingCompanysProject()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(null, Cancellation)).Secret;

        var response = await Api.Projects(secret).GetRawAsync(southProject, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the company comes from the token");
    }

    [Test]
    public async Task Should_AnswerUnauthorized_When_ASecretIsShapedLikeOursButIsNotOne()
    {
        var response = await Api.Projects(SecretMint.ApiTokenPrefix + "notarealtokenatall").GetRawAsync(atlas, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "401, not a 500");
    }

    [Test]
    public async Task Should_StillAcceptASession_When_TokensAreResolvedBesideIt()
    {
        var response = await Api.Projects(adminSession).GetRawAsync(atlas, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the token resolver skips sessions, and only ours");
    }

    [Test]
    public async Task Should_NotBeACompanyAdmin_When_ACompanyAdminsTokenCarriesAutomationService()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation)).Secret;

        var asAdmin = await Api.ApiTokens(adminSession).ListRawAsync(Cancellation);
        var asToken = await Api.ApiTokens(secret).ListRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(asAdmin.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the admin's own session lists the company's tokens");
            Assert.That(asToken.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "their CI credential, same person, must not");
        });
    }

    [Test]
    public async Task Should_HoldExactlyTheRolesGrantOnTheProject_When_TheOwnerHoldsMore()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation)).Secret;

        var held = await Api.Me(secret).PermissionKeysAsync(atlas, Cancellation);
        var adminHeld = await Api.Me(adminSession).PermissionKeysAsync(atlas, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.EquivalentTo(new[]
            {
                "project:read", "case:read", "run:create", "result:submit",
                "evidence:attach", "case:create", "issue:read", "board:read",
            }), "roles spec §A6, the exact grant, as a set");
            Assert.That(adminHeld, Does.Contain("case:delete"), "the owner holds more");
        });
    }

    [Test]
    public async Task Should_CapAStrongRoleByAWeakOwner_When_TheTokenWasSeededPastTheEndpoint()
    {
        var secret = SecretMint.ApiToken();
        await Seed.ApiTokenAsync(north, engineer, RoleIds.CompanyAdmin, secret, null, Cancellation);

        var held = await Api.Me(secret.Secret).PermissionKeysAsync(atlas, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Does.Not.Contain("company:members"), "Company Admin's, which the owner does not hold");
            Assert.That(held, Does.Not.Contain("token:issue"), "Company Admin's, which the owner does not hold");
            Assert.That(held, Does.Not.Contain("project:create"), "Company Admin's, which the owner does not hold");
            Assert.That(held, Does.Contain("case:read"), "the cap narrowed rather than emptied");
            Assert.That(held, Does.Contain("case:create"), "the cap narrowed rather than emptied");
        });
    }

    [Test]
    public async Task Should_BeInertOnEveryOtherProject_When_TheTokenIsProjectScoped()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation)).Secret;

        var own = await Api.Projects(secret).GetRawAsync(atlas, Cancellation);
        var other = await Api.Projects(secret).GetRawAsync(boreas, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), "its own project");
            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.NotFound),
                "same company, owner and role: only the project differs, and the answer is another company's 404");
        });
    }

    [Test]
    public async Task Should_ReachEveryProjectTheOwnerCan_When_TheTokenIsUnscoped()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(null, Cancellation)).Secret;

        var first = await Api.Projects(secret).GetRawAsync(atlas, Cancellation);
        var second = await Api.Projects(secret).GetRawAsync(boreas, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK), "Atlas");
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), "Boreas");
        });
    }

    [Test]
    public async Task Should_AdministerNothingCompanyWide_When_TheTokenCarriesAutomationService()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(null, Cancellation)).Secret;

        var held = await Api.Me(secret).PermissionKeysAsync(null, Cancellation);
        var adminHeld = await Api.Me(adminSession).PermissionKeysAsync(null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Does.Not.Contain("company:members"));
            Assert.That(held, Does.Not.Contain("company:teams"));
            Assert.That(held, Does.Not.Contain("company:settings"));
            Assert.That(held, Does.Not.Contain("token:issue"));
            Assert.That(held, Does.Not.Contain("project:create"));
            Assert.That(held, Does.Not.Contain("audit:view"));
            Assert.That(adminHeld, Does.Contain("token:issue"), "the owner administers");
        });
    }

    [Test]
    public async Task Should_RefuseTheNextRequest_When_TheTokenIsRevoked()
    {
        var issued = await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation);

        var revoke = await Api.ApiTokens(adminSession).RevokeRawAsync(issued.Token.Id, Cancellation);
        var lookupStillThere = await Identity.LookupExistsAsync(issued.Secret, Cancellation);
        var after = await Api.Projects(issued.Secret).GetRawAsync(atlas, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(revoke.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), revoke.Content);
            Assert.That(lookupStillThere, Is.True, "the lookup row stays, so only the policed row's usability refuses it");
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    [Test]
    public async Task Should_AnswerUnauthorized_When_TheTokenHasExpired()
    {
        var secret = SecretMint.ApiToken();
        await Seed.ApiTokenAsync(north, admin.UserId, RoleIds.AutomationService, secret, TargetNow.AddHours(-1), Cancellation);

        var response = await Api.Projects(secret.Secret).GetRawAsync(atlas, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "expiry is checked where revocation is");
    }

    [Test]
    public async Task Should_RecordATime_When_AFreshTokenIsFirstUsed()
    {
        var issued = await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation);
        var before = await Identity.LastUsedAtAsync(north, issued.Token.Id, Cancellation);

        var response = await Api.Projects(issued.Secret).GetRawAsync(atlas, Cancellation);
        var after = await Identity.LastUsedAtAsync(north, issued.Token.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.Null, "null until used: the state a revocation candidate is in");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(after, Is.Not.Null);
        });
    }

    [Test]
    public async Task Should_NotWriteAgain_When_ASecondRequestFallsInsideTheResolutionWindow()
    {
        var issued = await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation);
        await Api.Projects(issued.Secret).GetRawAsync(atlas, Cancellation);
        var first = await Identity.LastUsedAtAsync(north, issued.Token.Id, Cancellation);

        await Api.Projects(issued.Secret).GetRawAsync(atlas, Cancellation);
        var second = await Identity.LastUsedAtAsync(north, issued.Token.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first, Is.Not.Null, "the first use wrote");
            Assert.That(second, Is.EqualTo(first), "one UPDATE per request would contend on the busiest token's row");
        });
    }

    [Test]
    public async Task Should_RecordNothing_When_TheCredentialIsRefused()
    {
        var secret = SecretMint.ApiToken();
        var tokenId = await Seed.ApiTokenAsync(north, admin.UserId, RoleIds.AutomationService, secret, TargetNow.AddHours(-1), Cancellation);

        var response = await Api.Projects(secret.Secret).GetRawAsync(atlas, Cancellation);
        var lastUsed = await Identity.LastUsedAtAsync(north, tokenId, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(lastUsed, Is.Null, "last used, not last attempted");
        });
    }

    [Test]
    public async Task Should_KillTheTokensTheyIssued_When_TheOwnerIsDeactivated()
    {
        var secret = (await Api.ApiTokens(adminSession).IssueForCiAsync(atlas, Cancellation)).Secret;
        var before = await Api.Projects(secret).GetRawAsync(atlas, Cancellation);

        await Seed.DeactivateAsync(admin.UserId, Cancellation);
        var after = await Api.Projects(secret).GetRawAsync(atlas, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), "before");
            Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
                "the account gate holds for a token: deactivating a person ends every credential they issued");
        });
    }
}
