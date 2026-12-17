using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Project.UnitTests;

/// <summary>B7's and B8's registrations: the real key allocator and review ladder, and the ports pending plans 027–032.</summary>
[TestFixture]
public sealed class ProjectPortRegistrationTests
{
    [Test]
    public async Task Should_ResolveTheAllocator_When_AScopeAsksForIssueKeys()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<IProjectKeys>(), Is.InstanceOf<ProjectKeys>());
    }

    [Test]
    public async Task Should_ResolveTheClassificationVocabulary_When_AnotherModuleAsksForIt()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<IProjectClassification>(), Is.InstanceOf<ProjectClassification>());
    }

    [Test]
    public async Task Should_RefuseAllocatingNothing_When_TheCountIsBelowOne()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var keys = scope.ServiceProvider.GetRequiredService<IProjectKeys>();

        Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => keys.AllocateAsync(TestIds.Next(), 0, CancellationToken.None));
    }

    [Test]
    public async Task Should_NamePlan032_When_TheClientDirectoryIsAsked()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var clients = scope.ServiceProvider.GetRequiredService<IClientDirectory>();

        Assert.Multiple(() =>
        {
            Assert.That(
                Assert.ThrowsAsync<NotImplementedException>(() => clients.ExistsInCompanyAsync(TestIds.Next(), CancellationToken.None))?.Message,
                Is.EqualTo("032"));
            Assert.That(
                Assert.ThrowsAsync<NotImplementedException>(() => clients.NamesOfAsync([TestIds.Next()], CancellationToken.None))?.Message,
                Is.EqualTo("032"));
        });
    }

    [Test]
    public async Task Should_ResolveNoImpactSource_When_NoLaterModuleIsRegistered()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetServices<IReviewImpactSource>(), Is.Empty);
    }

    [Test]
    public async Task Should_NamePlan029_When_TheTrackerBindingDirectoryIsAsked()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var bindings = scope.ServiceProvider.GetRequiredService<ITrackerBindingDirectory>();

        Assert.Multiple(() =>
        {
            Assert.That(
                Assert.ThrowsAsync<NotImplementedException>(() => bindings.ResolveAsync(TestIds.Next(), TestIds.Next(), CancellationToken.None))?.Message,
                Is.EqualTo("029"));
            Assert.That(
                Assert.ThrowsAsync<NotImplementedException>(() => bindings.ForHostAsync(TestIds.Next(), "JIRA_CLOUD", "jira.example", CancellationToken.None))?.Message,
                Is.EqualTo("029"));
        });
    }

    [Test]
    public async Task Should_HandTheLaddersTheReviewServiceTheEndpointsUse_When_AScopeAsksForTheLadder()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetRequiredService<IReviewLadder>(), Is.SameAs(scope.ServiceProvider.GetRequiredService<ReviewService>()));
    }

    [Test]
    public async Task Should_ResolveNoSubjectDirectory_When_NoLaterModuleIsRegistered()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetServices<IReviewSubjectDirectory>(), Is.Empty);
    }
}
