using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// <c>grant-instance-admin</c> — the operator tier's only writer, driven through the verb. Ported from the Java
/// <c>GrantInstanceAdminServiceTest</c> (<c>backend/src/test/java/com/tcms/provisioning/</c>); the outcomes it read
/// from the result record are the command's report and exit code (<c>GrantInstanceAdminCommand</c>).
/// </summary>
/// <remarks>
/// The load-bearing case is the reach: the grant must confer permissions in a company the account is not a member of.
/// A row that writes cleanly but leaves the SYSTEM term dark passes every other test here and delivers nothing. Not
/// ported: <c>recordsTheActor</c> — the command always passes no actor, so the verb cannot reach that argument; it is
/// B9's service-level unit test (plan 026 D21).
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class GrantInstanceAdminVerbTests : OperatorVerbTest
{
    private const string Password = "correct-horse-battery";

    [Test]
    public async Task Should_WriteOneUnattributedSystemGrant_When_TheAccountWasJustProvisioned()
    {
        var draft = CompanyDraft.For("gia-basic", Ids);
        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);

        var run = await Verbs.GrantInstanceAdminAsync(draft.AdminEmail, Cancellation);

        var held = await Rows.InstanceGrantsOfAsync(provisioned.AdminUserId, Cancellation);
        Assert.That(run.ExitCode, Is.EqualTo(0), run.ToString());
        Assert.Multiple(() =>
        {
            Assert.That(new VerbOutput(run).UserId, Is.EqualTo(provisioned.AdminUserId));
            Assert.That(run.Stdout, Does.Contain($"{draft.AdminEmail} is now an Instance Admin"));
            Assert.That(held.Select(grant => grant.RoleId), Is.EqualTo(new[] { RoleIds.InstanceAdmin }));
            Assert.That(held.Select(grant => grant.GrantedBy), Is.EqualTo(new Guid?[] { null }),
                "the bootstrapped first operator has nobody to attribute the grant to");
        });
    }

    [Test]
    public async Task Should_GrantAndSayItIsInertUntilAccepted_When_TheAccountHasNotAccepted()
    {
        var draft = CompanyDraft.For("gia-invited", Ids);
        await Verbs.ProvisionedAsync(draft, Cancellation);

        var run = await Verbs.GrantInstanceAdminAsync(draft.AdminEmail, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(0),
                $"provision-company leaves its admin INVITED; refusing that would leave no way to the first operator:{Environment.NewLine}{run}");
            Assert.That(run.Stdout, Does.Contain("NOTE: this account has not accepted its invitation yet"));
        });
    }

    [Test]
    public async Task Should_ReportAlreadyHeldAndWriteNoSecondRow_When_RunAgain()
    {
        var draft = CompanyDraft.For("gia-again", Ids);
        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);
        await Verbs.GrantInstanceAdminAsync(draft.AdminEmail, Cancellation);

        var second = await Verbs.GrantInstanceAdminAsync(draft.AdminEmail, Cancellation);

        var held = await Rows.InstanceGrantsOfAsync(provisioned.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.ExitCode, Is.EqualTo(0), $"declarative: the state asked for holds:{Environment.NewLine}{second}");
            Assert.That(second.Stdout, Does.Contain($"{draft.AdminEmail} already holds Instance Admin"));
            Assert.That(held, Has.Count.EqualTo(1), "a sentence for the operator, never a constraint violation");
        });
    }

    [Test]
    public async Task Should_GrantNothing_When_NoAccountHasTheAddress()
    {
        var email = $"nobody-{Ids.NewId():N}@gia-unknown.test";

        var run = await Verbs.GrantInstanceAdminAsync(email, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(run.Stdout, Does.Contain($"No account on this instance has the address '{email}'. Nothing was granted."));
        });
    }

    [Test]
    public async Task Should_RefuseAndWriteNoGrant_When_TheAccountIsDeactivated()
    {
        var draft = CompanyDraft.For("gia-deact", Ids);
        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);
        await Seed.DeactivateAsync(provisioned.AdminUserId, Cancellation);

        var run = await Verbs.GrantInstanceAdminAsync(draft.AdminEmail, Cancellation);

        var held = await Rows.InstanceGrantsOfAsync(provisioned.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(1), run.ToString());
            Assert.That(run.Stdout, Does.Contain($"{draft.AdminEmail} is DEACTIVATED. Nothing was granted."));
            Assert.That(held, Is.Empty, "inert today and live the moment anyone reactivated them, so it must not exist");
        });
    }

    [Test]
    public async Task Should_ReachACompanyTheAccountIsNotAMemberOf_When_GrantedToAnActiveAccount()
    {
        var homeDraft = CompanyDraft.For("gia-reach-home", Ids);
        var home = await Verbs.ProvisionedAsync(homeDraft, Cancellation);
        var other = await Verbs.ProvisionedAsync(CompanyDraft.For("gia-reach-other", Ids), Cancellation);
        await Seed.ActivateAccountAsync(home.AdminUserId, Password, Cancellation);

        var run = await Verbs.GrantInstanceAdminAsync(homeDraft.AdminEmail, Cancellation);

        Assert.That(run.ExitCode, Is.EqualTo(0), run.ToString());
        var inTheOtherCompany = await new IdentityFlow(App).EvaluateCompanyWideAsync(other.CompanyId, home.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(inTheOtherCompany.IsEmpty, Is.False,
                "no membership and no project grant there: only the SYSTEM term can answer");
            Assert.That(inTheOtherCompany.HasAll("company:settings", "company:members"), Is.True);
        });
    }

    [Test]
    public async Task Should_PrintUsage_When_TheAddressIsMissing()
    {
        var run = await Verbs.GrantInstanceAdminWithAsync([], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2), run.ToString());
            Assert.That(run.Stdout, Does.Contain("Missing required argument --email"), run.ToString());
            Assert.That(run.Stdout, Does.Contain("Usage:"));
        });
    }
}
