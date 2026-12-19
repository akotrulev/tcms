using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;

namespace Tcms.Project.UnitTests;

/// <summary><c>AddTcmsProject()</c> adds the ten <c>project</c> tables of plan 026 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class ProjectRegistrationTests
{
    [Test]
    public async Task Should_MapTheProjectTables_When_TheModuleIsRegistered()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(ProjectServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "project", "project_settings", "project_repository", "case_status", "classification_dimension",
            "classification_value", "review", "review_assignment", "review_comment", "review_participation",
        }));
    }
}
