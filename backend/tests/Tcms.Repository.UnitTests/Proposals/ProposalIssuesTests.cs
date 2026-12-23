using Microsoft.Extensions.DependencyInjection;
using Tcms.Repository.Proposals;

namespace Tcms.Repository.UnitTests.Proposals;

/// <summary>What the proposal's issue lookups answer without asking the database: the provider's connection opens to nothing.</summary>
[TestFixture]
public sealed class ProposalIssuesTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000f701");

    [Test]
    public async Task Should_NameNoIssue_When_TheKeyHoldsANul()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var issues = scope.ServiceProvider.GetRequiredService<ProposalIssues>();

        var found = await issues.FindAsync(Project, "STK\0-1", CancellationToken.None);
        var locked = await issues.LockAsync(Project, "STK\0-1", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.Null);
            Assert.That(locked, Is.Null);
        });
    }

    [Test]
    public async Task Should_AnswerNoKeys_When_NoIssueIsAskedFor()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var issues = scope.ServiceProvider.GetRequiredService<ProposalIssues>();

        var keys = await issues.KeysAsync([], CancellationToken.None);

        Assert.That(keys, Is.Empty);
    }
}
