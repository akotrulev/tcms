using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>Plan 047, a new test case proposed for an issue: filed with why, decided by a person, linked when accepted.</summary>
public sealed class IssueProposalTests : StacksTest
{
    private const string AcceptedEvent = "repository.proposal_accepted";

    private Guid area;
    private IssueProposalFlow? proposals;

    private IssueProposalFlow Proposals =>
        proposals ?? throw new InvalidOperationException("SeedTheArea has not run.");

    [SetUp]
    public async Task SeedTheArea()
    {
        area = await Seed.FeatureValueAsync(
            World.Company, World.Project, null, "Payments", "payments", null, 0, false, Cancellation);
        proposals = new IssueProposalFlow(Api, World, area, Cancellation);
    }

    [Test, Category("AC2"), Category("TP-017"), Category("TC-CASEMAP-029"), Category("TC-CASEMAP-084")]
    public async Task Should_NameItsIssueAndReasonAndBeNoCase_When_ACaseIsProposedForAnIssue()
    {
        const string Title = "Staff see refunds older than 90 days";
        var issue = await Proposals.StoryAsync("Staff refund list");
        var anotherIssue = await Proposals.StoryAsync("Export refunds");
        var elsewhere = await Proposals.OtherProjectStoryAsync("Ops refund list");
        var deleted = await Proposals.DeletedStoryAsync("Dropped refund list");
        var member = new IssueProposalClient(Api, World.Member.Token);

        var filed = await Proposals.FileAsync(Title, issue);
        var read = await Proposals.ReadAsync(filed.Id);
        var listed = await Proposals.WaitingAsync(issue);
        var underAnotherIssue = await Proposals.WaitingAsync(anotherIssue);
        var material = await member.MaterialAsync(issue, HttpStatusCode.OK, Cancellation);
        var cases = await Api.Cases(World.Member.Token)
            .ListAsync(World.Project, CaseQuery.Empty, HttpStatusCode.OK, Cancellation);
        var linked = await Proposals.LinkedCaseIdsAsync(issue);

        Assert.Multiple(() =>
        {
            Assert.That(filed.IssueKey, Is.EqualTo(issue));
            Assert.That(filed.Reason, Is.EqualTo("No case covers it."));
            Assert.That(read.IssueKey, Is.EqualTo(issue));
            Assert.That(read.Reason, Is.EqualTo("No case covers it."));
            Assert.That(listed.Items.Select(row => row.Id), Is.EqualTo(new[] { filed.Id }));
            Assert.That(listed.Items.Select(row => row.IssueKey), Is.EqualTo(new[] { issue }));
            Assert.That(listed.Items.Select(row => row.Reason), Is.EqualTo(new[] { "No case covers it." }));
            Assert.That(underAnotherIssue.Items, Is.Empty);
            Assert.That(material.ProposedTitles, Is.EqualTo(new[] { Title }));
            Assert.That(cases.Total, Is.Zero);
            Assert.That(linked, Is.Empty);
        });

        var foreignIssue = await Proposals.FileRawAsync("Refund of another project", elsewhere);
        var deletedIssue = await Proposals.FileRawAsync("Refund of a deleted issue", deleted);
        var unknownIssue = await Proposals.FileRawAsync("Refund of no issue", "STK-999");
        var blankReason = await Proposals.FileRawAsync("Refund with no why", issue, "   ");
        var longReason = await Proposals.FileRawAsync("Refund with too long a why", issue, new string('r', 501));
        var longestReason = await Proposals.FileRawAsync("Refund with the longest why", issue, new string('r', 500));

        Assert.Multiple(() =>
        {
            AreaRefusal.AssertInvalid(foreignIssue, "issueKey");
            AreaRefusal.AssertInvalid(deletedIssue, "issueKey");
            AreaRefusal.AssertInvalid(unknownIssue, "issueKey");
            AreaRefusal.AssertInvalid(blankReason, "reason");
            AreaRefusal.AssertInvalid(longReason, "reason");
            Assert.That(longestReason.StatusCode, Is.EqualTo(HttpStatusCode.Created), longestReason.Content);
        });
    }

    [Test, Category("AC5"), Category("TP-018"), Category("TC-CASEMAP-030"), Category("TC-CASEMAP-073"), Category("TC-CASEMAP-074")]
    public async Task Should_LinkADraftCaseOfTheIssuesAreaOnce_When_APersonAcceptsTheProposal()
    {
        var issue = await Proposals.StoryAsync("Staff refund list");
        var first = await Proposals.FileAsync("Refund receipt is emailed", issue);
        var second = await Proposals.FileAsync("Export holds every row", issue);
        var accepter = Api.AiProposals(World.Manager.Token);

        var linkedByTheEvent = await accepter.AcceptAsync(World.Project, first.Id, HttpStatusCode.Created, Cancellation);
        await Proposals.DeliverAsync();
        var afterDelivery = await Proposals.LinkedCaseIdsAsync(issue);

        Assert.Multiple(() =>
        {
            Assert.That(linkedByTheEvent.LifecycleStatus, Is.EqualTo(LifecycleStatus.DRAFT));
            Assert.That(linkedByTheEvent.CreatedBy?.Id, Is.EqualTo(World.Manager.Id));
            Assert.That(linkedByTheEvent.ClassificationValueIds, Is.EqualTo(new[] { area }));
            Assert.That(linkedByTheEvent.SuiteId, Is.Null);
            Assert.That(afterDelivery, Is.EqualTo(new[] { linkedByTheEvent.Id }));
        });

        var addedByTheWebApp = await accepter.AcceptAsync(World.Project, second.Id, HttpStatusCode.Created, Cancellation);
        await new IssueProposalClient(Api, World.Manager.Token)
            .AddLinkedCasesAsync(issue, [addedByTheWebApp.Id], HttpStatusCode.OK, Cancellation);
        await Proposals.DeliverAsync();
        await Seed.OutboxRequeuedAsync(World.Company, AcceptedEvent, Cancellation);
        await Proposals.DeliverAsync();
        var afterBoth = await Proposals.LinkedCaseIdsAsync(issue);

        Assert.That(afterBoth, Is.EquivalentTo(new[] { linkedByTheEvent.Id, addedByTheWebApp.Id }));
    }

    [Test, Category("AC5"), Category("TP-019"), Category("TC-CASEMAP-031")]
    public async Task Should_CreateTheEditedCaseAndKeepTheFiledOne_When_APersonAcceptsAnEditedCase()
    {
        const string EditedAction = "Open Refunds, set From to 100 days ago";
        var issue = await Proposals.StoryAsync("Staff refund list");
        var filed = await Proposals.FileAsync("Filed title", issue);

        var created = await new IssueProposalClient(Api, World.Member.Token).AcceptAsync(
            World.Project, filed.Id, IssueProposalBodies.Edited("Edited title", EditedAction), HttpStatusCode.Created, Cancellation);
        var stored = await Api.Cases(World.Member.Token).GetAsync(World.Project, created.Id, HttpStatusCode.OK, Cancellation);
        var proposal = await Proposals.ReadAsync(filed.Id);
        var audit = await Access.AuditRowsAsync(World.Company, "ai_proposal.accepted", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(stored.Title, Is.EqualTo("Edited title"));
            Assert.That(stored.Steps.Select(step => step.Action), Is.EqualTo(new[] { EditedAction }));
            Assert.That(proposal.Status, Is.EqualTo("ACCEPTED"));
            Assert.That(proposal.TestCase.Title, Is.EqualTo("Filed title"));
            Assert.That(proposal.TestCase.Steps.Select(step => step.Action), Is.EqualTo(new[] { "Open Refunds" }));
            Assert.That(audit.Select(row => row.TargetIds.Single()), Is.EqualTo(new[] { filed.Id }));
            Assert.That(audit.Select(row => row.Changes.GetValueOrDefault("edited")), Is.EqualTo(new[] { "true" }));
        });
    }

    [Test, Category("AC5"), Category("AC7"), Category("TP-020"), Category("TC-CASEMAP-002"), Category("TC-CASEMAP-027")]
    public async Task Should_AnswerAlreadyProposed_When_ARejectedTitleIsProposedForTheIssueAgain()
    {
        var issue = await Proposals.StoryAsync("Staff refund list");
        var anotherIssue = await Proposals.StoryAsync("Export refunds");
        var rejected = await Proposals.FileAsync("Refunds list paginates", issue);
        var accepted = await Proposals.FileAsync("Export holds every row", issue);
        var reviewer = Api.AiProposals(World.Member.Token);
        await reviewer.RejectAsync(World.Project, rejected.Id, null, HttpStatusCode.OK, Cancellation);
        await reviewer.AcceptAsync(World.Project, accepted.Id, HttpStatusCode.Created, Cancellation);

        var again = await Proposals.FileRawAsync("  refunds list PAGINATES  ", issue);
        var acceptedAgain = await Proposals.FileAsync("Export holds every row", issue);
        var elsewhere = await Proposals.FileRawAsync("Refunds list paginates", anotherIssue);
        var waiting = await Proposals.WaitingAsync(issue);

        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(again, HttpStatusCode.Conflict, "already-proposed");
            Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.Created), elsewhere.Content);
            Assert.That(waiting.Items.Select(row => row.Id), Is.EqualTo(new[] { acceptedAgain.Id }));
        });
    }

    [Test, Category("AC6"), Category("TP-021"), Category("TC-CASEMAP-058")]
    public async Task Should_AnswerPersonRequiredAndLeaveTheProposalWaiting_When_ATokenDecides()
    {
        var issue = await Proposals.StoryAsync("Staff refund list");
        var filed = await Proposals.FileAsync("Refund receipt is emailed", issue);
        var assistant = Api.AiProposals(World.MemberAssistant.Token);
        var pipeline = Api.AiProposals(World.Ci.Token);

        var assistantAccepts = await assistant.AcceptRawAsync(World.Project, filed.Id, Cancellation);
        var assistantRejects = await assistant.RejectRawAsync(World.Project, filed.Id, null, Cancellation);
        var pipelineAccepts = await pipeline.AcceptRawAsync(World.Project, filed.Id, Cancellation);
        var pipelineRejects = await pipeline.RejectRawAsync(World.Project, filed.Id, null, Cancellation);
        var after = await Proposals.ReadAsync(filed.Id);

        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(assistantAccepts, HttpStatusCode.Forbidden, "person-required");
            AreaRefusal.AssertProblem(assistantRejects, HttpStatusCode.Forbidden, "person-required");
            AreaRefusal.AssertProblem(pipelineAccepts, HttpStatusCode.Forbidden, "person-required");
            AreaRefusal.AssertProblem(pipelineRejects, HttpStatusCode.Forbidden, "person-required");
            Assert.That(after.Status, Is.EqualTo("PENDING"));
            Assert.That(after.IssueKey, Is.EqualTo(issue));
        });
    }

    [Test, Category("AC7"), Category("TP-022"), Category("TC-CASEMAP-027"), Category("TC-CASEMAP-028")]
    public async Task Should_RefuseARepeatedAndAnEleventhProposal_When_TheyNameTheSameIssue()
    {
        var issue = await Proposals.StoryAsync("Export refunds");
        await Proposals.FileEachAsync(
            issue, "Behaviour 1", "Behaviour 2", "Behaviour 3", "Behaviour 4", "Behaviour 5",
            "Behaviour 6", "Behaviour 7", "Behaviour 8");
        var ninth = await Proposals.FileAsync("Behaviour 9", issue);

        var repeated = await Proposals.FileRawAsync("  bEHAVIOUR 1 ", issue);
        var tenth = await Proposals.FileRawAsync("Behaviour 10", issue);
        var eleventh = await Proposals.FileRawAsync("Behaviour 11", issue);
        var noIssue = await Proposals.FileRawAsync("Behaviour 1", null);
        var noIssueRepeated = await Proposals.FileRawAsync("Behaviour 1", null);
        await Api.AiProposals(World.Member.Token)
            .RejectAsync(World.Project, ninth.Id, null, HttpStatusCode.OK, Cancellation);
        var afterARejection = await Proposals.FileRawAsync("Behaviour 11", issue);
        var waiting = await Proposals.WaitingAsync(issue);

        Assert.Multiple(() =>
        {
            AreaRefusal.AssertProblem(repeated, HttpStatusCode.Conflict, "already-proposed");
            Assert.That(tenth.StatusCode, Is.EqualTo(HttpStatusCode.Created), tenth.Content);
            AreaRefusal.AssertProblem(eleventh, HttpStatusCode.Conflict, "too-many-proposals");
            Assert.That(noIssue.StatusCode, Is.EqualTo(HttpStatusCode.Created), noIssue.Content);
            Assert.That(noIssueRepeated.StatusCode, Is.EqualTo(HttpStatusCode.Created), noIssueRepeated.Content);
            Assert.That(afterARejection.StatusCode, Is.EqualTo(HttpStatusCode.Created), afterARejection.Content);
            Assert.That(waiting.Total, Is.EqualTo(10));
        });
    }

    [Test, Category("AC17"), Category("TP-023"), Category("TC-CASEMAP-067")]
    public async Task Should_ShowAndDecideNothing_When_TheProposalIsOfAnotherProjectOrCompany()
    {
        var issue = await Proposals.StoryAsync("Staff refund list");
        var otherIssue = await Proposals.OtherProjectStoryAsync("Ops refund list");
        var filed = await Proposals.FileAsync("Refund receipt is emailed", issue);
        var otherProjects = await Proposals.FileInOtherProjectAsync("Ops keeps a refund log", otherIssue);
        var ownList = await Proposals.WaitingAsync(issue);
        var outsider = new IssueProposalClient(Api, World.Outsider.Token);
        var noGrant = new IssueProposalClient(Api, World.NoGrant.Token);
        var outsiderDecides = Api.AiProposals(World.Outsider.Token);
        var noGrantDecides = Api.AiProposals(World.NoGrant.Token);
        var manager = Api.AiProposals(World.Manager.Token);

        var outsiderLists = await outsider.ListRawAsync(World.Project, issue, Cancellation);
        var outsiderReads = await outsiderDecides.GetRawAsync(World.Project, filed.Id, Cancellation);
        var outsiderAccepts = await outsiderDecides.AcceptRawAsync(World.Project, filed.Id, Cancellation);
        var outsiderRejects = await outsiderDecides.RejectRawAsync(World.Project, filed.Id, null, Cancellation);
        var outsiderOwnProject = await outsider.ListRawAsync(World.UmbraProject, issue, Cancellation);
        var noGrantLists = await noGrant.ListRawAsync(World.Project, issue, Cancellation);
        var noGrantReads = await noGrantDecides.GetRawAsync(World.Project, filed.Id, Cancellation);
        var noGrantAccepts = await noGrantDecides.AcceptRawAsync(World.Project, filed.Id, Cancellation);
        var noGrantRejects = await noGrantDecides.RejectRawAsync(World.Project, filed.Id, null, Cancellation);
        var underOtherProject = await manager.GetRawAsync(World.OtherProject, filed.Id, Cancellation);
        var otherProjectList = await new IssueProposalClient(Api, World.Member.Token)
            .ListRawAsync(World.OtherProject, issue, Cancellation);
        var after = await Proposals.ReadAsync(filed.Id);

        Assert.Multiple(() =>
        {
            Assert.That(ownList.Items.Select(row => row.IssueKey), Is.EqualTo(new[] { issue }));
            Assert.That(outsiderLists.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outsiderLists.Content);
            Assert.That(outsiderReads.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outsiderReads.Content);
            Assert.That(outsiderAccepts.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outsiderAccepts.Content);
            Assert.That(outsiderRejects.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outsiderRejects.Content);
            Assert.That(outsiderOwnProject.Content, Does.Not.Contain(filed.Id.ToString("D")));
            Assert.That(noGrantLists.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrantLists.Content);
            Assert.That(noGrantReads.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrantReads.Content);
            Assert.That(noGrantAccepts.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrantAccepts.Content);
            Assert.That(noGrantRejects.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrantRejects.Content);
            Assert.That(underOtherProject.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), underOtherProject.Content);
            Assert.That(otherProjectList.Content, Does.Not.Contain(filed.Id.ToString("D")));
            Assert.That(otherProjectList.Content, Does.Not.Contain(otherProjects.Id.ToString("D")));
            Assert.That(after.Status, Is.EqualTo("PENDING"));
        });
    }
}
