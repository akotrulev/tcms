using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Time.UnitTests;

/// <summary><c>AddTcmsTime()</c> adds the three <c>time</c> tables of plan 032 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class TimeRegistrationTests
{
    [Test]
    public async Task Should_MapTheTimeTables_When_TheModuleIsRegistered()
    {
        await using var provider = TimeServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(TimeServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "timesheet_period", "time_entry", "issue_time_rollup" }));
    }
}
