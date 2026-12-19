using System.Text.Json;
using Tcms.Http;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary><c>work.item_assigned</c> as this module writes it. Ports the Java <c>tracker.IssueAssignedPayloadTest</c>.</summary>
[TestFixture]
public sealed class IssueAssignedEventTests
{
    private static readonly Guid Event = new("2f000000-0000-4000-8000-000000000001");
    private static readonly Guid Item = new("2f000000-0000-4000-8000-000000000002");
    private static readonly Guid Project = new("2f000000-0000-4000-8000-000000000003");
    private static readonly Guid Assignee = new("2f000000-0000-4000-8000-000000000004");

    private static Dictionary<string, string?> Document() =>
        JsonSerializer.SerializeToElement(
                new IssueAssignedEvent(Event, Item, "Write the migration", Project, Assignee), TcmsJson.Options)
            .EnumerateObject()
            .ToDictionary(member => member.Name, member => member.Value.GetString(), StringComparer.Ordinal);

    [Test]
    public void Should_CarryExactlyTheConsumersFieldNames_When_Serialized() =>
        Assert.That(Document().Keys, Is.EquivalentTo(new[] { "eventId", "itemId", "title", "projectId", "assigneeId" }));

    [TestCase("eventId", "2f000000-0000-4000-8000-000000000001")]
    [TestCase("itemId", "2f000000-0000-4000-8000-000000000002")]
    [TestCase("title", "Write the migration")]
    [TestCase("projectId", "2f000000-0000-4000-8000-000000000003")]
    [TestCase("assigneeId", "2f000000-0000-4000-8000-000000000004")]
    public void Should_CarryTheIssuesValue_When_Serialized(string member, string value) =>
        Assert.That(Document()[member], Is.EqualTo(value));
}
