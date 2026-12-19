using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Billing.UnitTests;

/// <summary><c>AddTcmsBilling()</c> adds the seven <c>billing</c> tables of plan 032 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class BillingRegistrationTests
{
    [Test]
    public async Task Should_MapTheBillingTables_When_TheModuleIsRegistered()
    {
        await using var provider = BillingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(BillingServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "rate_card", "rate_card_entry", "budget", "expense", "invoice", "invoice_line", "invoice_line_entry" }));
    }
}
