using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.Server;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// AC2: a company made by <c>provision-company</c> reads all four off, and one that existed before the modules'
/// migration has all four on. A database of its own, for the reason <c>OperatorVerbTest</c> gives.
/// </summary>
[TestFixture]
[OwnDatabase]
public sealed class ModulesProvisioningTests : ModulesTest
{
    private OperatorVerbRunner? runner;

    [OneTimeSetUp]
    public void StartTheRunner() => runner = new OperatorVerbRunner(Suite.Postgres);

    [OneTimeTearDown]
    public void DisposeTheRunner() => runner?.Dispose();

    [Test]
    [Category("AC2")]
    [Category("TP-016")]
    public async Task Should_SwitchByWhenTheCompanyWasMade_When_ItIsProvisionedOrUpgraded()
    {
        var provisioned = await new OperatorVerbFlow(runner!).ProvisionedAsync(CompanyDraft.For("mod-new", Ids), Cancellation);
        await using var upgraded = await Suite.Postgres.CreateScratchDatabaseAsync($"tcms_q050_{Ids.NewId():N}", Cancellation);
        upgraded.MigrateTo(ModulesMigration.Version() - 1, Cancellation);
        await using var sql = await SqlSession.SuperuserAsync(upgraded, Cancellation);
        await sql.ExecuteAsync(
            "INSERT INTO company (id, slug, display_name) VALUES (@id, 'old-co', 'Old Co')", Cancellation, ("id", Ids.NewId()));

        upgraded.MigrateToLatest(Cancellation);
        var session = await Seeder.InstanceAdminSessionAsync(provisioned.CompanyId, Cancellation);
        var read = await Api.Me(session).PermissionsAsync(null, HttpStatusCode.OK, Cancellation);

        var old = await sql.SingleAsync<string>(
            "SELECT concat_ws(',', time_enabled, staffing_enabled, clients_enabled, billing_enabled) FROM company WHERE slug = 'old-co'",
            Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(read.Modules, Is.EqualTo(ModulesExpected.AllOff), "the provisioned company");
            Assert.That(old, Is.EqualTo("t,t,t,t"), "the company from before the upgrade");
        });
    }
}
