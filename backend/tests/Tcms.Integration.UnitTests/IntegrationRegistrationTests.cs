using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Integration.UnitTests;

/// <summary><c>AddTcmsIntegration()</c> adds the six <c>integration</c> tables of plan 029 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class IntegrationRegistrationTests
{
    [Test]
    public async Task Should_MapTheIntegrationTables_When_TheModuleIsRegistered()
    {
        await using var provider = IntegrationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(IntegrationServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "github_connection", "github_hook_lookup", "notification_channel", "notification_delivery", "notification_subscription", "tracker_binding", "tracker_identity", "tracker_issue_creation",
        }));
    }
}
