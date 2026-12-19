using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Documentation.Artifacts;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Documentation.UnitTests.Artifacts;

/// <summary>Which route serves a row.</summary>
[TestFixture]
public sealed class ArtifactViewsTests
{
    [Test]
    public void Should_PointAtTheRegistersContent_When_TheRowHoldsAFile() =>
        Assert.That(
            ArtifactViews.Url(ArtifactRows.Project, ArtifactRows.Registered(), true),
            Is.EqualTo($"/api/v1/projects/{ArtifactRows.Project}/artifacts/{ArtifactRows.Id}/content"));

    [Test]
    public void Should_PointAtTheReportsRoute_When_TheRowPinsAReport() =>
        Assert.That(
            ArtifactViews.Url(ArtifactRows.Project, ArtifactRows.Registered(url: null, report: ArtifactRows.Replacement), false),
            Is.EqualTo($"/api/v1/projects/{ArtifactRows.Project}/reports/artifacts/{ArtifactRows.Replacement}/content"));

    [TestCase("https://docs.example.test/a")]
    [TestCase(null)]
    public void Should_ServeTheStoredAddress_When_TheRowHoldsNoBytes(string? address) =>
        Assert.That(ArtifactViews.Url(ArtifactRows.Project, ArtifactRows.Registered(url: address), false), Is.EqualTo(address));

    [Test]
    public async Task Should_NameTheLastWriter_When_TheRowIsServed()
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = Scope(provider);
        var writer = new UserRef(null, "Lena Lead", "lena@acme.test", ArtifactRows.Actor);
        scope.ServiceProvider.GetRequiredService<IPeopleDirectory>()
            .ResolveAsync(ArtifactRows.Company, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, UserRef> { [ArtifactRows.Actor] = writer });

        var view = await scope.ServiceProvider.GetRequiredService<ArtifactViews>()
            .RenderAsync(ArtifactRows.Project, ArtifactRows.Registered(), CancellationToken.None);

        Assert.That((view.UpdatedBy, view.Status, view.Inherited), Is.EqualTo((writer, ArtifactStatus.ACTIVE, false)));
    }

    [Test]
    public async Task Should_RefuseTheRow_When_NoAccountIsItsLastWriter()
    {
        await using var provider = DocumentationServices.Build();
        await using var scope = Scope(provider);
        scope.ServiceProvider.GetRequiredService<IPeopleDirectory>()
            .ResolveAsync(ArtifactRows.Company, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, UserRef>());
        var views = scope.ServiceProvider.GetRequiredService<ArtifactViews>();

        Assert.That(
            () => views.RenderAsync(ArtifactRows.Project, ArtifactRows.Registered(), CancellationToken.None),
            Throws.InvalidOperationException);
    }

    private static AsyncServiceScope Scope(ServiceProvider provider)
    {
        var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(ArtifactRows.Company);
        return scope;
    }
}
