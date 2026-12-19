using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Staffing.UnitTests;

/// <summary><c>AddTcmsStaffing()</c> adds the five <c>staffing</c> tables of plan 032 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class StaffingRegistrationTests
{
    [Test]
    public async Task Should_MapTheStaffingTables_When_TheModuleIsRegistered()
    {
        await using var provider = StaffingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(StaffingServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "person_profile", "skill", "person_skill", "allocation", "absence" }));
    }
}
