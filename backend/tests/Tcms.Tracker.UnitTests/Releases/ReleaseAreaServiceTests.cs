using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using ReleaseAreaView = Tcms.Http.Contract.ReleaseArea;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>The rules of a cut release's areas and parts (TP-050) and what the two routes answer.</summary>
[TestFixture]
public sealed class ReleaseAreaServiceTests
{
    private static readonly Guid Checkout = First;

    private static (ReleaseAreaBody Body, PatchBody Sent) Input(string json)
    {
        using var document = JsonDocument.Parse(json);
        var sent = new PatchBody(document.RootElement.Clone());
        return (sent.As<ReleaseAreaBody>(), sent);
    }

    private static IEnumerable<string>? RefusedFields(string json)
    {
        var (body, sent) = Input(json);
        return ReleaseAreaRules.InputRefusal(body, sent)?.Keys;
    }

    private static string Named(int characters) =>
        $$"""{"areaId":null,"part":1,"ownerId":null,"name":"{{new string('n', characters)}}"}""";

    [Test]
    public void Should_AcceptTheBody_When_EveryNullableMemberIsSentAsNull() =>
        Assert.That(RefusedFields("""{"areaId":null,"part":1,"ownerId":null,"name":null}"""), Is.Null);

    [TestCase("""{"part":1,"ownerId":null,"name":null}""", "areaId")]
    [TestCase("""{"areaId":null,"part":1,"name":null}""", "ownerId")]
    [TestCase("""{"areaId":null,"part":1,"ownerId":null}""", "name")]
    [TestCase("""{"areaId":null,"ownerId":null,"name":null}""", "part")]
    [TestCase("""{"areaId":null,"part":0,"ownerId":null,"name":null}""", "part")]
    [TestCase("""{"areaId":null,"part":1,"ownerId":null,"name":""}""", "name")]
    public void Should_RefuseTheOneField_When_ItIsAbsentOrOutOfRange(string json, string field) =>
        Assert.That(RefusedFields(json), Is.EqualTo(new[] { field }));

    [Test]
    public void Should_AcceptTheName_When_ItIs60Characters() => Assert.That(RefusedFields(Named(60)), Is.Null);

    [Test]
    public void Should_RefuseTheName_When_ItIs61Characters() =>
        Assert.That(RefusedFields(Named(61)), Is.EqualTo(new[] { "name" }));

    [Test]
    public void Should_RefuseAsNotCut_When_TheReleaseIsOpen() =>
        Assert.That(ReleaseAreaRules.StateRefusal(ReleaseStatus.OPEN, "2.4.0"), Is.TypeOf<ReleaseAreaOutcome.NotCut>());

    [Test]
    public void Should_RefuseAsFrozen_When_TheReleaseIsClosed() =>
        Assert.That(ReleaseAreaRules.StateRefusal(ReleaseStatus.CLOSED, "2.4.0"), Is.TypeOf<ReleaseAreaOutcome.Frozen>());

    [Test]
    public void Should_RefuseNothing_When_TheReleaseIsCut() =>
        Assert.That(ReleaseAreaRules.StateRefusal(ReleaseStatus.CUT, "2.4.0"), Is.Null);

    [TestCase(true, new[] { 1, 2 }, true, 2, null)]
    [TestCase(true, new[] { 1, 3 }, false, 3, null, Description = "a part the release has, with no issue left")]
    [TestCase(true, new int[0], true, 1, null)]
    [TestCase(true, new int[0], true, 2, "part")]
    [TestCase(true, new[] { 1, 2 }, true, 3, "part")]
    [TestCase(true, new int[0], false, 1, "areaId")]
    [TestCase(false, new[] { 1 }, true, 1, "areaId", Description = "an area that left the list")]
    public void Should_NameTheFieldAtFault_When_AnOwnerIsSetOnAPart(
        bool listed, int[] rows, bool hasIssues, int part, string? field) =>
        Assert.That(ReleaseAreaRules.UnknownTarget(listed, rows, hasIssues, part), Is.EqualTo(field));

    [TestCase(new[] { 1, 2 }, 1, true)]
    [TestCase(new[] { 1, 2 }, 3, true)]
    [TestCase(new[] { 1, 2 }, 4, false)]
    [TestCase(new[] { 1, 3 }, 2, false, Description = "a part that emptied leaves a gap")]
    [TestCase(new int[0], 1, true)]
    [TestCase(new int[0], 2, true)]
    [TestCase(new int[0], 3, false)]
    public void Should_AllowAPartOrOneAboveTheHighest_When_AnIssueIsMoved(int[] rows, int part, bool allowed) =>
        Assert.That(ReleaseAreaRules.MayMoveTo(part, rows), Is.EqualTo(allowed));

    [TestCase(new[] { 1, 2 }, 2, new int[0])]
    [TestCase(new[] { 1, 2 }, 3, new[] { 3 })]
    [TestCase(new int[0], 1, new[] { 1 })]
    [TestCase(new int[0], 2, new[] { 1, 2 })]
    public void Should_AddThePartsThatAreMissing_When_AnIssueIsMoved(int[] rows, int target, int[] added) =>
        Assert.That(ReleaseAreaRules.PartsToAdd(target, rows), Is.EqualTo(added));

    [Test]
    public void Should_CountThePartEmptied_When_NoIssueOfTheAreaReadsAsIt() =>
        Assert.That(ReleaseAreaRules.IsEmptied(2, Checkout, [1, 2], [(1, Checkout), (null, null)]), Is.True);

    [Test]
    public void Should_KeepThePart_When_AnIssueWasGivenIt() =>
        Assert.That(ReleaseAreaRules.IsEmptied(2, Checkout, [1, 2], [(1, Checkout), (2, Checkout)]), Is.False);

    [Test]
    public void Should_KeepTheLowestPart_When_AnIssueOfAnotherAreaFallsBackToIt() =>
        Assert.That(ReleaseAreaRules.IsEmptied(1, Checkout, [1, 2], [(2, Checkout), (2, Second)]), Is.False);

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static IResult Answered(object outcome) => ReleaseAreaEndpoints.Answer(
        new TrackerGate<ReleaseAreaOutcome>.Allowed((ReleaseAreaOutcome)outcome));

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(new ReleaseAreaOutcome.NotCut(), 422, "release-not-cut").SetArgDisplayNames("NotCut");
        yield return new TestCaseData(new ReleaseAreaOutcome.Frozen("why."), 422, "release-frozen").SetArgDisplayNames("Frozen");
        yield return new TestCaseData(new ReleaseAreaOutcome.NotAReleaseIssue(), 422, "not-a-release-issue")
            .SetArgDisplayNames("NotAReleaseIssue");
    }

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerTheRefusalsProblem_When_TheWriteIsRefused(object outcome, int status, string type)
    {
        var answer = (ProblemResult)Answered(outcome);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Problem.Status, Is.EqualTo(status));
            Assert.That(answer.Problem.Type, Is.EqualTo(type));
        });
    }

    private static IEnumerable<TestCaseData> Outcomes()
    {
        yield return new TestCaseData(new ReleaseAreaOutcome.Set(new ReleaseAreaView(null, null, null, 1, 0, false, 0, 0, null, AreaTestState.TO_DO)), 200)
            .SetArgDisplayNames("Set");
        yield return new TestCaseData(
            new ReleaseAreaOutcome.Moved(new ReleaseContents(
                null, [], [], [], null, null, null, null, [], 0, null, null, [], Guid.Empty, null, Guid.Empty, "Web", ReleaseStatus.CUT,
                new ReleaseTesting(0, [], 0, 0, 0, 0), "2.4.0", 0)),
            200).SetArgDisplayNames("Moved");
        yield return new TestCaseData(new ReleaseAreaOutcome.Invalid(FieldErrors.One("part", "no.")), 400)
            .SetArgDisplayNames("Invalid");
        yield return new TestCaseData(new ReleaseAreaOutcome.NotFound(), 404).SetArgDisplayNames("NotFound");
        yield return new TestCaseData(new ReleaseAreaOutcome.Stale(), 409).SetArgDisplayNames("Stale");
    }

    [TestCaseSource(nameof(Outcomes))]
    public void Should_AnswerTheOutcomesStatus_When_TheCallerMayWrite(object outcome, int status) =>
        Assert.That(StatusOf(Answered(outcome)), Is.EqualTo(status));

    [Test]
    public void Should_Answer403_When_TheCallerMayNotWrite() =>
        Assert.That(StatusOf(ReleaseAreaEndpoints.Answer(new TrackerGate<ReleaseAreaOutcome>.Denied())), Is.EqualTo(403));

    [Test]
    public void Should_Answer404_When_TheReleaseIsUnreachable() =>
        Assert.That(StatusOf(ReleaseAreaEndpoints.Answer(new TrackerGate<ReleaseAreaOutcome>.Unreachable())), Is.EqualTo(404));

    [Test]
    public async Task Should_Answer400OnTheBody_When_AMemberCannotBeRead()
    {
        await using var services = TrackerServices.Build();
        await using var scope = services.CreateAsyncScope();
        using var document = JsonDocument.Parse("""{"areaId":null,"part":"one","ownerId":null,"name":null}""");

        var answer = await ReleaseAreaEndpoints.SetAsync(
            First,
            document.RootElement,
            new DefaultHttpContext(),
            scope.ServiceProvider.GetRequiredService<ReleaseAreaService>(),
            CancellationToken.None);

        Assert.That(((ProblemResult)answer).Problem.Errors?.Keys, Is.EqualTo(new[] { "body" }));
    }
}
