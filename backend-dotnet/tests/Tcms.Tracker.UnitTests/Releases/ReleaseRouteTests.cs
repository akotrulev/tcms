using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;
using ReleaseView = Tcms.Http.Contract.Release;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>What each release, readiness and verification route answers for each outcome of its service.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class ReleaseRouteTests
{
    private const string Manage = "You do not have permission to manage this project's releases.";

    private readonly IReleaseService releases = Substitute.For<IReleaseService>();
    private readonly IReadinessService readiness = Substitute.For<IReadinessService>();
    private readonly IVerificationService verifications = Substitute.For<IVerificationService>();
    private readonly DefaultHttpContext http = new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TcmsClaims.Subject, Third.ToString())])),
    };

    private static readonly ReleaseView Stored = new(
        DateTimeOffset.UnixEpoch, null, First, Second, null, ReleaseStatus.PLANNED, null, DateTimeOffset.UnixEpoch, "2.4");

    private static TrackerGate<ReleaseOutcome> Allowed(ReleaseOutcome outcome) => new TrackerGate<ReleaseOutcome>.Allowed(outcome);

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    private static string? DetailOf(IResult result) => (result as ProblemResult)?.Problem.Detail;

    private static IReadOnlyList<string> FieldsOf(IResult result) =>
        ((ProblemResult)result).Problem.Errors?.Keys.ToList() ?? [];

    private static JsonElement Json(string body) => JsonSerializer.Deserialize<JsonElement>(body);

    private async Task<IResult> Published(TrackerGate<ReleaseOutcome> gate)
    {
        releases.PublishAsync(Third, First, Arg.Any<CancellationToken>()).Returns(gate);
        return await ReleaseEndpoints.PublishAsync(First, http, releases, CancellationToken.None);
    }

    [Test]
    public async Task Should_Answer201WithTheReleasesLocation_When_OneIsCreated()
    {
        var input = new ReleaseInput(null, null, "2.4");
        releases.CreateAsync(Third, Second, input, Arg.Any<CancellationToken>())
            .Returns(Allowed(new ReleaseOutcome.Written(Stored)));

        var answer = await ReleaseEndpoints.CreateAsync(
            Second, new ReleaseBody(" 2.4 ", null, null), http, releases, CancellationToken.None);

        Assert.That((answer as Created<ReleaseView>)?.Location, Is.EqualTo($"/api/v1/releases/{First}"));
    }

    private static IEnumerable<TestCaseData> BodilessOutcomes()
    {
        yield return new TestCaseData(new ReleaseOutcome.Deleted(), 204).SetArgDisplayNames("Deleted", "204");
        yield return new TestCaseData(new ReleaseOutcome.Stale(), 409).SetArgDisplayNames("Stale", "409");
    }

    [TestCaseSource(nameof(BodilessOutcomes))]
    public async Task Should_AnswerTheOutcomesStatus_When_TheWriteWasAllowed(object outcome, int status)
    {
        var answer = await Published(Allowed((ReleaseOutcome)outcome));

        Assert.That(StatusOf(answer), Is.EqualTo(status));
    }

    [Test]
    public async Task Should_NameTheTakenVersion_When_AnotherReleaseHasIt()
    {
        var answer = await Published(Allowed(new ReleaseOutcome.Duplicate("2.4")));

        Assert.That(DetailOf(answer), Does.Contain("already has a release called 2.4."));
    }

    [Test]
    public async Task Should_Answer400_When_TheVersionIsRefused()
    {
        var answer = await Published(Allowed(new ReleaseOutcome.Invalid(FieldErrors.One("version", "no"))));

        Assert.That(FieldsOf(answer), Is.EqualTo(new[] { "version" }));
    }

    [Test]
    public async Task Should_NameThePublishSentence_When_PublishingIsDenied()
    {
        var answer = await Published(new TrackerGate<ReleaseOutcome>.Denied());

        Assert.That(DetailOf(answer), Is.EqualTo("You do not have permission to mark a release released."));
    }

    [Test]
    public async Task Should_Answer404_When_TheReleaseIsUnreachable()
    {
        var answer = await Published(new TrackerGate<ReleaseOutcome>.Unreachable());

        Assert.That(StatusOf(answer), Is.EqualTo(404));
    }

    [Test]
    public async Task Should_NameTheManageSentence_When_DeletingIsDenied()
    {
        releases.DeleteAsync(Third, First, Arg.Any<CancellationToken>()).Returns(new TrackerGate<ReleaseOutcome>.Denied());

        var answer = await ReleaseEndpoints.DeleteAsync(First, http, releases, CancellationToken.None);

        Assert.That(DetailOf(answer), Is.EqualTo(Manage));
    }

    [Test]
    public async Task Should_TellAbsentFromNull_When_APatchIsForwarded()
    {
        releases.UpdateAsync(
                Third, First, Arg.Any<ReleaseUpdate>(),
                Arg.Is<PatchBody>(patch => patch.Has("description") && !patch.Has("version")), Arg.Any<CancellationToken>())
            .Returns(Allowed(new ReleaseOutcome.Written(Stored)));

        var answer = await ReleaseEndpoints.UpdateAsync(
            First, Json("""{"description":null}"""), http, releases, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(200));
    }

    [TestCase("""{"targetDate":"tomorrow"}""")]
    [TestCase("""[1]""")]
    public async Task Should_NameTheBody_When_APatchCannotBeRead(string body)
    {
        var answer = await ReleaseEndpoints.UpdateAsync(First, Json(body), http, releases, CancellationToken.None);

        Assert.That(FieldsOf(answer), Is.EqualTo(new[] { "body" }));
    }

    [Test]
    public async Task Should_NameTheReadSentence_When_ListingIsDenied()
    {
        releases.ListAsync(Third, First, Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<IReadOnlyList<ReleaseSummary>>.Denied());

        var answer = await ReleaseEndpoints.ListAsync(First, http, releases, CancellationToken.None);

        Assert.That(DetailOf(answer), Is.EqualTo("You do not have permission to read this project's releases."));
    }

    [Test]
    public async Task Should_Answer200_When_AReleaseIsRead()
    {
        releases.GetAsync(Third, First, Arg.Any<CancellationToken>()).Returns(new TrackerGate<ReleaseView>.Allowed(Stored));

        var answer = await ReleaseEndpoints.GetAsync(First, http, releases, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(200));
    }

    [Test]
    public async Task Should_Answer404_When_ReadinessIsAskedOfAnUnreachableRelease()
    {
        readiness.ReadinessAsync(Third, First, Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<ReleaseReadiness>.Unreachable());

        var answer = await ReadinessEndpoints.ReadinessAsync(First, http, readiness, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(404));
    }

    [Test]
    public async Task Should_NameTheIssueSentences_When_VerificationIsDenied()
    {
        verifications.ListAsync(Third, "ACME-1", Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<IReadOnlyList<IssueTestCase>>.Denied());
        verifications.ReplaceAsync(Third, "ACME-1", Arg.Any<IssueTestCasesInput>(), Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<VerificationOutcome>.Denied());

        var read = await VerificationEndpoints.ListAsync("ACME-1", http, verifications, CancellationToken.None);
        var written = await VerificationEndpoints.ReplaceAsync(
            "ACME-1", new IssueTestCasesBody(null), http, verifications, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(DetailOf(read), Is.EqualTo("You do not have permission to read this project's issues."));
            Assert.That(DetailOf(written), Is.EqualTo("You do not have permission to edit issues in this project."));
        });
    }

    [Test]
    public async Task Should_AskForTheEmptySet_When_NoCaseListIsSent()
    {
        verifications.ReplaceAsync(
                Third, "ACME-1", Arg.Is<IssueTestCasesInput>(input => input.CaseIds.Count == 0), Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<VerificationOutcome>.Allowed(new VerificationOutcome.Replaced([])));

        var answer = await VerificationEndpoints.ReplaceAsync(
            "ACME-1", new IssueTestCasesBody(null), http, verifications, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(200));
    }

    [Test]
    public async Task Should_Answer409_When_AnotherWriterLinkedFirst()
    {
        verifications.ReplaceAsync(Third, "ACME-1", Arg.Any<IssueTestCasesInput>(), Arg.Any<CancellationToken>())
            .Returns(new TrackerGate<VerificationOutcome>.Allowed(new VerificationOutcome.Stale()));

        var answer = await VerificationEndpoints.ReplaceAsync(
            "ACME-1", new IssueTestCasesBody([]), http, verifications, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(409));
    }
}
