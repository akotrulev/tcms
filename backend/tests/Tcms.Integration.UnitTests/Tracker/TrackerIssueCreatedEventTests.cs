using System.Text.Json;
using Tcms.Http;
using Tcms.Integration.Tracker;

namespace Tcms.Integration.UnitTests.Tracker;

/// <summary>The Java <c>TrackerIssueCreatedEventTest</c>: the producer's end of the payload <c>execution</c>'s backstop reads.</summary>
[TestFixture]
public sealed class TrackerIssueCreatedEventTests
{
    private static TrackerIssueCreatedEvent Event(Guid? executionId) => new(
        new Guid("db000000-0000-4000-8000-000000000001"),
        new Guid("db000000-0000-4000-8000-000000000002"),
        new Guid("db000000-0000-4000-8000-000000000003"),
        executionId,
        new Guid("db000000-0000-4000-8000-000000000005"),
        "JIRA_CLOUD",
        "10042",
        "PAY-991",
        "https://acme.atlassian.net/browse/PAY-991",
        new Guid("db000000-0000-4000-8000-000000000006"));

    [Test]
    public void Should_WriteTheJavaMemberNames_When_ThePayloadIsSerialized()
    {
        using var document = JsonDocument.Parse(JsonSerializer.Serialize(Event(null), TcmsJson.Options));

        Assert.Multiple(() =>
        {
            Assert.That(
                document.RootElement.EnumerateObject().Select(member => member.Name),
                Is.EqualTo(new[]
                {
                    "eventId", "companyId", "projectId", "executionId", "bindingId", "provider", "externalId", "externalKey",
                    "url", "createdBy",
                }));
            Assert.That(document.RootElement.GetProperty("executionId").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(document.RootElement.GetProperty("provider").GetString(), Is.EqualTo("JIRA_CLOUD"));
        });
    }
}
