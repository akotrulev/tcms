using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// Two companies cannot see or write each other's rows — through <c>tcms_app</c>, the company filter and RLS.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/RlsIsolationTest.java</c>.
/// </summary>
/// <remarks>
/// The rows are deliberately alike: the same action, target type and shape in both companies, differing only
/// in a marker, so a leak shows as the wrong marker rather than as a row a test happened not to query.
/// The Java <c>CompanyContext.require()</c> case is <see cref="RepositoryTransactionTests"/>' loud failure;
/// its nested-scope case is the .NET scope's: an inner scope never changes the outer one.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class RlsIsolationTests : DotnetOnlyTest
{
    private Guid acme;
    private Guid globex;
    private Guid globexEvent;
    private Guid[] events = [];

    [SetUp]
    public async Task SeedTwoCompaniesWithAlikeRows()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        globex = await Seed.CompanyAsync(Cancellation);
        var acmeEvent = await Seed.AuditEventAsync(acme, "acme", Cancellation);
        globexEvent = await Seed.AuditEventAsync(globex, "globex", Cancellation);
        events = [acmeEvent, globexEvent];
    }

    [Test]
    public async Task Should_SeeNoRows_When_AnAppSessionHasNeverHadACompany()
    {
        await using var connection = await Connections.OpenAppAsync(Cancellation);

        var visible = await TenancyProbe.CountAuditEventsAsync(connection, events, Cancellation);
        var present = await Probe.CountAuditEventsAsSuperuserAsync(events, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(present, Is.EqualTo(2), "both seeded rows exist");
            Assert.That(visible, Is.Zero, "a session with no company must see nothing, not everything");
        });
    }

    [Test]
    public async Task Should_SeeNoRows_When_ARecycledAppSessionHadACompanyBefore()
    {
        await using var connection = await Connections.OpenAppRecycledAfterCompanyAsync(acme, Cancellation);

        var visible = await TenancyProbe.CountAuditEventsAsync(connection, events, Cancellation);

        Assert.That(visible, Is.Zero, "'' is the recycled spelling of no company: zero rows, not an error");
    }

    [Test]
    public async Task Should_SeeOnlyItsOwnRow_When_EachCompanyReadsThroughTheHost()
    {
        var acmeSees = await Scopes.InCompanyAsync(acme, db => AuditEventReader.MarkersAsync(db, events));
        var globexSees = await Scopes.InCompanyAsync(globex, db => AuditEventReader.MarkersAsync(db, events));

        Assert.Multiple(() =>
        {
            Assert.That(acmeSees, Is.EqualTo(new[] { "acme" }), $"company {acme}");
            Assert.That(globexSees, Is.EqualTo(new[] { "globex" }), $"company {globex}");
        });
    }

    [Test]
    public async Task Should_FindNothing_When_ACompanyAsksForAnotherCompanysRowById()
    {
        var found = await Scopes.InCompanyAsync(acme, db => db.Set<AuditEvent>().FindAsync(globexEvent).AsTask());

        Assert.That(found, Is.Null, $"company {acme} resolved company {globex}'s event {globexEvent}");
    }

    [Test]
    public async Task Should_ReadTheInstanceGrant_When_TheAppSessionHasNoCompany()
    {
        var grant = await Seed.InstanceGrantAsync(Cancellation);
        await using var connection = await Connections.OpenAppAsync(Cancellation);

        var visible = await TenancyProbe.CountInstanceGrantsAsync(connection, grant, Cancellation);

        Assert.That(visible, Is.EqualTo(1), "SYSTEM grants are read at sign-in, before any company exists");
    }

    [Test]
    public async Task Should_RefuseTheWrite_When_ACompanyWritesARowIntoAnother()
    {
        var planted = Ids.NewId();

        var refusal = Assert.ThrowsAsync<PostgresException>(() => Scopes.InCompanyAsync(acme, db => db.Database.ExecuteSqlAsync(
            $"INSERT INTO audit_event (id, company_id, action, target_type, target_ids) VALUES ({planted}, {globex}, 'q1.planted', 'COMPANY', '{{}}')")));

        var landed = await Probe.CountAuditEventsAsSuperuserAsync([planted], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(refusal.SqlState, Is.EqualTo(PostgresErrorCodes.InsufficientPrivilege), refusal.MessageText);
            Assert.That(landed, Is.Zero, "nothing landed in the target company");
        });
    }

    [Test]
    public async Task Should_KeepTheOuterCompany_When_AnInnerScopeActsForAnother()
    {
        var (inner, outer) = await Scopes.InCompanyAsync(acme, async outerDb =>
        {
            var innerSees = await Scopes.InCompanyAsync(globex, innerDb => AuditEventReader.MarkersAsync(innerDb, events));
            return (innerSees, await AuditEventReader.MarkersAsync(outerDb, events));
        });

        Assert.Multiple(() =>
        {
            Assert.That(inner, Is.EqualTo(new[] { "globex" }), "the inner scope");
            Assert.That(outer, Is.EqualTo(new[] { "acme" }), "the outer scope, after the inner one closed");
        });
    }
}
