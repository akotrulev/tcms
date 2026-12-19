using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tracker.Comments;
using Tcms.Tracker.Workflow;

namespace Tcms.Tracker.UnitTests.Workflow;

/// <summary>What is refused before a row is read, so no database is opened.</summary>
[TestFixture]
public sealed class AbsentBodyTests
{
    private static IReadOnlyList<string> FieldsOf(IResult result) =>
        ((ProblemResult)result).Problem.Errors?.Keys.ToList() ?? [];

    [TestCase(true)]
    [TestCase(false)]
    public async Task Should_AskForTheStatus_When_AMoveNamesNone(bool noBody)
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var result = await TransitionEndpoints.MoveAsync(
            "ACME-1", noBody ? null : new TransitionBody(null), new DefaultHttpContext(),
            scope.ServiceProvider.GetRequiredService<ITransitionService>(), CancellationToken.None);

        Assert.That(FieldsOf(result), Is.EqualTo(new[] { "statusId" }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Should_RefuseRatherThanUnfollow_When_TheWatchSaysNothing(bool noBody)
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var result = await WatcherEndpoints.PutAsync(
            "ACME-1", noBody ? null : new WatchBody(null), new DefaultHttpContext(),
            scope.ServiceProvider.GetRequiredService<WatcherService>(), CancellationToken.None);

        Assert.That(FieldsOf(result), Is.EqualTo(new[] { "watching" }));
    }
}
