using System.Text.Json;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Http.Contract;
using RunView = Tcms.Http.Contract.TestRun;

namespace Tcms.Execution.UnitTests.Runs;

/// <summary>
/// The Java <c>RunCompletedPayloadTest</c>, the producer pin of <c>execution.run_completed</c>: <c>outbox.payload</c> is a wire
/// format held by rows at rest, serialized with the options the outbox uses.
/// </summary>
[TestFixture]
public sealed class RunCompletedPayloadTests
{
    private static readonly Guid Event = new("a1000000-0000-4000-8000-000000000001");
    private static readonly Guid Run = new("a1000000-0000-4000-8000-000000000002");
    private static readonly Guid Project = new("a1000000-0000-4000-8000-000000000003");

    private static string Payload() =>
        JsonSerializer.Serialize(RunCompletedEvent.Of(Event, Project, View()), TcmsJson.Options);

    private static RunView View() =>
        new(
            branch: null, buildNumber: null, commitSha: null, completedAt: null,
            configuration: new Configuration(new Dictionary<string, string>(), Guid.Empty, true, "Default"),
            counts: new ResultCounts(blocked: 1, failed: 3, notRun: 0, passed: 9, skipped: 2, total: 15),
            createdBy: null, id: Run, key: "RUN-14", name: "Regression 4.3", planId: null, planKey: null, releaseStack: null, releaseVersion: "4.3",
            scopeRequest: null, source: TestRunSource.MANUAL, startedAt: null, status: TestRunStatus.COMPLETED);

    [Test]
    public void Should_CarryExactlyTheseFieldNames_When_ARunCompletes()
    {
        using var document = JsonDocument.Parse(Payload());

        Assert.That(
            document.RootElement.EnumerateObject().Select(property => property.Name),
            Is.EquivalentTo(new[]
            {
                "eventId", "runId", "runKey", "runName", "projectId", "status", "passed", "failed", "blocked", "total",
            }));
    }

    [Test]
    public void Should_TakeEveryValueFromTheClosedRun_When_ARunCompletes()
    {
        using var document = JsonDocument.Parse(Payload());
        var root = document.RootElement;

        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("eventId").GetGuid(), Is.EqualTo(Event));
            Assert.That(root.GetProperty("runId").GetGuid(), Is.EqualTo(Run));
            Assert.That(root.GetProperty("runKey").GetString(), Is.EqualTo("RUN-14"));
            Assert.That(root.GetProperty("runName").GetString(), Is.EqualTo("Regression 4.3"));
            Assert.That(root.GetProperty("projectId").GetGuid(), Is.EqualTo(Project));
            Assert.That(root.GetProperty("status").GetString(), Is.EqualTo("COMPLETED"));
            Assert.That(root.GetProperty("passed").GetInt32(), Is.EqualTo(9));
            Assert.That(root.GetProperty("failed").GetInt32(), Is.EqualTo(3));
            Assert.That(root.GetProperty("blocked").GetInt32(), Is.EqualTo(1));
            // Every execution, not the sum of the verdicts.
            Assert.That(root.GetProperty("total").GetInt32(), Is.EqualTo(15));
        });
    }

    [TestCase("http")]
    [TestCase("token")]
    [TestCase("secret")]
    public void Should_HoldNothingCredentialLike_When_ARunCompletes(string word) =>
        Assert.That(Payload(), Does.Not.Contain(word));
}
