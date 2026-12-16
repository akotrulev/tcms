using Tcms.Identity;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The social policy layer against the real database — resolve, link, unlink; never provision. The unique constraints
/// are half the behaviour (the linking race's backstop, one identity per provider per account), so nothing here is
/// mocked. Ported from <c>backend/src/test/java/com/tcms/identity/SocialIdentityServiceTest.java</c>; drives
/// <see cref="ISocialIdentityService"/> (B4) in the instance scope.
/// </summary>
/// <remarks>
/// Fixture accounts arrive the way production's do: a provisioned administrator who accepted the invitation (ACTIVE,
/// with a password), a passwordless ACTIVE account (the Java <c>AppUser.federate</c>), and a provisioned administrator
/// who never accepted (INVITED).
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SocialIdentityServiceTests : DotnetOnlyTest
{
    private const string Password = "correct-horse-battery";

    private FederationFlow Social => new(App);

    private FederationProbe Federation => new(Postgres.OwnerConnectionString);

    [Test]
    public async Task Should_ResolveAndStampBothRows_When_ALinkedSubjectBelongsToAnActiveAccount()
    {
        var subject = $"gh-{Ids.NewId():N}";
        var account = await Seed.ProvisionedAdminAsync("SIS Login", Password, Cancellation);
        var linked = await Social.LinkAsync(account.UserId, SocialProviderKey.Github, SocialClaimsBuilder.For(subject), Cancellation);

        var resolution = await Social.ResolveLoginAsync(SocialProviderKey.Github, SocialClaimsBuilder.For(subject), Cancellation);

        var identity = await Federation.SocialIdentityAsync(SocialProviderKey.Github, subject, Cancellation);
        var lastLogin = await Federation.LastLoginAtAsync(account.UserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(linked, Is.InstanceOf<SocialLinkOutcome.Linked>(), "the link");
            Assert.That(resolution, Is.EqualTo(new SocialLoginResolution.Resolved(account.UserId)));
            Assert.That(identity?.LastLoginAt, Is.Not.Null, "user_social_identity.last_login_at");
            Assert.That(lastLogin, Is.Not.Null, "app_user.last_login_at");
        });
    }

    [Test]
    public async Task Should_RefuseAndStoreNothing_When_TheSubjectIsUnknown()
    {
        var subject = $"gh-nobody-{Ids.NewId():N}";

        var resolution = await Social.ResolveLoginAsync(SocialProviderKey.Github, SocialClaimsBuilder.For(subject), Cancellation);

        var stored = await Federation.SocialIdentityAsync(SocialProviderKey.Github, subject, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(resolution, Is.InstanceOf<SocialLoginResolution.Refused>());
            Assert.That(stored, Is.Null, "never a provision");
        });
    }

    [Test]
    public async Task Should_Refuse_When_TheLinkedAccountIsDeactivated()
    {
        var subject = $"gh-deact-{Ids.NewId():N}";
        var account = await Seed.ProvisionedAdminAsync("SIS Deactivated", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, subject, null, Cancellation);
        await Seed.DeactivateAsync(account.UserId, Cancellation);

        var resolution = await Social.ResolveLoginAsync(SocialProviderKey.Github, SocialClaimsBuilder.For(subject), Cancellation);

        Assert.That(resolution, Is.InstanceOf<SocialLoginResolution.Refused>(), "the same refusal");
    }

    [Test]
    public async Task Should_Refuse_When_TheLinkedAccountIsStillInvited()
    {
        var subject = $"gh-invited-{Ids.NewId():N}";
        var pending = await Seed.PendingAdminAsync("Not Yet", SecretMint.Invitation(), App.Time.GetUtcNow().AddDays(7), Cancellation);
        await Seed.SocialIdentityAsync(pending.UserId, SocialProviderKey.Github, subject, null, Cancellation);

        var resolution = await Social.ResolveLoginAsync(SocialProviderKey.Github, SocialClaimsBuilder.For(subject), Cancellation);

        Assert.That(resolution, Is.InstanceOf<SocialLoginResolution.Refused>(),
            "nothing in the product links an INVITED account; an unaccepted invitation must not open a session");
    }

    [Test]
    public async Task Should_ResolveTheLinkedAccount_When_TheAssertedEmailIsSomeoneElses()
    {
        var subject = $"goog-{Ids.NewId():N}";
        var kim = await Seed.ProvisionedAdminAsync("SIS Kim", Password, Cancellation);
        var other = await Seed.ProvisionedAdminAsync("SIS Other", Password, Cancellation);
        await Seed.SocialIdentityAsync(kim.UserId, SocialProviderKey.Google, subject, null, Cancellation);

        var resolution = await Social.ResolveLoginAsync(SocialProviderKey.Google, new SocialClaims(subject, other.Email, "Kim"), Cancellation);

        Assert.That(resolution, Is.EqualTo(new SocialLoginResolution.Resolved(kim.UserId)), "email plays no part");
    }

    [Test]
    public async Task Should_RefuseBeforeAnyRead_When_TheSubjectIsBlank()
    {
        var resolution = await Social.ResolveLoginAsync(SocialProviderKey.Github, new SocialClaims(" ", "x@test.test", "X"), Cancellation);

        Assert.That(resolution, Is.InstanceOf<SocialLoginResolution.Refused>());
    }

    [Test]
    public async Task Should_Refuse_When_ThereAreNoClaims()
    {
        var resolution = await Social.ResolveLoginAsync(SocialProviderKey.Github, null, Cancellation);

        Assert.That(resolution, Is.InstanceOf<SocialLoginResolution.Refused>());
    }

    [Test]
    public async Task Should_RecordTheSubjectAndTheTrimmedEmail_When_AnAccountLinks()
    {
        var subject = $"gl-{Ids.NewId():N}";
        var account = await Seed.ProvisionedAdminAsync("SIS Link", Password, Cancellation);

        var outcome = await Social.LinkAsync(
            account.UserId, SocialProviderKey.Gitlab, new SocialClaims(subject, "  sis-link@gitlab.test  ", "Kim"), Cancellation);

        var identity = await Federation.SocialIdentityAsync(SocialProviderKey.Gitlab, subject, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialLinkOutcome.Linked>());
            Assert.That(identity?.UserId, Is.EqualTo(account.UserId));
            Assert.That(identity?.EmailAtLink, Is.EqualTo("sis-link@gitlab.test"), "provenance, trimmed");
        });
    }

    [Test]
    public async Task Should_RefuseAndKeepTheHolder_When_TheSubjectIsAnotherAccounts()
    {
        var subject = $"gh-taken-{Ids.NewId():N}";
        var first = await Seed.ProvisionedAdminAsync("SIS Taken A", Password, Cancellation);
        var second = await Seed.ProvisionedAdminAsync("SIS Taken B", Password, Cancellation);
        await Seed.SocialIdentityAsync(first.UserId, SocialProviderKey.Github, subject, null, Cancellation);

        var outcome = await Social.LinkAsync(second.UserId, SocialProviderKey.Github, SocialClaimsBuilder.For(subject), Cancellation);

        var holder = await Federation.SocialIdentityAsync(SocialProviderKey.Github, subject, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialLinkOutcome.Refused>(), "policy, not a 500");
            Assert.That(holder?.UserId, Is.EqualTo(first.UserId));
        });
    }

    [Test]
    public async Task Should_SucceedWithOneRow_When_TheSameSubjectIsLinkedToTheSameAccountAgain()
    {
        var subject = $"gh-idem-{Ids.NewId():N}";
        var account = await Seed.ProvisionedAdminAsync("SIS Idempotent", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, subject, null, Cancellation);

        var outcome = await Social.LinkAsync(account.UserId, SocialProviderKey.Github, SocialClaimsBuilder.For(subject), Cancellation);

        var identities = await Federation.SocialIdentitiesOfAsync(account.UserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialLinkOutcome.Linked>());
            Assert.That(identities, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_Refuse_When_TheAccountLinksASecondIdentityFromTheSameProvider()
    {
        var account = await Seed.ProvisionedAdminAsync("SIS Second", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, $"gh-first-{Ids.NewId():N}", null, Cancellation);

        var outcome = await Social.LinkAsync(account.UserId, SocialProviderKey.Github, SocialClaimsBuilder.For($"gh-second-{Ids.NewId():N}"), Cancellation);

        Assert.That(outcome, Is.InstanceOf<SocialLinkOutcome.Refused>(), "one per provider: linking all three is the ceiling");
    }

    [Test]
    public async Task Should_Unlink_When_TheAccountKeepsAPassword()
    {
        var account = await Seed.ProvisionedAdminAsync("SIS Unlink", Password, Cancellation);
        await Seed.SocialIdentityAsync(account.UserId, SocialProviderKey.Github, $"gh-unlink-{Ids.NewId():N}", null, Cancellation);

        var outcome = await Social.UnlinkAsync(account.UserId, SocialProviderKey.Github, Cancellation);

        var remaining = await Federation.SocialIdentitiesOfAsync(account.UserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialUnlinkOutcome.Unlinked>());
            Assert.That(remaining, Is.Empty);
        });
    }

    [Test]
    public async Task Should_RefuseAndKeepIt_When_APasswordlessAccountUnlinksItsOnlyIdentity()
    {
        var userId = await Seed.AccountAsync($"sis-jit-{Ids.NewId():N}@example.test", "JIT Account", null, Cancellation);
        await Seed.SocialIdentityAsync(userId, SocialProviderKey.Github, $"gh-jit-{Ids.NewId():N}", null, Cancellation);

        var outcome = await Social.UnlinkAsync(userId, SocialProviderKey.Github, Cancellation);

        var kept = await Federation.SocialIdentitiesOfAsync(userId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialUnlinkOutcome.LastCredential>(), "the last-credential guard");
            Assert.That(kept, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_UnlinkOne_When_APasswordlessAccountHasASecondIdentity()
    {
        var userId = await Seed.AccountAsync($"sis-jit2-{Ids.NewId():N}@example.test", "JIT Account", null, Cancellation);
        await Seed.SocialIdentityAsync(userId, SocialProviderKey.Github, $"gh-jit2-{Ids.NewId():N}", null, Cancellation);
        await Seed.SocialIdentityAsync(userId, SocialProviderKey.Google, $"goog-jit2-{Ids.NewId():N}", null, Cancellation);

        var outcome = await Social.UnlinkAsync(userId, SocialProviderKey.Github, Cancellation);

        var remaining = await Federation.SocialIdentitiesOfAsync(userId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.InstanceOf<SocialUnlinkOutcome.Unlinked>());
            Assert.That(remaining, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_AnswerUnlinked_When_NothingWasLinked()
    {
        var account = await Seed.ProvisionedAdminAsync("SIS Noop", Password, Cancellation);

        var outcome = await Social.UnlinkAsync(account.UserId, SocialProviderKey.Gitlab, Cancellation);

        Assert.That(outcome, Is.InstanceOf<SocialUnlinkOutcome.Unlinked>(), "the end state is the same");
    }

    [Test]
    public async Task Should_ListOldestFirst_When_TheAccountHasTwoIdentities()
    {
        var account = await Seed.ProvisionedAdminAsync("SIS List", Password, Cancellation);
        await Social.LinkAsync(account.UserId, SocialProviderKey.Google, SocialClaimsBuilder.For($"goog-list-{Ids.NewId():N}"), Cancellation);
        await Social.LinkAsync(account.UserId, SocialProviderKey.Github, SocialClaimsBuilder.For($"gh-list-{Ids.NewId():N}"), Cancellation);

        var providers = await Social.IdentityProvidersOfAsync(account.UserId, Cancellation);

        Assert.That(providers, Is.EqualTo(new[] { "GOOGLE", "GITHUB" }));
    }
}
