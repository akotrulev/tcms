using System.Globalization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Assist.UnitTests;

/// <summary><c>requestDigest</c>'s gates, in their order, and the job it stores (plan 049).</summary>
[TestFixture]
public sealed class DigestRequestsTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-000000049201");
    private static readonly Guid Milo = Guid.Parse("0193f000-0000-7000-8000-000000049202");
    private static readonly Guid Job = Guid.Parse("0193f000-0000-7000-8000-000000049203");
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private IProjectAccess access = null!;
    private ITokenContext token = null!;
    private IAiJobs jobs = null!;
    private bool aiOn;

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
    public async Task Should_AnswerUnreachable_When_TheCompanyHasNoSuchProject()
    {
        var outcome = await AskAsync(projectKey: null, since: null);

        AssertNothingStored<DigestRequestOutcome.Unreachable>(outcome);
    }

    [Test]
    public async Task Should_AnswerUnreachableBeforeAnythingElse_When_TheCallerCannotSeeTheProject()
    {
        access.CanViewAsync(Milo, Project, Arg.Any<CancellationToken>()).Returns(false);
        GivenAToken();

        var outcome = await AskAsync("ALP", since: "2d");

        AssertNothingStored<DigestRequestOutcome.Unreachable>(outcome);
    }

    [Test]
    public async Task Should_AnswerPersonRequired_When_ATokenAsks()
    {
        GivenAToken();

        var outcome = await AskAsync("ALP", since: null);

        AssertNothingStored<DigestRequestOutcome.PersonRequired>(outcome);
    }

    [Test]
    public async Task Should_AnswerDenied_When_TheAskerMayNotContribute()
    {
        access.CanDoAsync(Milo, Project, "project:contribute", Arg.Any<CancellationToken>()).Returns(false);

        var outcome = await AskAsync("ALP", since: null);

        AssertNothingStored<DigestRequestOutcome.Denied>(outcome);
    }

    [TestCase("2d")]
    [TestCase("7D")]
    [TestCase("")]
    public async Task Should_RefuseThePeriod_When_ItIsNotOneOfTheThree(string since)
    {
        var outcome = await AskAsync("ALP", since);

        AssertNothingStored<DigestRequestOutcome.BadPeriod>(outcome);
    }

    [Test]
    public async Task Should_AnswerAssistDisabled_When_AiIsOff()
    {
        aiOn = false;

        var outcome = await AskAsync("ALP", since: null);

        AssertNothingStored<DigestRequestOutcome.AssistDisabled>(outcome);
    }

    [TestCase(null, "2026-12-10T00:00:00Z")]
    [TestCase("1d", "2026-12-16T00:00:00Z")]
    [TestCase("7d", "2026-12-10T00:00:00Z")]
    [TestCase("30d", "2026-11-17T00:00:00Z")]
    public async Task Should_StoreTheJobForThePeriodAndAnswerItsId_When_AMemberAsks(string? since, string from)
    {
        var outcome = await AskAsync("ALP", since);

        var stored = (AiJobRequest)jobs.ReceivedCalls().Single().GetArguments()[0]!;
        Assert.Multiple(() =>
        {
            Assert.That(outcome, Is.EqualTo(new DigestRequestOutcome.Queued(Job)));
            Assert.That(stored.RequestedBy, Is.EqualTo(Milo));
            Assert.That(
                DateTimeOffset.Parse(stored.Input!["periodFrom"]!.ToJsonString().Trim('"'), CultureInfo.InvariantCulture),
                Is.EqualTo(DateTimeOffset.Parse(from, CultureInfo.InvariantCulture)));
        });
    }

    private void GivenAToken() =>
        token.Token.Returns(new ApiTokenPrincipal(Job, Job, Milo, Job, Project, "API"));

    private Task<DigestRequestOutcome> AskAsync(string? projectKey, string? since) =>
        new DigestRequests(
                access, token, Options.Create(new AssistOptions { Enabled = aiOn }), jobs, new FakeTimeProvider(Now),
                NullLogger<DigestRequests>.Instance)
            .AskAsync(Milo, Project, projectKey, since, CancellationToken.None);

    private void AssertNothingStored<TOutcome>(DigestRequestOutcome outcome) => Assert.Multiple(() =>
    {
        Assert.That(outcome, Is.InstanceOf<TOutcome>());
        Assert.That(jobs.ReceivedCalls(), Is.Empty);
    });
}
