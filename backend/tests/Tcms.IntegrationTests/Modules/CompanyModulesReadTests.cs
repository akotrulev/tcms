using System.Net;
using System.Security.Cryptography;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Modules;

/// <summary><c>GET /me/permissions</c> serves the open company's switches (plan 050 B1).</summary>
[TestFixture]
public sealed class CompanyModulesReadTests : ApiTest
{
    private Guid project;
    private string session = string.Empty;

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        // Seeded companies have all four on: this one keeps Time and Staffing, so the other company's row cannot pass for it.
        var company = await Seed.CompanyAsync(Cancellation);
        await Seed.CompanyAsync(Cancellation);
        await using (var sql = await SqlSession.SuperuserAsync(new DbConnectionFactory(Suite.Postgres), Cancellation))
        {
            await sql.ExecuteAsync(
                "UPDATE company SET billing_enabled = false, clients_enabled = false WHERE id = @id",
                Cancellation,
                ("id", company));
        }

        project = await Seed.ProjectAsync(company, "MOD", Cancellation);
        var user = await Seed.ActiveMemberAsync(company, "modules-reader", "M. Reader", Cancellation);
        session = await IssuedSessionAsync(user, company);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Should_ServeTheOpenCompanysSwitches_When_AProjectIsNamedOrNot(bool named)
    {
        var read = await Api.Me(session).PermissionsAsync(named ? project : null, HttpStatusCode.OK, Cancellation);

        AssertSwitches(read, time: true, staffing: true, clients: false, billing: false);
    }

    [Test]
    public async Task Should_ServeAllOff_When_NoCompanyIsOpen()
    {
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var email = await Seed.SignInUserAsync(password, Cancellation);
        var signedIn = await Api.Auth.LoginAsync(
            new LoginRequestDto { Email = email, Password = password }, HttpStatusCode.OK, Cancellation);

        var read = await Api.Me(signedIn.Token).PermissionsAsync(null, HttpStatusCode.OK, Cancellation);

        AssertSwitches(read, time: false, staffing: false, clients: false, billing: false);
    }

    private static void AssertSwitches(EffectivePermissionsDto read, bool time, bool staffing, bool clients, bool billing)
    {
        CompanyModules modules = read.Modules ?? throw new AssertionException("The answer has no 'modules'.");
        Assert.Multiple(() =>
        {
            Assert.That(modules.Time, Is.EqualTo(time), "time");
            Assert.That(modules.Staffing, Is.EqualTo(staffing), "staffing");
            Assert.That(modules.Clients, Is.EqualTo(clients), "clients");
            Assert.That(modules.Billing, Is.EqualTo(billing), "billing");
        });
    }
}
