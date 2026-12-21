using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Integration.GitHub;

namespace Tcms.Integration.UnitTests.GitHub;

/// <summary>The wire names of <c>integration.pull_request_changed</c>: <c>Tcms.Tracker</c> reads the payload by them (plan 038 §2).</summary>
[TestFixture]
public sealed class PullRequestChangedTests
{
    [Test]
    public void Should_WriteTheMemberNamesOfThePlan_When_TheEventIsSerialized()
    {
        var changed = new PullRequestChanged(
            new Guid("db000000-0000-4000-8000-000000000001"),
            new Guid("db000000-0000-4000-8000-000000000002"),
            "acme/yard",
            12,
            "https://github.com/acme/yard/pull/12",
            "ACME-1 change",
            "main",
            true,
            false,
            "milo-gh",
            PullRequestState.OPEN,
            new DateTimeOffset(2026, 12, 21, 9, 5, 0, TimeSpan.Zero),
            [new PullRequestReference("ACME-1", true)]);

        using var document = JsonDocument.Parse(JsonSerializer.Serialize(changed, TcmsJson.Options));

        Assert.Multiple(() =>
        {
            Assert.That(
                document.RootElement.EnumerateObject().Select(member => member.Name),
                Is.EqualTo(new[]
                {
                    "projectId", "repositoryId", "repository", "number", "url", "title", "baseBranch", "intoDefaultBranch", "fromFork",
                    "authorLogin", "state", "updatedAt", "references",
                }));
            var reference = document.RootElement.GetProperty("references")[0];
            Assert.That(reference.EnumerateObject().Select(member => member.Name), Is.EqualTo(new[] { "issueKey", "delivers" }));
            Assert.That(document.RootElement.GetProperty("state").GetString(), Is.EqualTo("OPEN"));
        });
    }
}
