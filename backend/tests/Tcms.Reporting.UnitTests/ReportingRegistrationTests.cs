using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting.UnitTests;

/// <summary><c>AddTcmsReporting()</c> adds the three <c>reporting</c> tables of plan 031 §1 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class ReportingRegistrationTests
{
    [Test]
    public async Task Should_MapTheReportingTables_When_TheModuleIsRegistered()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(ReportingServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "report_artifact", "report_definition", "report_job" }));
    }

    [Test]
    public async Task Should_RenderEveryFormatThatHasARenderer_When_TheModuleIsRegistered()
    {
        await using var provider = ReportingServices.Build();

        var renderers = provider.GetRequiredService<ReportRenderers>();

        Assert.That(renderers.Supported, Is.EqualTo(new[] { ReportFormat.MD, ReportFormat.HTML, ReportFormat.JSON }));
    }
}
