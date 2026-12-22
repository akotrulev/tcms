using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Assist.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Assist.UnitTests;

[TestFixture]
public sealed class AssistRegistrationTests
{
    [Test]
    public async Task Should_MapTheThreeAssistTables_When_TheModuleIsRegistered()
    {
        await using var provider = AssistServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = Model(scope).GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(AssistServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[] { "server_agent", "ai_job", "ai_job_lease" }));
    }

    [TestCase(typeof(ServerAgent), true)]
    [TestCase(typeof(AiJob), true)]
    [TestCase(typeof(AiJobLease), false)]
    public async Task Should_FilterByCompanyOnlyTheCompanyOwnedTables_When_TheEntityIsMapped(Type entity, bool companyOwned)
    {
        await using var provider = AssistServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var mapped = Model(scope).FindEntityType(entity);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(ICompanyOwned).IsAssignableFrom(entity), Is.EqualTo(companyOwned));
            Assert.That(
                mapped?.GetDeclaredQueryFilters().Select(filter => filter.Key),
                Is.EqualTo(companyOwned ? new[] { TcmsDbContext.CompanyFilterName } : []));
            Assert.That(
                mapped?.GetProperties().Where(property => property.IsConcurrencyToken).Select(property => property.Name),
                Is.EqualTo(companyOwned ? new[] { "LockVersion" } : []));
        });
    }

    [Test]
    public async Task Should_StartWithoutEitherSecret_When_AiIsOff()
    {
        await using var provider = AssistServices.Build();

        var options = provider.GetRequiredService<IOptions<AssistOptions>>().Value;

        Assert.Multiple(() =>
        {
            Assert.That(options.Enabled, Is.False);
            Assert.That(options.GatewaySecret, Is.Null);
            Assert.That(options.SecretKey, Is.Null);
        });
    }

    [Test]
    public async Task Should_BindTheModelList_When_TheSectionNamesModels()
    {
        await using var provider = AssistServices.Build(new Dictionary<string, string?>
        {
            ["Tcms:Assist:Models:0:Provider"] = "anthropic",
            ["Tcms:Assist:Models:0:Id"] = "claude-sonnet-5-5",
            ["Tcms:Assist:Models:0:Label"] = "Claude Sonnet 5.5",
        });

        var models = provider.GetRequiredService<IOptions<AssistOptions>>().Value.Models;

        Assert.That(models.Select(model => (model.Provider, model.Id)), Is.EqualTo(new[] { ("anthropic", "claude-sonnet-5-5") }));
    }

    private static IModel Model(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model;
}
