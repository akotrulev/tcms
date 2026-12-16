using Npgsql;
using Tcms.IntegrationTests.Harness;
using Tcms.Server;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// The deployment's privilege split, asserted rather than trusted: a non-superuser <c>tcms_owner</c> that
/// migrated and owns everything but is still policed, and a <c>tcms_app</c> that owns nothing and cannot
/// rewrite the isolation layer that constrains it.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/PrivilegeSplitTest.java</c>.
/// </summary>
/// <remarks>
/// The Java asserted Flyway's <c>installed_by</c>; DbUp's journal records no installer, so the .NET form is
/// that the journal table — which the migrator creates — belongs to the owner and holds every script.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class PrivilegeSplitTests : DotnetOnlyTest
{
    private Guid company;
    private Guid companyEvent;

    [SetUp]
    public async Task SeedOneCompanyOwnedRow()
    {
        company = await Seed.CompanyAsync(Cancellation);
        companyEvent = await Seed.AuditEventAsync(company, "split", Cancellation);
    }

    [TestCase(PostgresFixture.OwnerRole)]
    [TestCase(PostgresFixture.AppRole)]
    public async Task Should_BeNeitherSuperuserNorBypassRls_When_ARoleOfTheSplitIsInspected(string role)
    {
        var attributes = await Probe.RoleAttributesAsync(role, Cancellation);

        Assert.That(attributes, Is.EqualTo(new RoleAttributes(IsSuperuser: false, BypassesRls: false)), role);
    }

    [Test]
    public async Task Should_SeeNoRows_When_TheOwnerHasNoCompany()
    {
        await using var owner = await Connections.OpenOwnerAsync(Cancellation);

        var visible = await TenancyProbe.CountAuditEventsAsync(owner, [companyEvent], Cancellation);
        var present = await Probe.CountAuditEventsAsSuperuserAsync([companyEvent], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(present, Is.EqualTo(1), "the row exists");
            Assert.That(visible, Is.Zero, "FORCE ROW LEVEL SECURITY covers the table's owner");
        });
    }

    [Test]
    public async Task Should_SeeItsCompanyAndNoOther_When_TheOwnerHasACompanySet()
    {
        await using var inCompany = await Connections.OpenOwnerInCompanyAsync(company, Cancellation);
        await using var inAnother = await Connections.OpenOwnerInCompanyAsync(Ids.NewId(), Cancellation);

        var ownCompanySees = await TenancyProbe.CountAuditEventsAsync(inCompany, [companyEvent], Cancellation);
        var anotherCompanySees = await TenancyProbe.CountAuditEventsAsync(inAnother, [companyEvent], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ownCompanySees, Is.EqualTo(1), "policed, not denied: the owner sees its company");
            Assert.That(anotherCompanySees, Is.Zero, "and nothing from another company's context");
        });
    }

    [Test]
    public async Task Should_BelongToTheOwnerAndHoldEveryScript_When_TheMigratorHasRun()
    {
        var scripts = Directory.GetFiles(MigrateVerb.ScriptsDirectory, "V*.sql").Length;

        var journal = await Probe.JournalAsync(Cancellation);

        Assert.That(journal, Is.EqualTo(new JournalState(PostgresFixture.OwnerRole, scripts)));
    }

    [Test]
    public async Task Should_OwnEveryRelation_When_TheOwnerIsTheMigrator()
    {
        var notTheOwners = await Probe.RelationsNotOwnedByAsync(PostgresFixture.OwnerRole, Cancellation);
        var theAppsOwn = await Probe.RelationsOwnedByAsync(PostgresFixture.AppRole, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(notTheOwners, Is.Empty, "every relation in public belongs to the migration owner");
            Assert.That(theAppsOwn, Is.Empty, "the app owns nothing: ownership carries DROP and ALTER POLICY");
        });
    }

    [TestCase("ALTER TABLE audit_event DISABLE ROW LEVEL SECURITY")]
    [TestCase("ALTER TABLE audit_event NO FORCE ROW LEVEL SECURITY")]
    [TestCase("ALTER POLICY company_isolation ON audit_event USING (true)")]
    [TestCase("DROP POLICY company_isolation ON audit_event")]
    [TestCase("TRUNCATE audit_event")]
    [TestCase("SET ROLE tcms_owner")]
    [TestCase("SET ROLE postgres")]
    public async Task Should_RefuseTheAppRole_When_ItTriesToLeaveItsPolicies(string sql)
    {
        await using var app = await Connections.OpenAppAsync(Cancellation);

        var refusal = Assert.ThrowsAsync<PostgresException>(() => SqlStatement.RunAsync(app, sql, Cancellation));

        Assert.That(refusal.SqlState, Is.EqualTo(PostgresErrorCodes.InsufficientPrivilege), $"{sql}: {refusal.MessageText}");
    }
}
