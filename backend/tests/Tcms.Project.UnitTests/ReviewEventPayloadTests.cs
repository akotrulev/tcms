using System.Text.Json;
using Tcms.Http;

namespace Tcms.Project.UnitTests;

/// <summary>
/// The producer half of the three review payload pins — ported from <c>backend/src/test/java/com/tcms/project/ReviewEventPayloadTest.java</c>.
/// <c>outbox.payload</c> is a wire format a consumer reads in its own type (plan 025 D36): rows written before a rename are still
/// in the table when the consumer expecting the new name deploys. Serialized as <see cref="Tenancy.Outbox"/> serializes them.
/// </summary>
[TestFixture]
public sealed class ReviewEventPayloadTests
{
    private static readonly Guid Event = Guid.Parse("b7000000-0000-4000-8000-000000000001");
    private static readonly Guid Review = Guid.Parse("b7000000-0000-4000-8000-000000000002");
    private static readonly Guid Project = Guid.Parse("b7000000-0000-4000-8000-000000000003");
    private static readonly Guid Subject = Guid.Parse("b7000000-0000-4000-8000-000000000004");
    private static readonly Guid Person = Guid.Parse("b7000000-0000-4000-8000-000000000005");
    private static readonly Guid Other = Guid.Parse("b7000000-0000-4000-8000-000000000006");
    private static readonly Guid Team = Guid.Parse("b7000000-0000-4000-8000-000000000007");

    private static JsonElement Document<T>(T payload) =>
        JsonSerializer.SerializeToElement(payload, TcmsJson.Options);

    private static string[] FieldNames(JsonElement document) =>
        document.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();

    private static string[] Sorted(params string[] names) => names.Order(StringComparer.Ordinal).ToArray();

    [Test]
    public void Should_CarryExactlyTheJavaFieldsAndTheSubjectTypeAsItsName_When_AReviewIsRequested()
    {
        var document = Document(new ReviewRequestedEvent(Event, Review, Project, ReviewSubjectType.Case, Subject, Person, null, Other));

        Assert.Multiple(() =>
        {
            Assert.That(FieldNames(document), Is.EqualTo(Sorted(
                "eventId", "reviewId", "projectId", "subjectType", "subjectId", "assigneeUserId", "assigneeTeamId", "requestedBy")));
            Assert.That(document.GetProperty("subjectType").GetString(), Is.EqualTo("CASE"), "the consumer indexes its directories on it");
            Assert.That(document.GetProperty("assigneeUserId").GetGuid(), Is.EqualTo(Person));
            Assert.That(document.GetProperty("assigneeTeamId").ValueKind, Is.EqualTo(JsonValueKind.Null), "exactly one of the two is set");
            Assert.That(document.GetProperty("requestedBy").GetGuid(), Is.EqualTo(Other));
        });
    }

    [Test]
    public void Should_SetTheTeamAndNullTheUser_When_ATeamIsRequested()
    {
        var document = Document(new ReviewRequestedEvent(Event, Review, Project, ReviewSubjectType.Case, Subject, null, Team, Other));

        Assert.Multiple(() =>
        {
            Assert.That(document.GetProperty("assigneeUserId").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(document.GetProperty("assigneeTeamId").GetGuid(), Is.EqualTo(Team));
        });
    }

    [Test]
    public void Should_CarryNoVerdictField_When_APeerVerdictIsRecorded()
    {
        var document = Document(new ReviewVerdictEvent(
            Event, Review, Project, ReviewSubjectType.Suite, Subject, Person, Other, "The third step does not say what to assert"));

        Assert.Multiple(() =>
        {
            Assert.That(FieldNames(document), Is.EqualTo(Sorted(
                "eventId", "reviewId", "projectId", "subjectType", "subjectId", "reviewerId", "submittedBy", "comment")),
                "the event name is the verdict; a copy in the payload could disagree with it");
            Assert.That(document.GetProperty("comment").GetString(), Is.EqualTo("The third step does not say what to assert"));
            Assert.That(document.GetProperty("submittedBy").GetGuid(), Is.EqualTo(Other));
            Assert.That(document.GetProperty("subjectType").GetString(), Is.EqualTo("SUITE"));
        });
    }

    [Test]
    public void Should_SerializeANullSubmitterRatherThanDropIt_When_TheReviewIsUnattributable()
    {
        var document = Document(new ReviewVerdictEvent(Event, Review, Project, ReviewSubjectType.Case, Subject, Person, null, null));

        Assert.Multiple(() =>
        {
            Assert.That(document.GetProperty("submittedBy").ValueKind, Is.EqualTo(JsonValueKind.Null), "'nobody to address' is not 'not sent'");
            Assert.That(document.GetProperty("comment").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Should_CarryTheVersionSomebodyWasAskedToRead_When_AReviewIsApproved()
    {
        var document = Document(new ReviewApprovedEvent(Event, Review, Project, ReviewSubjectType.Plan, Subject, 3, Person, Other));

        Assert.Multiple(() =>
        {
            Assert.That(FieldNames(document), Is.EqualTo(Sorted(
                "eventId", "reviewId", "projectId", "subjectType", "subjectId", "subjectVersionNo", "approvedBy", "submittedBy")));
            Assert.That(document.GetProperty("subjectVersionNo").GetInt32(), Is.EqualTo(3));
            Assert.That(document.GetProperty("approvedBy").GetGuid(), Is.EqualTo(Person));
        });
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void Should_HoldNothingThatCouldBeACredential_When_AnyReviewPayloadIsSerialized(int which)
    {
        object payload = which switch
        {
            0 => new ReviewRequestedEvent(Event, Review, Project, ReviewSubjectType.Case, Subject, Person, null, Other),
            1 => new ReviewVerdictEvent(Event, Review, Project, ReviewSubjectType.Case, Subject, Person, Other, "no"),
            _ => new ReviewApprovedEvent(Event, Review, Project, ReviewSubjectType.Case, Subject, 1, Person, Other),
        };

        var json = JsonSerializer.Serialize(payload, payload.GetType(), TcmsJson.Options).ToLowerInvariant();

        Assert.That(json, Does.Not.Contain("secret").And.Not.Contain("token").And.Not.Contain("http"));
    }
}
