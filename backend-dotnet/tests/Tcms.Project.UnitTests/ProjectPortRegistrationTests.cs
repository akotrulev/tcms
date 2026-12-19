using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Project.UnitTests;

/// <summary>B7's and B8's registrations: the real key allocator and review ladder, and the ports later plans implement.</summary>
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
    public async Task Should_ResolveNoImpactSource_When_NoLaterModuleIsRegistered()
    {
        await using var provider = ProjectServices.Build();
        await using var scope = provider.CreateAsyncScope();

        Assert.That(scope.ServiceProvider.GetServices<IReviewImpactSource>(), Is.Empty);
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
