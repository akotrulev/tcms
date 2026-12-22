using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>AC1, AC4 and AC5: who may change the switches, which sets are stored, and what the audit trail says.</summary>
[TestFixture]
public sealed class ModulesSwitchTests : ModulesTest
{
    [Test]
    [Category("AC1")]
    [Category("TP-015")]
    public async Task Should_StoreOnlyAHoldersChange_When_CompanySettingsGatesTheSwitches()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var project = await Seed.ProjectAsync(company, "MOD", Cancellation);
        var manager = await Seeder.MemberAsync(company, project, RoleIds.Manager, Cancellation);
        var managerSession = await Seeder.SessionAsync(manager, company);
        var adminSession = await Seeder.SessionAsync(admin, company);

        var refused = await Modules(managerSession).SetRawAsync(ModulesExpected.AllOff, Cancellation);
        var anonymous = await Modules(string.Empty).SetRawAsync(ModulesExpected.AllOff, Cancellation);
        var untouched = await Stored.SwitchesAsync(company, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        var problem = ApiClient.Deserialize<Problem>(refused);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Permission, Is.EqualTo("company:settings"));
            Assert.That(anonymous.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), anonymous.Content);
            Assert.That(untouched, Is.EqualTo("t,t,t,t"));
        });

        var wanted = ModulesExpected.Switches(time: false, staffing: true, clients: true, billing: false);
        var saved = await Modules(adminSession).SetAsync(wanted, Cancellation);

        var read = await Api.Me(adminSession).PermissionsAsync(null, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(saved, Is.EqualTo(wanted), "the answer");
            Assert.That(read.Modules, Is.EqualTo(wanted), "the next read");
        });
    }

    [TestCase(false, false, false, true)]
    [TestCase(false, false, true, true)]
    [TestCase(false, true, false, true)]
    [TestCase(false, true, true, true)]
    [TestCase(true, false, false, true)]
    [TestCase(true, true, false, true)]
    [Category("AC4")]
    [Category("TP-017")]
    public async Task Should_RefuseBillingWithoutTimeAndClients_When_TheSwitchesAreSaved(
        bool time, bool staffing, bool clients, bool billing)
    {
        var company = await Seed.BareCompanyAsync($"mod-rule-{Ids.NewId():N}", Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var session = await Seeder.SessionAsync(admin, company);
        await Modules(session).SetAsync(ModulesExpected.Switches(time: false, staffing: true, clients: false, billing: false), Cancellation);

        var refused = await Modules(session).SetRawAsync(ModulesExpected.Switches(time, staffing, clients, billing), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        var errors = ApiClient.FieldErrors(refused, "billing");
        var stored = await Stored.SwitchesAsync(company, Cancellation);
        var changes = await Stored.ModuleChangesAsync(company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.EqualTo(new[] { ModulesExpected.BillingRule }));
            Assert.That(stored, Is.EqualTo("f,t,f,f"));
            Assert.That(changes, Is.EqualTo(1), "only the arranging save is audited");
        });

        var allOn = await Modules(session).SetAsync(ModulesExpected.AllOn, Cancellation);

        Assert.That(allOn, Is.EqualTo(ModulesExpected.AllOn));
    }

    [Test]
    [Category("AC5")]
    [Category("TP-018")]
    public async Task Should_AuditEachChangeWithWhoWhenBeforeAndAfter_When_SwitchesAreSaved()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var admin = await Seeder.AdminAsync(company, Cancellation);
        var session = await Seeder.SessionAsync(admin, company);
        var operatorId = await Seeder.InstanceAdminAsync(Cancellation);
        var operatorSession = await Seeder.SessionAsync(operatorId, company);
        var timeOff = ModulesExpected.Switches(time: false, staffing: true, clients: true, billing: false);
        var timeBack = ModulesExpected.Switches(time: true, staffing: true, clients: true, billing: false);

        await Modules(session).SetAsync(timeOff, Cancellation);
        await Modules(operatorSession).SetAsync(timeBack, Cancellation);
        var unchanged = await Modules(session).SetAsync(timeBack, Cancellation);

        var trail = await Audit(session).CompanyTrailAsync(new AuditTrailQuery(Action: "company.modules_changed"), Cancellation);
        Assert.That(trail.Items.Select(item => item.ActorUserId), Is.EquivalentTo(new Guid?[] { admin, operatorId }), "one event per change");
        var first = trail.Items.Single(item => item.ActorUserId == admin);
        var second = trail.Items.Single(item => item.ActorUserId == operatorId);
        Assert.Multiple(() =>
        {
            Assert.That(unchanged, Is.EqualTo(timeBack));
            Assert.That(first.OccurredAt, Is.EqualTo(TargetNow), "when");
            Assert.That(second.OccurredAt, Is.EqualTo(TargetNow), "when");
            Assert.That(ModulesChange.Of(first).Before, Is.EqualTo(ModulesExpected.AllOn), "first before");
            Assert.That(ModulesChange.Of(first).After, Is.EqualTo(timeOff), "first after");
            Assert.That(ModulesChange.Of(second).Before, Is.EqualTo(timeOff), "second before");
            Assert.That(ModulesChange.Of(second).After, Is.EqualTo(timeBack), "second after");
        });
    }
}
