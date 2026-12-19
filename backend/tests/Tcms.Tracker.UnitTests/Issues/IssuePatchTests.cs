using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>Absent keeps, <c>null</c> clears: what a PATCH makes of the stored row.</summary>
[TestFixture]
public sealed class IssuePatchTests
{
    private static readonly Guid Stored = new("2f000000-0000-4000-8000-0000000000d1");
    private static readonly Guid Sent = new("2f000000-0000-4000-8000-0000000000d2");
    private static readonly DateOnly Day = new(2026, 8, 1);
    private static readonly UuidV7IdGenerator Ids = new(TimeProvider.System);

    private static IssueRow Row()
    {
        var row = IssueRows.Of(new IssueEdit(
            "Stored", "kept", CriteriaColumn.Numbered([("one", false)], Ids), Priority.HIGH, 4, Day, Day, Day, Stored, Stored));
        row.ApplyEdit(
            new IssueEdit(
                "Stored", "kept", CriteriaColumn.Numbered([("one", false)], Ids), Priority.HIGH, 4, Day, Day, Day, Stored, Stored),
            null, "https://example.test/pull/1", false, Stored, IssueRows.Filed);
        return row;
    }

    private static (IssueUpdateBody Request, PatchBody Patch) Body(string json)
    {
        using var document = JsonDocument.Parse(json);
        var patch = new PatchBody(document.RootElement.Clone());
        return (patch.As<IssueUpdateBody>(), patch);
    }

    private static IssueEdit Merged(string json)
    {
        var (request, patch) = Body(json);
        return IssuePatch.Merge(Row(), request, patch, Ids);
    }

    [Test]
    public void Should_KeepEveryStoredValue_When_NothingIsSent()
    {
        var edit = Merged("{}");

        Assert.That(
            (edit.Title, edit.Description, edit.Priority, edit.EstimateHours, edit.StartDate, edit.TargetDate, edit.DueDate,
                edit.AssigneeId, edit.ReleaseId, edit.AcceptanceCriteria.Single().Text),
            Is.EqualTo(("Stored", "kept", Priority.HIGH, (double?)4, (DateOnly?)Day, (DateOnly?)Day, (DateOnly?)Day,
                (Guid?)Stored, (Guid?)Stored, "one")));
    }

    [Test]
    public void Should_ClearEveryField_When_EachIsSentAsNull()
    {
        var edit = Merged("""
            {"title":null,"description":null,"priority":null,"estimateHours":null,"startDate":null,"targetDate":null,
             "dueDate":null,"assigneeId":null,"releaseId":null,"acceptanceCriteria":null}
            """);

        Assert.That(
            (edit.Title, edit.Description, edit.Priority, edit.EstimateHours, edit.StartDate, edit.TargetDate, edit.DueDate,
                edit.AssigneeId, edit.ReleaseId, edit.AcceptanceCriteria.Count),
            Is.EqualTo((string.Empty, (string?)null, Priority.MEDIUM, (double?)null, (DateOnly?)null, (DateOnly?)null,
                (DateOnly?)null, (Guid?)null, (Guid?)null, 0)));
    }

    [Test]
    public void Should_TakeEverySentValue_When_EachIsSent()
    {
        var edit = Merged($$"""
            {"title":"New","description":"d","priority":"LOW","estimateHours":2,"startDate":"2026-09-02",
             "targetDate":"2026-09-03","dueDate":"2026-09-04","assigneeId":"{{Sent}}","releaseId":"{{Sent}}",
             "acceptanceCriteria":[{"text":" two ","done":true},null]}
            """);

        Assert.That(
            (edit.Title, edit.Description, edit.Priority, edit.EstimateHours, edit.StartDate, edit.TargetDate, edit.DueDate,
                edit.AssigneeId, edit.ReleaseId, edit.AcceptanceCriteria.Single().Text, edit.AcceptanceCriteria.Single().Done),
            Is.EqualTo(("New", "d", Priority.LOW, (double?)2, (DateOnly?)new DateOnly(2026, 9, 2),
                (DateOnly?)new DateOnly(2026, 9, 3), (DateOnly?)new DateOnly(2026, 9, 4), (Guid?)Sent, (Guid?)Sent, "two", true)));
    }

    [TestCase("{}", "https://example.test/pull/1")]
    [TestCase("""{"prUrl":"  https://example.test/pull/2 "}""", "https://example.test/pull/2")]
    [TestCase("""{"prUrl":"  "}""", null)]
    [TestCase("""{"prUrl":null}""", null)]
    public void Should_StripClearOrKeepThePrLink_When_Patched(string json, string? link)
    {
        var (request, patch) = Body(json);

        Assert.That(IssuePatch.PrUrl(Row(), request, patch), Is.EqualTo(link));
    }
}
