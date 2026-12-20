using System.Text.Json;
using Tcms.Http;
using Tcms.Integration.Notifications;
using Tcms.Project;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>
/// The consumer pins — the Java <c>ReviewPayloadTest</c>, <c>RunCompletedPayloadTest</c> and <c>ItemAssignedPayloadTest</c>: each
/// producer's document reads into this module's record with every member, under the dispatcher's options.
/// </summary>
public sealed class PayloadShapeTests
{
    private static T Read<T>(string document) => JsonSerializer.Deserialize<T>(document, TcmsJson.Options)!;

    private static IEnumerable<string> Members<T>(T payload) =>
        JsonSerializer.SerializeToElement(payload, TcmsJson.Options).EnumerateObject().Select(member => member.Name);

    private static Guid Id(string suffix) => new($"a1000000-0000-4000-8000-0000000000{suffix}");

    private const string Run = """
        {"eventId":"a1000000-0000-4000-8000-000000000001","runId":"a1000000-0000-4000-8000-000000000002","runKey":"RUN-14",
         "runName":"Regression 4.3","projectId":"a1000000-0000-4000-8000-000000000003","status":"COMPLETED",
         "passed":9,"failed":3,"blocked":1,"total":15,"skipped":2}
        """;

    [Test]
    public void Should_ReadEveryMember_When_ARunCompletedAndALaterMemberIsIgnored()
    {
        var payload = Read<RunCompletedPayload>(Run);

        Assert.That(
            payload,
            Is.EqualTo(new RunCompletedPayload(Id("01"), Id("02"), "RUN-14", "Regression 4.3", Id("03"), "COMPLETED", 9, 3, 1, 15)));
        Assert.That(
            Members(payload),
            Is.EqualTo(new[] { "eventId", "runId", "runKey", "runName", "projectId", "status", "passed", "failed", "blocked", "total" }));
    }

    [Test]
    public void Should_ReadEveryMember_When_AnItemIsAssigned()
    {
        var payload = Read<ItemAssignedPayload>(
            """
            {"eventId":"a1000000-0000-4000-8000-000000000001","itemId":"a1000000-0000-4000-8000-000000000002",
             "title":"Write the migration","projectId":"a1000000-0000-4000-8000-000000000003",
             "assigneeId":"a1000000-0000-4000-8000-000000000004"}
            """);

        Assert.That(payload, Is.EqualTo(new ItemAssignedPayload(Id("01"), Id("02"), "Write the migration", Id("03"), Id("04"))));
        Assert.That(Members(payload), Is.EqualTo(new[] { "eventId", "itemId", "title", "projectId", "assigneeId" }));
    }

    [Test]
    public void Should_ReadEveryMember_When_AReviewIsRequested()
    {
        var payload = Read<ReviewRequestedPayload>(
            """
            {"eventId":"a1000000-0000-4000-8000-000000000001","reviewId":"a1000000-0000-4000-8000-000000000002",
             "projectId":"a1000000-0000-4000-8000-000000000003","subjectType":"CASE",
             "subjectId":"a1000000-0000-4000-8000-000000000004","assigneeUserId":"a1000000-0000-4000-8000-000000000005",
             "assigneeTeamId":null,"requestedBy":"a1000000-0000-4000-8000-000000000006"}
            """);

        Assert.That(
            payload,
            Is.EqualTo(new ReviewRequestedPayload(Id("01"), Id("02"), Id("03"), ReviewSubjectType.Case, Id("04"), Id("05"), null, Id("06"))));
        Assert.That(
            Members(payload),
            Is.EqualTo(new[] { "eventId", "reviewId", "projectId", "subjectType", "subjectId", "assigneeUserId", "assigneeTeamId", "requestedBy" }));
    }

    [Test]
    public void Should_ReadEveryMember_When_APeerGivesAVerdict()
    {
        var payload = Read<ReviewVerdictPayload>(
            """
            {"eventId":"a1000000-0000-4000-8000-000000000001","reviewId":"a1000000-0000-4000-8000-000000000002",
             "projectId":"a1000000-0000-4000-8000-000000000003","subjectType":"SUITE",
             "subjectId":"a1000000-0000-4000-8000-000000000004","reviewerId":"a1000000-0000-4000-8000-000000000005",
             "submittedBy":null,"comment":"Step 3 asserts nothing"}
            """);

        Assert.That(
            payload,
            Is.EqualTo(new ReviewVerdictPayload(
                Id("01"), Id("02"), Id("03"), ReviewSubjectType.Suite, Id("04"), Id("05"), null, "Step 3 asserts nothing")));
        Assert.That(
            Members(payload),
            Is.EqualTo(new[] { "eventId", "reviewId", "projectId", "subjectType", "subjectId", "reviewerId", "submittedBy", "comment" }));
    }

    [Test]
    public void Should_ReadEveryMember_When_AReviewIsApproved()
    {
        var payload = Read<ReviewApprovedPayload>(
            """
            {"eventId":"a1000000-0000-4000-8000-000000000001","reviewId":"a1000000-0000-4000-8000-000000000002",
             "projectId":"a1000000-0000-4000-8000-000000000003","subjectType":"PLAN",
             "subjectId":"a1000000-0000-4000-8000-000000000004","subjectVersionNo":4,
             "approvedBy":"a1000000-0000-4000-8000-000000000005","submittedBy":"a1000000-0000-4000-8000-000000000006"}
            """);

        Assert.That(
            payload,
            Is.EqualTo(new ReviewApprovedPayload(Id("01"), Id("02"), Id("03"), ReviewSubjectType.Plan, Id("04"), 4, Id("05"), Id("06"))));
        Assert.That(
            Members(payload),
            Is.EqualTo(new[] { "eventId", "reviewId", "projectId", "subjectType", "subjectId", "subjectVersionNo", "approvedBy", "submittedBy" }));
    }

    [TestCase("{ not json")]
    [TestCase("{\"projectId\":\"a1000000-0000-4000-8000-000000000003\"}")]
    [TestCase("{\"eventId\":\"a1000000-0000-4000-8000-000000000001\"}")]
    public void Should_BeUnreadable_When_TheDocumentIsBrokenOrNamesNoOccurrence(string document) =>
        Assert.Throws<JsonException>(() => Read<ReviewApprovedPayload>(document));
}
