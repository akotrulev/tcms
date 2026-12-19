using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Persistence;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>What the model says beyond the scaffold.</summary>
[TestFixture]
public sealed class IssueMappingTests
{
    [Test]
    public async Task Should_LeaveTheRankToTheTrigger_When_AnIssueIsInserted()
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var rank = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Model
            .FindEntityType(typeof(Issue))!.FindProperty(nameof(Issue.Rank))!;

        Assert.That(rank.ValueGenerated, Is.EqualTo(ValueGenerated.OnAdd));
    }
}
