using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist.UnitTests;

/// <summary>Asking for case suggestions on an issue (plan 047): who is answered what, and when a job is queued.</summary>
[TestFixture]
public sealed class SuggestCasesRequestTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-0000000b4711");
    private static readonly Guid Milo = Guid.Parse("0193f000-0000-7000-8000-0000000b4712");
    private static readonly Guid Job = Guid.Parse("0193f000-0000-7000-8000-0000000b4713");
    private static readonly CaseSuggestionIssue Issue =
        new(Guid.Parse("0193f000-0000-7000-8000-0000000b4714"), Project, "PAY-12");

    [Test]
    public async Task Should_QueueTheJobForTheAsker_When_AContributorAsks()
    {
        var jobs = Jobs();

        var outcome = await Service(jobs).RequestAsync(Milo, Issue, CancellationToken.None);

        Assert.That(outcome, Is.EqualTo(new CaseSuggestionRequestOutcome.Queued(Job)));
        await jobs.Received(1).EnqueueAsync(
            Arg.Is<AiJobRequest>(request => request.RequestedBy == Milo && request.SubjectId == Issue.Id),
            CancellationToken.None);
    }

    [Test]
    public async Task Should_SayTheIssueIsUnreachable_When_TheCallerCannotSeeItsProject()
    {
        var jobs = Jobs();

        var outcome = await Service(jobs, views: false, byToken: true).RequestAsync(Milo, Issue, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.TypeOf<CaseSuggestionRequestOutcome.Unreachable>());
            Assert.That(jobs.ReceivedCalls(), Is.Empty);
        });
    }

    [Test]
    public async Task Should_AskForAPerson_When_ATokenWithoutTheKeyAsks()
    {
        var jobs = Jobs();

        var outcome = await Service(jobs, contributes: false, byToken: true)
            .RequestAsync(Milo, Issue, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.TypeOf<CaseSuggestionRequestOutcome.PersonRequired>());
            Assert.That(jobs.ReceivedCalls(), Is.Empty);
        });
    }

    [Test]
    public async Task Should_Refuse_When_ThePersonMayNotContribute()
    {
        var jobs = Jobs();

        var outcome = await Service(jobs, contributes: false).RequestAsync(Milo, Issue, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.TypeOf<CaseSuggestionRequestOutcome.Denied>());
            Assert.That(jobs.ReceivedCalls(), Is.Empty);
        });
    }

    [Test]
    public async Task Should_SayAiIsOff_When_TheInstanceRunsNone()
    {
        var jobs = Jobs();

        var outcome = await Service(jobs, enabled: false).RequestAsync(Milo, Issue, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.TypeOf<CaseSuggestionRequestOutcome.AssistDisabled>());
            Assert.That(jobs.ReceivedCalls(), Is.Empty);
        });
    }

    [Test]
    public void Should_AnswerAcceptedWithTheJob_When_ItIsQueued()
    {
        var answer = CaseSuggestionRequestEndpoints.Answer(new CaseSuggestionRequestOutcome.Queued(Job));

        Assert.Multiple(() =>
        {
            Assert.That(((IStatusCodeHttpResult)answer).StatusCode, Is.EqualTo(202));
            Assert.That(((IValueHttpResult)answer).Value, Is.EqualTo(new CaseSuggestionRequest(Job)));
        });
    }

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return new TestCaseData(new CaseSuggestionRequestOutcome.PersonRequired(), 403, "person-required");
        yield return new TestCaseData(new CaseSuggestionRequestOutcome.Denied(), 403, null);
        yield return new TestCaseData(new CaseSuggestionRequestOutcome.AssistDisabled(), 409, "assist-disabled");
    }

    [TestCaseSource(nameof(Refusals))]
    public void Should_AnswerTheProblem_When_TheRequestIsRefused(object outcome, int status, string? type)
    {
        var answer = (ProblemResult)CaseSuggestionRequestEndpoints.Answer((CaseSuggestionRequestOutcome)outcome);

        Assert.Multiple(() =>
        {
            Assert.That(answer.Problem.Status, Is.EqualTo(status));
            Assert.That(answer.Problem.Type, Is.EqualTo(type ?? ProblemResults.Forbidden("x").Problem.Type));
        });
    }

    [Test]
    public void Should_AnswerNotFound_When_TheIssueIsUnreachable()
    {
        var answer = CaseSuggestionRequestEndpoints.Answer(new CaseSuggestionRequestOutcome.Unreachable());

        Assert.That(((IStatusCodeHttpResult)answer).StatusCode, Is.EqualTo(404));
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheKeyHoldsANul()
    {
        await using var provider = AssistServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var answer = await CaseSuggestionRequestEndpoints.RequestAsync(
            "PAY\0-12",
            new DefaultHttpContext(),
            scope.ServiceProvider.GetRequiredService<CaseSuggestionIssues>(),
            scope.ServiceProvider.GetRequiredService<CaseSuggestionRequestService>(),
            CancellationToken.None);

        Assert.That(((IStatusCodeHttpResult)answer).StatusCode, Is.EqualTo(404));
    }

    private static IAiJobs Jobs()
    {
        var jobs = Substitute.For<IAiJobs>();
        jobs.EnqueueAsync(Arg.Any<AiJobRequest>(), Arg.Any<CancellationToken>()).Returns(Job);
        return jobs;
    }

    private static CaseSuggestionRequestService Service(
        IAiJobs jobs, bool views = true, bool contributes = true, bool byToken = false, bool enabled = true)
    {
        var access = Substitute.For<IProjectAccess>();
        access.CanViewAsync(Milo, Project, Arg.Any<CancellationToken>()).Returns(views);
        access.CanDoAsync(Milo, Project, "project:contribute", Arg.Any<CancellationToken>()).Returns(contributes);
        var token = Substitute.For<ITokenContext>();
        token.Token.Returns(byToken ? new ApiTokenPrincipal(Guid.Empty, Guid.Empty, Milo, Guid.Empty, Project, "API") : null);
        return new CaseSuggestionRequestService(
            access, token, Options.Create(new AssistOptions { Enabled = enabled }), jobs,
            NullLogger<CaseSuggestionRequestService>.Instance);
    }
}
