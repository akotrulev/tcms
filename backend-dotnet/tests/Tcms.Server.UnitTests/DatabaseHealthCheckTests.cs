using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace Tcms.Server.UnitTests;

[TestFixture]
public sealed class DatabaseHealthCheckTests
{
    [Test]
    public async Task Should_ReportUnhealthy_When_TheDatabaseRefusesTheConnection()
    {
        await using var refused = NpgsqlDataSource.Create("Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_app;Timeout=2");

        var result = await new DatabaseHealthCheck(refused).CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);

        Assert.That(result.Status, Is.EqualTo(HealthStatus.Unhealthy));
    }
}
