using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Provisioning;

namespace Tcms.IntegrationTests.Modules;

/// <summary><c>provision-company</c> gives a new company no module (plan 050 B1, AC2): there is no flag for it.</summary>
[TestFixture]
public sealed class CompanyModulesProvisioningTests : OperatorVerbTest
{
    [Test]
    public async Task Should_LeaveAllFourOff_When_TheCompanyIsNew()
    {
        var provisioned = await Verbs.ProvisionedAsync(CompanyDraft.For("mod-new", Ids), Cancellation);

        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        var switches = await session.SingleAsync<string>(
            "SELECT concat_ws(',', time_enabled, staffing_enabled, clients_enabled, billing_enabled) FROM company WHERE id = @id",
            Cancellation,
            ("id", provisioned.CompanyId));
        Assert.That(switches, Is.EqualTo("f,f,f,f"));
    }
}
