using Microsoft.Extensions.DependencyInjection;

namespace Tcms.Project.UnitTests;

/// <summary>B7's registrations: the real key allocator, and the client directory pending plan 032.</summary>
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
}
