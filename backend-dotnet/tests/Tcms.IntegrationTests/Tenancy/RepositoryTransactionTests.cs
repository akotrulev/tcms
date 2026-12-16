using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// The Java trap, closed: reading your own rows needs no transaction, and a query from a scope with no
/// company throws instead of silently reading nothing.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/RepositoryTransactionTest.java</c>.
/// </summary>
/// <remarks>
/// In the Java the company was set per transaction, so a repository method outside one ran with no company and
/// every RLS read answered zero rows. Here the interceptor sets it on every connection open (plan 025 §5, D7).
/// The Java's computed guard — every repository interface is transactional — becomes: the host's one context
/// carries the interceptor, so no module's query can open a connection without it.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class RepositoryTransactionTests : DotnetOnlyTest
{
    private Guid acme;
    private Guid[] events = [];

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        var globex = await Seed.CompanyAsync(Cancellation);
        events = [await Seed.AuditEventAsync(acme, "acme", Cancellation), await Seed.AuditEventAsync(globex, "globex", Cancellation)];
    }

    [Test]
    public async Task Should_ReadItsOwnRows_When_NoTransactionIsOpen()
    {
        var (sees, transaction) = await Scopes.InCompanyAsync(acme, async db =>
            (await AuditEventReader.MarkersAsync(db, events), db.Database.CurrentTransaction));

        Assert.Multiple(() =>
        {
            Assert.That(transaction, Is.Null, "the read ran outside any transaction");
            Assert.That(sees, Is.EqualTo(new[] { "acme" }), $"company {acme}");
        });
    }

    [Test]
    public async Task Should_ReadItsOwnRows_When_ATransactionIsOpen()
    {
        var sees = await Scopes.InCompanyAsync(acme, async db =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            return await AuditEventReader.MarkersAsync(db, events);
        });

        Assert.That(sees, Is.EqualTo(new[] { "acme" }), $"company {acme}");
    }

    [Test]
    public void Should_Throw_When_AScopeWithNoCompanyQueries()
    {
        Assert.ThrowsAsync<CompanyContextMissingException>(() => Scopes.UnsetAsync(db => AuditEventReader.MarkersAsync(db, events)));
    }

    [Test]
    public void Should_Throw_When_AScopeWithNoCompanyRunsRawSql()
    {
        Assert.ThrowsAsync<CompanyContextMissingException>(() => Scopes.UnsetAsync(db => db.Database.ExecuteSqlRawAsync("SELECT 1")));
    }

    [Test]
    public async Task Should_ReadZeroRows_When_TheInstanceScopeQueriesCompanyOwnedRows()
    {
        var sees = await Scopes.InInstanceAsync(db => AuditEventReader.MarkersAsync(db, events));

        Assert.That(sees, Is.Empty, "the instance scope reads no company's rows: fail closed, on purpose");
    }

    [Test]
    public async Task Should_CarryTheCompanyInterceptor_When_TheHostBuildsTheContext()
    {
        var interceptors = await Scopes.InInstanceAsync(db => Task.FromResult(
            db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.Interceptors?.ToList()));

        Assert.That(interceptors, Has.Exactly(1).TypeOf<CompanyConnectionInterceptor>());
    }
}
