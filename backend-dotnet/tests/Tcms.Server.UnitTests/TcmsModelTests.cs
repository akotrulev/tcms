using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server.UnitTests;

/// <summary>
/// The composition root registers every module's mappings with the one <see cref="TcmsDbContext"/>
/// (plan 025 D6): the model the host builds holds the foundation's tables, filtered by company exactly
/// where the table has a NOT NULL <c>company_id</c>. Builds the model only; nothing connects.
/// </summary>
[TestFixture]
public sealed class TcmsModelTests
{
    private const string NeverOpened = "--ConnectionStrings:App=Host=never.invalid;Database=tcms;Username=tcms_app";

    [Test]
    public async Task Should_MapTheFoundationTables_When_TheHostBuildsTheModel()
    {
        await using var app = await TcmsApp.BuildAsync([NeverOpened], CancellationToken.None);
        await using var scope = app.Services.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "company", "audit_event", "instance_audit_event", "outbox", "attachment" }));
    }

    [Test]
    public async Task Should_FilterByCompanyExactlyTheCompanyOwnedTables_When_TheHostBuildsTheModel()
    {
        await using var app = await TcmsApp.BuildAsync([NeverOpened], CancellationToken.None);
        await using var scope = app.Services.CreateAsyncScope();

        var filtered = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.GetDeclaredQueryFilters().Any(filter => filter.Key == TcmsDbContext.CompanyFilterName))
            .Select(entity => entity.GetTableName());

        Assert.That(filtered, Is.EquivalentTo(new[] { "audit_event", "outbox", "attachment" }));
    }
}
