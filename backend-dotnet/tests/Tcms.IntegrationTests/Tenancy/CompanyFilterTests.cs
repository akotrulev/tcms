using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// The application half of the <c>company_id</c> rule agrees with the database half: every entity on an
/// RLS-protected table carries the company query filter, no instance-level entity does, and the filter and
/// the policy, each deciding alone, let through the same rows.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/CompanyFilterTest.java</c>.
/// </summary>
/// <remarks>
/// The protected set is read from <c>pg_class.relrowsecurity</c>, never listed here. "The filter alone" needs a
/// session RLS does not police, so this fixture starts a second host connected as the container's superuser —
/// ground truth, the one place the suite lets anything under test past the policy, and only to show that the
/// filter, not the database, was what scoped the read.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class CompanyFilterTests : DotnetOnlyTest
{
    private TcmsAppFactory? pastThePolicy;
    private Guid acme;
    private Guid[] events = [];

    private TenancyScopes ScopesPastThePolicy => ScopesOf(pastThePolicy!);

    [OneTimeSetUp]
    public void StartAHostPastThePolicy()
    {
        pastThePolicy = new TcmsAppFactory(Postgres.SuperuserConnectionString);
        pastThePolicy.Start();
    }

    [OneTimeTearDown]
    public async Task StopTheHostPastThePolicy()
    {
        await pastThePolicy!.DisposeAsync();
    }

    [SetUp]
    public async Task SeedTwoCompaniesWithAlikeRows()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        var globex = await Seed.CompanyAsync(Cancellation);
        events = [await Seed.AuditEventAsync(acme, "acme", Cancellation), await Seed.AuditEventAsync(globex, "globex", Cancellation)];
    }

    [Test]
    public async Task Should_CarryTheCompanyFilter_When_AnEntityMapsAnRlsTable()
    {
        var rlsTables = await Probe.RowSecurityTablesAsync(Cancellation);
        var model = HostModel();

        Assert.Multiple(() =>
        {
            Assert.That(CompanyFilterAudit.OnRlsTables(model, rlsTables), Is.Not.Empty, "no entity maps an RLS table: the check below would be vacuous");
            Assert.That(CompanyFilterAudit.UnfilteredOnRlsTables(model, rlsTables), Is.Empty, "RLS would still refuse the read, but the application layer above it is missing");
        });
    }

    [Test]
    public async Task Should_NotCarryTheCompanyFilter_When_AnEntityMapsAnInstanceTable()
    {
        var rlsTables = await Probe.RowSecurityTablesAsync(Cancellation);

        var wronglyFiltered = CompanyFilterAudit.FilteredOnInstanceTables(HostModel(), rlsTables);

        Assert.That(wronglyFiltered, Is.Empty, "an instance-level table has no company_id, and sign-in reads it with no company");
    }

    [Test]
    public async Task Should_SplitIdentityAcrossTheRlsBoundary_When_TheSchemaIsMigrated()
    {
        var rlsTables = await Probe.RowSecurityTablesAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(rlsTables, Is.SupersetOf(new[] { "company_membership", "team", "team_membership", "role_assignment" }), "company-owned identity tables");
            Assert.That(rlsTables.Intersect(["app_user", "role", "permission", "role_permission", "instance_role_assignment", "company"]), Is.Empty, "instance-level tables (ERD §0.1)");
        });
    }

    [Test]
    public async Task Should_LetThroughTheSameRows_When_TheFilterAndThePolicyEachDecideAlone()
    {
        var both = await Scopes.InCompanyAsync(acme, db => AuditEventReader.MarkersAsync(db, events));
        var policyAlone = await Scopes.InCompanyAsync(acme, db => AuditEventReader.MarkersPastTheFilterAsync(db, events));
        var filterAlone = await ScopesPastThePolicy.InCompanyAsync(acme, db => AuditEventReader.MarkersAsync(db, events));
        var neither = await ScopesPastThePolicy.InCompanyAsync(acme, db => AuditEventReader.MarkersPastTheFilterAsync(db, events));

        Assert.Multiple(() =>
        {
            Assert.That(both, Is.EqualTo(new[] { "acme" }), "filter and policy together");
            Assert.That(policyAlone, Is.EqualTo(new[] { "acme" }), "the policy alone");
            Assert.That(filterAlone, Is.EqualTo(new[] { "acme" }), "the filter alone");
            Assert.That(neither, Is.EqualTo(new[] { "acme", "globex" }), "neither: proves the superuser host is past the policy");
        });
    }

    [Test]
    public async Task Should_LetThroughNothing_When_TheFilterAndThePolicyEachDecideAloneForTheInstance()
    {
        var policyAlone = await Scopes.InInstanceAsync(db => AuditEventReader.MarkersPastTheFilterAsync(db, events));
        var filterAlone = await ScopesPastThePolicy.InInstanceAsync(db => AuditEventReader.MarkersAsync(db, events));

        Assert.Multiple(() =>
        {
            Assert.That(policyAlone, Is.Empty, "the policy alone, with app.current_company = ''");
            Assert.That(filterAlone, Is.Empty, "the filter alone, comparing with no company");
        });
    }

    private Microsoft.EntityFrameworkCore.Metadata.IModel HostModel()
    {
        using var scope = App.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
    }
}
