using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist.UnitTests;

/// <summary><c>requestRefinement</c>'s gates, in their order, and the job it stores (plan 048).</summary>
[TestFixture]
public sealed class RefinementRequestsTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-000000048101");
    private static readonly Guid Issue = Guid.Parse("0193f000-0000-7000-8000-000000048102");
    private static readonly Guid Milo = Guid.Parse("0193f000-0000-7000-8000-000000048103");
    private static readonly Guid Job = Guid.Parse("0193f000-0000-7000-8000-000000048104");

    private IProjectAccess access = null!;
    private ITokenContext token = null!;
    private IAiJobs jobs = null!;
    private bool aiOn;

    private static RefinableIssue Story =>
        new(Issue, Project, "ACME-12", NeedsRefinement: true, Done: false, ReleaseStatus: null, ReleaseVersion: null);

    [SetUp]
    public void SetUp()
    {
        access = Substitute.For<IProjectAccess>();
        access.CanViewAsync(Milo, Project, Arg.Any<CancellationToken>()).Returns(true);
        access.CanDoAsync(Milo, Project, "project:contribute", Arg.Any<CancellationToken>()).Returns(true);
        token = Substitute.For<ITokenContext>();
        token.Token.Returns((ApiTokenPrincipal?)null);
        jobs = Substitute.For<IAiJobs>();
        jobs.EnqueueAsync(Arg.Any<AiJobRequest>(), Arg.Any<CancellationToken>()).Returns(Job);
        aiOn = true;
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheKeyNamesNothing()
    {
        var answer = await AskAsync(null);

        AssertNothingStored(answer is NotFound);
    }

    [Test]
    public async Task Should_AnswerNotFoundBeforeAnythingElse_When_TheCallerCannotSeeTheProject()
    {
        access.CanViewAsync(Milo, Project, Arg.Any<CancellationToken>()).Returns(false);
        GivenAToken();

        var answer = await AskAsync(Story);

        AssertNothingStored(answer is NotFound);
    }

    [Test]
    public async Task Should_AnswerPersonRequired_When_ATokenAsks()
    {
        GivenAToken();

        var answer = await AskAsync(Story);

        AssertRefused(answer, 403, "person-required");
    }

    [Test]
    public async Task Should_AnswerForbidden_When_TheAskerMayNotContribute()
    {
        access.CanDoAsync(Milo, Project, "project:contribute", Arg.Any<CancellationToken>()).Returns(false);

        var answer = await AskAsync(Story);

        AssertRefused(answer, 403, "about:blank");
    }

    [TestCase(false, true, "CUT", "not-refinable")]
    [TestCase(true, true, "CUT", "issue-done")]
    [TestCase(true, false, "CUT", "release-frozen")]
    [TestCase(true, false, "CLOSED", "release-frozen")]
    public async Task Should_AnswerTheFirstBlockerThatApplies_When_TheIssueCannotBeRefined(
        bool needsRefinement, bool done, string releaseStatus, string problem)
    {
        var issue = Story with
        {
            NeedsRefinement = needsRefinement,
            Done = done,
            ReleaseStatus = releaseStatus,
            ReleaseVersion = "1.2.0",
        };
        aiOn = false;

        var answer = await AskAsync(issue);

        AssertRefused(answer, 422, problem);
    }

    [TestCase("CUT", "which is cut")]
    [TestCase("CLOSED", "which is closed")]
    public async Task Should_NameTheReleaseAndItsState_When_TheIssueIsFrozen(string releaseStatus, string said)
    {
        var answer = await AskAsync(Story with { ReleaseStatus = releaseStatus, ReleaseVersion = "1.2.0" });

        Assert.That(
            (answer as ProblemResult)?.Problem.Detail, Does.Contain("release 1.2.0").And.Contain(said));
    }

    [Test]
    public async Task Should_Accept_When_TheIssueIsInAnOpenRelease()
    {
        var answer = await AskAsync(Story with { ReleaseStatus = "OPEN", ReleaseVersion = "1.3.0" });

        Assert.That(answer, Is.InstanceOf<Accepted<RefinementRequest>>());
    }

    [Test]
    public async Task Should_RefuseTheNote_When_ItIsOverOneThousandCharacters()
    {
        var answer = await AskAsync(Story, new string('x', 1001));

        AssertRefused(answer, 400, "about:blank");
        Assert.That((answer as ProblemResult)?.Problem.Errors?.Keys, Is.EqualTo(new[] { "note" }));
    }

    [Test]
    public async Task Should_AnswerAssistDisabled_When_AiIsOff()
    {
        aiOn = false;

        var answer = await AskAsync(Story);

        AssertRefused(answer, 409, "assist-disabled");
    }

    [Test]
    public async Task Should_StoreTheJobAndAnswerItsId_When_AMemberAsks()
    {
        var answer = await AskAsync(Story, "  smaller tasks  ");

        var stored = (AiJobRequest)jobs.ReceivedCalls().Single().GetArguments()[0]!;
        Assert.Multiple(() =>
        {
            Assert.That((answer as Accepted<RefinementRequest>)?.Value, Is.EqualTo(new RefinementRequest(Job)));
            Assert.That(stored.SubjectId, Is.EqualTo(Issue));
            Assert.That(stored.SubjectKey, Is.EqualTo("ACME-12"));
            Assert.That(stored.RequestedBy, Is.EqualTo(Milo));
            Assert.That(stored.Input?["note"]?.GetValue<string>(), Is.EqualTo("smaller tasks"));
        });
    }

    [TestCase(null)]
    [TestCase("   ")]
    public async Task Should_StoreNoNote_When_NoneOrABlankOneIsSent(string? note)
    {
        await AskAsync(Story, note);

        var stored = (AiJobRequest)jobs.ReceivedCalls().Single().GetArguments()[0]!;
        Assert.That(stored.Input?.ContainsKey("note"), Is.False);
    }

    [Test]
    public async Task Should_TakeTheNote_When_ItIsOneThousandCharacters()
    {
        var answer = await AskAsync(Story, new string('x', 1000));

        Assert.That(answer, Is.InstanceOf<Accepted<RefinementRequest>>());
    }

    private void GivenAToken() =>
        token.Token.Returns(new ApiTokenPrincipal(Job, Job, Milo, Job, Project, "API"));

    private Task<IResult> AskAsync(RefinableIssue? issue, string? note = null) =>
        new RefinementRequests(
                access, token, Options.Create(new AssistOptions { Enabled = aiOn }), jobs,
                NullLogger<RefinementRequests>.Instance)
            .AskAsync(Milo, issue, note, CancellationToken.None);

    private void AssertRefused(IResult answer, int status, string type)
    {
        var problem = (answer as ProblemResult)?.Problem;
        Assert.Multiple(() =>
        {
            Assert.That(problem?.Status, Is.EqualTo(status));
            Assert.That(problem?.Type, Is.EqualTo(type));
            Assert.That(jobs.ReceivedCalls(), Is.Empty);
        });
    }

    private void AssertNothingStored(bool notFound) => Assert.Multiple(() =>
    {
        Assert.That(notFound, Is.True);
        Assert.That(jobs.ReceivedCalls(), Is.Empty);
    });
}
