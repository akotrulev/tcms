using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// The one cross-company lookup — which companies an account may sign in to — and what keeps it narrow: only
/// ACTIVE memberships, every company of someone who works for two clients, and the caller's company context left as
/// it was. Ported from <c>backend/src/test/java/com/tcms/identity/CompaniesForUserTest.java</c>.
/// </summary>
/// <remarks>
/// The lookup runs as <c>tcms_app</c>, as production does: the host connects as nothing else, so the Java's honest
/// limit (a superuser harness) does not apply. Drives <see cref="Tcms.Identity.ICompanyMembershipRepository"/>, which
/// B2 implements; until then every test is red on its <see cref="NotImplementedException"/>.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class CompaniesForUserTests : DotnetOnlyTest
{
    private const string Password = "correct-horse-battery";

    private IdentityFlow Flow => new(App);

    [Test]
    public async Task Should_FindTheCompany_When_AnActivatedMemberIsAsked()
    {
        var admin = await Seed.ProvisionedAdminAsync("CFU Admin", Password, Cancellation);

        var companies = await Flow.CompanyIdsForUserAsync(admin.UserId, Cancellation);

        Assert.That(companies, Does.Contain(admin.CompanyId),
            "empty is a session with no company: an administrator signed in to an application that can do nothing");
    }

    [Test]
    public async Task Should_NotSeeTheCompany_When_TheMembershipWasNeverAccepted()
    {
        var pending = await Seed.PendingAdminAsync("Not Yet", SecretMint.Invitation(), App.Time.GetUtcNow().AddDays(7), Cancellation);

        var companies = await Flow.CompanyIdsForUserAsync(pending.UserId, Cancellation);

        Assert.That(companies, Does.Not.Contain(pending.CompanyId),
            "an unaccepted invitation must not open a session on a client's data");
    }

    [Test]
    public async Task Should_FindBothCompanies_When_TheAccountWorksForTwoClients()
    {
        var first = await Seed.ProvisionedAdminAsync("CFU Admin", Password, Cancellation);
        var second = await Seed.CompanyAsync(Cancellation);
        await Seed.MembershipAsync(second, first.UserId, "CFU Admin", MembershipState.Active, Cancellation);

        var companies = await Flow.CompanyIdsForUserAsync(first.UserId, Cancellation);

        Assert.That(companies, Is.SupersetOf(new[] { first.CompanyId, second }));
    }

    [Test]
    public async Task Should_LeaveTheCallersCompanyContextAsItFoundIt_When_TheLookupWalksEveryCompany()
    {
        var admin = await Seed.ProvisionedAdminAsync("CFU Admin", Password, Cancellation);
        var other = await Seed.ProvisionedAdminAsync("CFU Other", Password, Cancellation);

        var guc = await Flow.CompanyGucAfterLookupAsync(other.CompanyId, admin.UserId, Cancellation);

        Assert.That(guc, Is.EqualTo(other.CompanyId.ToString("D")),
            "the lookup sets app.current_company per candidate; left on the last one it is a silently repointed tenancy");
    }
}
