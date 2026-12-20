using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation.UnitTests;

/// <summary><c>AddTcmsDocumentation()</c> adds the six <c>documentation</c> tables of plan 029 §3 to <c>TcmsDbContext</c>'s model.</summary>
[TestFixture]
public sealed class DocumentationRegistrationTests
{
    [Test]
    public async Task Should_MapTheDocumentationTables_When_TheModuleIsRegistered()
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var tables = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model.GetEntityTypes()
            .Where(entity => entity.ClrType.Assembly == typeof(DocumentationServiceCollectionExtensions).Assembly)
            .Select(entity => entity.GetTableName());

        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "artifact", "doc_block", "doc_link", "doc_page", "doc_page_version", "doc_space",
        }));
    }

    [Test]
    public async Task Should_JoinTheReviewDirectories_When_TheModuleIsRegistered()
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var subjects = scope.ServiceProvider.GetServices<IReviewSubjectDirectory>().Select(directory => directory.SubjectType);
        var impacts = scope.ServiceProvider.GetServices<IReviewImpactSource>();

        Assert.Multiple(() =>
        {
            Assert.That(subjects, Is.EqualTo(new[] { ReviewSubjectType.Doc }));
            Assert.That(impacts.Count(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_HandleAnAcceptedProposal_When_TheModuleIsRegistered()
    {
        await using var provider = DocumentationServices.Build();

        var handled = provider.GetServices<OutboxHandlerRegistration>()
            .Where(registration => registration.HandlerType.Assembly == typeof(DocumentationServiceCollectionExtensions).Assembly)
            .Select(registration => registration.EventType);

        Assert.That(handled, Is.EqualTo(new[] { "repository.proposal_accepted" }));
    }
}
