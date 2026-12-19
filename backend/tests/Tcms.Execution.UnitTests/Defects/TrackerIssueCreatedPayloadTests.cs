using System.Text.Json;
using Tcms.Execution.Defects;
using Tcms.Http;
using Tcms.Tenancy;

namespace Tcms.Execution.UnitTests.Defects;

/// <summary>
/// The Java <c>TrackerIssueCreatedPayloadTest</c>, the consumer pin of <c>integration.tracker_issue_created</c>. The document
/// is written out by hand and read with the options the outbox uses: rows at rest hold these names.
/// </summary>
[TestFixture]
public sealed class TrackerIssueCreatedPayloadTests
{
    private const string Document = """
        {
          "eventId": "db000000-0000-4000-8000-000000000001",
          "companyId": "db000000-0000-4000-8000-000000000002",
          "projectId": "db000000-0000-4000-8000-000000000003",
          "executionId": "db000000-0000-4000-8000-000000000004",
          "bindingId": "db000000-0000-4000-8000-000000000005",
          "provider": "JIRA_CLOUD",
          "externalId": "10042",
          "externalKey": "PAY-991",
          "url": "https://acme.atlassian.net/browse/PAY-991",
          "createdBy": "db000000-0000-4000-8000-000000000006"
        }
        """;

    private static TrackerIssueCreatedPayload Read(string document) =>
        JsonSerializer.Deserialize<TrackerIssueCreatedPayload>(document, TcmsJson.Options)!;

    private static Guid Id(int number) => new($"db000000-0000-4000-8000-00000000000{number}");

    [Test]
    public void Should_ReadEveryField_When_TheWholeDocumentArrives() =>
        Assert.That(Read(Document), Is.EqualTo(new TrackerIssueCreatedPayload(
            Id(1), Id(2), Id(3), Id(4), Id(5), "JIRA_CLOUD", "10042", "PAY-991",
            "https://acme.atlassian.net/browse/PAY-991", Id(6))));

    [Test]
    public void Should_DeclareTheseMembersAndNoOthers_When_TheShapeIsPinned() =>
        Assert.That(
            typeof(TrackerIssueCreatedPayload).GetConstructors().Single().GetParameters().Select(member => member.Name),
            Is.EqualTo(new[]
            {
                "EventId", "CompanyId", "ProjectId", "ExecutionId", "BindingId", "Provider", "ExternalId", "ExternalKey", "Url",
                "CreatedBy",
            }));

    [Test]
    public void Should_ReadNoExecution_When_TheIssueWasFiledFromNowhere() =>
        Assert.That(
            Read(Document.Replace("\"db000000-0000-4000-8000-000000000004\"", "null", StringComparison.Ordinal)).ExecutionId,
            Is.Null);

    [Test]
    public void Should_IgnoreTheField_When_TheProducerAddsOne() =>
        Assert.That(
            Read(Document.Replace(
                "\"provider\": \"JIRA_CLOUD\"",
                "\"provider\": \"JIRA_CLOUD\", \"reporterEmail\": \"x@y.test\"",
                StringComparison.Ordinal)).Provider,
            Is.EqualTo("JIRA_CLOUD"));

    [Test]
    public void Should_SettleWithoutReading_When_TheIssueNamesNoExecution()
    {
        // No context at all: a null execution must return before anything is queried.
        var backstop = new TrackerDefectLinkBackstop(null!, TimeProvider.System, new UuidV7IdGenerator(TimeProvider.System));
        var payload = Read(Document) with { ExecutionId = null };
        var message = new OutboxMessage(Id(2), "tracker_issue", null, OutboxEvents.TrackerIssueCreated, Document);

        Assert.That(async () => await backstop.HandleAsync(message, payload, CancellationToken.None), Throws.Nothing);
    }
}
