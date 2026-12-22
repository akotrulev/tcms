using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Assist;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>
/// Plan 040's AC19 and AC20 as the server agent: its credential exists only on a host with AI on, so these stand on plan 039's
/// world (Alpha, Beta and Milo, a Member of Alpha). The sorting and queue fixtures hold the same criteria for a person's token.
/// </summary>
public sealed class SortingAgentTests : AssistTest
{
    [Test, Category("AC19"), Category("TP-069")]
    public async Task Should_RecordTheServerAgentAsActor_When_ItsCredentialAppliesSorting()
    {
        var session = await SessionAsync(World.Milo);
        var issues = Ai.Issues(session);
        var typeId = await issues.TypeIdAsync(World.Alpha, "Story", Cancellation);
        var key = (await issues.CreateAsync(
            new CaseBody().With("projectId", World.Alpha).With("typeId", typeId).With("title", "Part refunds fail"), Cancellation)).Key;
        var probe = new ApplyProbe(Suite.SuperuserConnectionString, World.Company);
        var agent = new ApplyClient(Ai, await AgentCredentialAsync());

        await agent.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, summary: "Part refunds work again")], Cancellation);

        var sorting = (await probe.HistoryAsync(key, Cancellation)).Where(row => row.ActorUserId == ServerAgentUser).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(sorting, Is.Not.Empty, "a history row by the server agent");
            Assert.That(string.Join(" ", sorting.Select(row => row.Changes)), Does.Contain("summary").IgnoreCase, "changes");
        });
    }

    [Test, Category("AC20"), Category("TP-039")]
    public async Task Should_ReachOnlyItsOwnProject_When_TheServerAgentSorts()
    {
        var agent = new ApplyClient(Ai, await AgentCredentialAsync());

        var own = await agent.TakeRawAsync(World.Alpha, null, Cancellation);
        var take = await agent.TakeRawAsync(World.Beta, null, Cancellation);
        var apply = await agent.ApplyRawAsync(World.Beta, [ApplyAnswers.Answer("BET-1", summary: "x")], Cancellation);

        var batch = ApiClient.Deserialize<SortingBatch>(own);
        Assert.Multiple(() =>
        {
            Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), own.Content);
            Assert.That(batch.Issues, Is.Empty, "its own project");
            Assert.That(take.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), take.Content);
            Assert.That(apply.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), apply.Content);
        });
    }
}
