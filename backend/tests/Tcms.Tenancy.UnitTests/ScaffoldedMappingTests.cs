using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

/// <summary>
/// The rules tools/Tcms.Scaffold's templates apply (plan 025 D16), read back from the model built over the
/// scaffolded tenancy tables. Whether the columns match the database is Q2's <c>SchemaModelTests</c>.
/// </summary>
[TestFixture]
public sealed class ScaffoldedMappingTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");

    [TestCase(typeof(Company), "company")]
    [TestCase(typeof(AuditEvent), "audit_event")]
    [TestCase(typeof(InstanceAuditEvent), "instance_audit_event")]
    [TestCase(typeof(OutboxEntry), "outbox")]
    public async Task Should_MapTheEntityToItsTable_When_TenancyIsRegistered(Type entity, string table)
    {
        await using var provider = TenancyServices.Build(withProbeModule: false);
        await using var scope = provider.CreateAsyncScope();

        var mapped = Model(scope).FindEntityType(entity);

        Assert.That(mapped?.GetTableName(), Is.EqualTo(table));
    }

    [TestCase(typeof(Company), false)]
    [TestCase(typeof(InstanceAuditEvent), false)]
    [TestCase(typeof(AuditEvent), true)]
    [TestCase(typeof(OutboxEntry), true)]
    public async Task Should_FilterByCompany_When_TheTableHasANotNullCompanyId(Type entity, bool companyOwned)
    {
        await using var provider = TenancyServices.Build(withProbeModule: false);
        await using var scope = provider.CreateAsyncScope();

        var filters = Model(scope).FindEntityType(entity)?.GetDeclaredQueryFilters().Select(filter => filter.Key);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.EqualTo(companyOwned));
            Assert.That(filters, companyOwned ? Is.EqualTo(new[] { TcmsDbContext.CompanyFilterName }) : Is.Empty);
        });
    }

    [Test]
    public async Task Should_MakeLockVersionTheConcurrencyToken_When_TheTableHasOne()
    {
        await using var provider = TenancyServices.Build(withProbeModule: false);
        await using var scope = provider.CreateAsyncScope();

        var lockVersion = Model(scope).FindEntityType(typeof(Company))?.FindProperty(nameof(Company.LockVersion));

        Assert.That(lockVersion?.IsConcurrencyToken, Is.True);
    }

    [Test]
    public async Task Should_MapAReadOnlyListToAPostgresArray_When_TheColumnIsAnArray()
    {
        await using var provider = TenancyServices.Build(withProbeModule: false);
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);
        var db = scope.ServiceProvider.GetRequiredService<TcmsDbContext>();

        var column = db.Model.FindEntityType(typeof(AuditEvent))?.FindProperty(nameof(AuditEvent.TargetIds))?.GetColumnType();
        var sql = db.Set<AuditEvent>().Where(e => e.TargetIds.Contains(Acme)).Select(e => e.TargetIds).ToQueryString();

        Assert.Multiple(() =>
        {
            Assert.That(column, Is.EqualTo("uuid[]"));
            Assert.That(sql, Does.Contain("a.target_ids"));
        });
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
