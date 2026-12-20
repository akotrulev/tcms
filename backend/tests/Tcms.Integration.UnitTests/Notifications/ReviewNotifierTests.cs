using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Integration.Notifications;
using Tcms.Project;
using Tcms.Tenancy;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;

namespace Tcms.Integration.UnitTests.Notifications;

/// <summary>
/// The Java <c>ReviewNotifierTest</c>, extended to all six notifiers: the question each asks and what reaches the channel. The
/// dispatcher is real, over a substituted ledger and channel port.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class ReviewNotifierTests
{
    private static readonly Guid Person = new("bc000000-0000-4000-8000-000000000005");
    private static readonly Guid Team = new("bc000000-0000-4000-8000-000000000006");
    private static readonly Guid Company = new("bc000000-0000-4000-8000-000000000008");

    private readonly INotificationLedger ledger = Substitute.For<INotificationLedger>();
    private readonly INotificationChannelPort port = Substitute.For<INotificationChannelPort>();
    private readonly INotificationProjects projects = Substitute.For<INotificationProjects>();
    private readonly IReviewSubjectDirectory plans = Substitute.For<IReviewSubjectDirectory>();
    private readonly IPeopleDirectory people = Substitute.For<IPeopleDirectory>();
    private readonly ITeamDirectory teams = Substitute.For<ITeamDirectory>();
    private readonly List<RenderedNotification> sent = [];
    private readonly NotificationDispatcher dispatcher;
    private readonly ReviewSubjects subjects;
    private readonly ReviewNotices notices;

    public ReviewNotifierTests()
    {
        var company = new CompanyContext();
        company.EnterCompany(Company);
        var channel = new SubscribedChannel(Payloads.Id, "Releases", "SLACK");
        ledger.SubscribedAsync(default, default!, default, default).ReturnsForAnyArgs([channel]);
        ledger.BeginAttemptAsync(default, default, default!, default).ReturnsForAnyArgs(true);
        ledger.ResolveAsync(default, default).ReturnsForAnyArgs(new ChannelConfig(NotificationChannelKind.SLACK, "https://hooks.test/x", []));
        port.Kind.Returns(NotificationChannelKind.SLACK);
        port.DeliverAsync(Arg.Do<RenderedNotification>(sent.Add), Arg.Any<ChannelConfig>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        projects.NameOfAsync(default, default).ReturnsForAnyArgs("Online Banking");
        plans.SubjectType.Returns(ReviewSubjectType.Plan);
        plans.DescribeAsync(default, default, default).ReturnsForAnyArgs(new ReviewSubject("PLAN-7", "Release 2.4"));
        people.ResolveAsync(default, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, UserRef>
        {
            [Person] = new(null, "P. Peer", "peer@acme.test", Person),
        });
        teams.FindAsync(Company, Team, Arg.Any<CancellationToken>()).Returns(new TeamRef(Team, "Payments QA"));
        dispatcher = new(ledger, [port], company, NullLogger<NotificationDispatcher>.Instance);
        subjects = new([plans]);
        notices = new(people, teams, company);
    }

    private static OutboxMessage Message() => new(Company, "review", Payloads.Id, "ignored", "{}");

    private Task RequestAsync(Guid? user, Guid? team) =>
        new ReviewRequestedNotifier(dispatcher, projects, subjects, notices)
            .HandleAsync(Message(), Payloads.Requested(ReviewSubjectType.Plan, user, team), CancellationToken.None);

    [Test]
    public async Task Should_ResolveThePersonAndCarryTheSubject_When_APersonIsAsked()
    {
        await RequestAsync(Person, null);

        Assert.That(sent.Single().Title, Is.EqualTo("Review requested from P. Peer"));
        Assert.That(sent.Single().AsPlainText(), Does.Contain("PLAN-7 — Release 2.4"));
    }

    [Test]
    public async Task Should_ResolveTheTeam_When_ATeamIsAsked()
    {
        await RequestAsync(null, Team);

        Assert.That(sent.Single().Title, Is.EqualTo("Review requested from Payments QA"));
    }

    [Test]
    public async Task Should_KeyTheDeliveryOnTheOccurrence_When_Approved()
    {
        await new ReviewApprovedNotifier(dispatcher, projects, subjects, notices)
            .HandleAsync(Message(), Payloads.Approved(), CancellationToken.None);

        await ledger.Received(1).BeginAttemptAsync(Payloads.Id, Payloads.Id, OutboxEvents.ReviewApproved, Arg.Any<CancellationToken>());
        Assert.That(sent.Single().Title, Is.EqualTo("Test plan approved — PLAN-7 — Release 2.4"));
    }

    [Test]
    public async Task Should_SayWhoEndorsed_When_APeerEndorses()
    {
        await new ReviewEndorsedNotifier(dispatcher, projects, subjects, notices)
            .HandleAsync(Message(), Payloads.Verdict(ReviewSubjectType.Plan, submittedBy: Person), CancellationToken.None);

        await ledger.Received(1).SubscribedAsync(Payloads.Project, OutboxEvents.ReviewEndorsed, null, Arg.Any<CancellationToken>());
        Assert.That(sent.Single().Facts, Does.Contain(new NotificationFact("Submitted by", "P. Peer")));
    }

    [Test]
    public async Task Should_SayChangesWereAsked_When_APeerRequestsThem()
    {
        await new ReviewChangesRequestedNotifier(dispatcher, projects, subjects, notices)
            .HandleAsync(Message(), Payloads.Verdict(ReviewSubjectType.Plan), CancellationToken.None);

        await ledger.Received(1).SubscribedAsync(Payloads.Project, OutboxEvents.ReviewChangesRequested, null, Arg.Any<CancellationToken>());
        Assert.That(sent.Single().Title, Does.StartWith("Changes requested by "));
    }

    [Test]
    public async Task Should_FilterOnTheRunsFailures_When_ARunCompletes()
    {
        await new RunCompletedNotifier(dispatcher, projects).HandleAsync(Message(), Payloads.Run(), CancellationToken.None);

        await ledger.Received(1).SubscribedAsync(Payloads.Project, OutboxEvents.RunCompleted, 3, Arg.Any<CancellationToken>());
        Assert.That(sent.Single().Title, Is.EqualTo("RUN-14 completed — 3 failures"));
    }

    [Test]
    public async Task Should_NameTheAssignee_When_AnItemIsAssigned()
    {
        var payload = new ItemAssignedPayload(Payloads.Id, Payloads.Id, "Write the migration", Payloads.Project, Person);

        await new ItemAssignedNotifier(dispatcher, projects, notices).HandleAsync(Message(), payload, CancellationToken.None);

        await ledger.Received(1).SubscribedAsync(Payloads.Project, OutboxEvents.ItemAssigned, null, Arg.Any<CancellationToken>());
        Assert.That(sent.Single().Title, Is.EqualTo("Task assigned to P. Peer"));
    }

    [Test]
    public void Should_Refuse_When_NoModuleAnswersForTheSubjectType() =>
        Assert.ThrowsAsync<InvalidOperationException>(
            () => subjects.DescribeAsync(ReviewSubjectType.Doc, Payloads.Project, Payloads.Id, CancellationToken.None));
}
