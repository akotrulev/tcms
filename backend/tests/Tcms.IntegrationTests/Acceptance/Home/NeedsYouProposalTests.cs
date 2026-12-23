using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.CaseMapping;
using Tcms.IntegrationTests.Acceptance.Refinement;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// Plan 049 Q2: the proposal, review and AI-work kinds of <c>getNeedsYou</c> (AC8–AC11, and AC12 for them). Each test reads
/// only its own kind, so an item another kind raises from the same arrangement does not decide it. Expected values are the
/// literals of <c>docs/test-cases/049-what-happened.md</c> (TC-HOME-022–029, W-AI).
/// </summary>
[TestFixture]
public sealed class NeedsYouProposalTests : ProposalNeedsTest
{
    private const string Question = "What happens to a row whose invoice number already exists?";

    // ---- AREA_PROPOSED ----

    [Test, Category("AC8"), Category("TP-020")]
    public async Task Should_ListEachProposedAreaForEveryManager_AndForNoMember()
    {
        await ProposalProposeAreasAsync("Refunds", "Exports");

        var mara = await ProposalItemsAsync(World.Mara, NeedsYouKind.AREA_PROPOSED);
        var max = await ProposalItemsAsync(World.Max, NeedsYouKind.AREA_PROPOSED);
        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.AREA_PROPOSED);
        var milo = await ProposalItemsAsync(World.Milo, NeedsYouKind.AREA_PROPOSED);

        Assert.Multiple(() =>
        {
            Assert.That(mara.Select(item => item.Owner), Is.EqualTo(new[] { NeedsYouOwner.YOU, NeedsYouOwner.YOU }), "Mara");
            Assert.That(max.Select(item => item.Owner), Is.EqualTo(new[] { NeedsYouOwner.YOU, NeedsYouOwner.YOU }), "Max");
            Assert.That(nora, Is.Empty, "Nora");
            Assert.That(milo, Is.Empty, "Milo");
            foreach (var item in mara)
            {
                ProposalAssertShape(item, World.Alpha, AlphaKey);
                Assert.That(item.Count, Is.EqualTo(1), "count");
                Assert.That(item.IssueKey, Is.Null, "issueKey");
                Assert.That(item.ReviewId, Is.Null, "reviewId");
                Assert.That(item.WaitingReason, Is.Null, "waitingReason");
            }
        });
    }

    [Test, Category("AC8"), Category("TP-020")]
    public async Task Should_ListOneItem_When_TwoIssuesProposeTheSameAreaInAnotherCase()
    {
        await ProposalProposeAreasAsync("Refunds", "refunds");

        var items = await ProposalItemsAsync(World.Mara, NeedsYouKind.AREA_PROPOSED);

        Assert.That(items.Select(item => item.Owner), Is.EqualTo(new[] { NeedsYouOwner.YOU }));
    }

    [Test, Category("AC8"), Category("AC12"), Category("TP-020")]
    public async Task Should_DropAProposedArea_When_AManagerAcceptsOrDismissesIt()
    {
        await ProposalProposeAreasAsync("Refunds", "Exports");
        var before = await ProposalItemsAsync(World.Max, NeedsYouKind.AREA_PROPOSED);
        var sorting = await ProposalSortingAsync(World.Mara);

        await sorting.AcceptAsync(World.Alpha, new CaseBody().With("name", "Refunds"), Cancellation);
        var accepted = await ProposalItemsAsync(World.Max, NeedsYouKind.AREA_PROPOSED);
        var dismissed = await sorting.DismissRawAsync(World.Alpha, "Exports", Cancellation);
        var after = await ProposalItemsAsync(World.Max, NeedsYouKind.AREA_PROPOSED);

        Assert.That((int)dismissed.StatusCode, Is.InRange(200, 299), dismissed.Content);
        Assert.Multiple(() =>
        {
            Assert.That(before, Has.Count.EqualTo(2), "both proposed");
            Assert.That(accepted, Has.Count.EqualTo(1), "one accepted");
            Assert.That(after, Is.Empty, "the other dismissed");
        });
    }

    // ---- REFINEMENT_ITEMS ----

    [Test, Category("AC9"), Category("TP-021")]
    public async Task Should_ListProposedCriteriaAsYours_ForWhoeverAskedForThem()
    {
        var key = await ProposalFileAsync("Story", "Import supplier invoices");
        await ProposalAskedRoundAsync(Nora, key, Criteria("A CSV upload creates one invoice per row", "A bad row is reported"));

        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.REFINEMENT_ITEMS);
        var milo = await ProposalItemsAsync(World.Milo, NeedsYouKind.REFINEMENT_ITEMS);
        var mara = await ProposalItemsAsync(World.Mara, NeedsYouKind.REFINEMENT_ITEMS);

        Assert.That(nora, Has.Count.EqualTo(1), "one item per issue");
        Assert.Multiple(() =>
        {
            ProposalAssertShape(nora[0], World.Alpha, AlphaKey);
            Assert.That(nora[0].Owner, Is.EqualTo(NeedsYouOwner.YOU), "owner");
            Assert.That(nora[0].IssueKey, Is.EqualTo(key), "issueKey");
            Assert.That(nora[0].Title, Is.EqualTo("Import supplier invoices"), "title");
            Assert.That(milo, Is.Empty, "Milo");
            Assert.That(mara, Is.Empty, "Mara");
        });
    }

    [Test, Category("AC9"), Category("TP-021")]
    public async Task Should_GiveTheItemToTheAskerOfTheLatestRound()
    {
        var key = await ProposalFileAsync("Story", "Import supplier invoices");
        await ProposalAskedRoundAsync(Nora, key, Criteria("A CSV upload creates one invoice per row"));
        Host.Time.Advance(TimeSpan.FromMinutes(1));
        await ProposalAskedRoundAsync(World.Milo, key, Criteria("A row with no amount is reported"));

        var milo = await ProposalIssueItemsAsync(World.Milo, NeedsYouKind.REFINEMENT_ITEMS);
        var nora = await ProposalIssueItemsAsync(Nora, NeedsYouKind.REFINEMENT_ITEMS);

        Assert.Multiple(() =>
        {
            Assert.That(milo, Is.EqualTo(new[] { ((string?)key, NeedsYouOwner.YOU) }), "Milo");
            Assert.That(nora, Is.Empty, "Nora");
        });
    }

    [Test, Category("AC9"), Category("TP-021")]
    public async Task Should_ListAServerAgentsProposalForAnyone()
    {
        var key = await ProposalFileAsync("Story", "Export invoices to accounting");
        await ProposalServerAgentRoundAsync(key, Criteria("The export holds one line per invoice"));

        var nora = await ProposalIssueItemsAsync(Nora, NeedsYouKind.REFINEMENT_ITEMS);
        var milo = await ProposalIssueItemsAsync(World.Milo, NeedsYouKind.REFINEMENT_ITEMS);
        var mara = await ProposalIssueItemsAsync(World.Mara, NeedsYouKind.REFINEMENT_ITEMS);

        var anyone = new[] { ((string?)key, NeedsYouOwner.ANYONE) };
        Assert.Multiple(() =>
        {
            Assert.That(nora, Is.EqualTo(anyone), "Nora");
            Assert.That(milo, Is.EqualTo(anyone), "Milo");
            Assert.That(mara, Is.EqualTo(anyone), "Mara");
        });
    }

    [Test, Category("AC9"), Category("AC12"), Category("TP-021")]
    public async Task Should_DropTheItem_Only_When_EveryProposedCriterionIsDecided()
    {
        var key = await ProposalFileAsync("Story", "Import supplier invoices");
        await ProposalAskedRoundAsync(Nora, key, Criteria("A CSV upload creates one invoice per row", "A bad row is reported"));
        var client = new RequestClient(Ai, await SessionAsync(Nora));
        var waiting = (await client.ReadAsync(key, Cancellation)).Waiting.Select(item => item.Id).ToList();
        Assert.That(waiting, Has.Count.EqualTo(2), "arranging two proposed criteria");

        await client.AcceptAsync(key, waiting[0], Cancellation);
        var oneLeft = await ProposalIssueItemsAsync(Nora, NeedsYouKind.REFINEMENT_ITEMS);
        await client.RejectAsync(key, waiting[1], Cancellation);
        var none = await ProposalItemsAsync(Nora, NeedsYouKind.REFINEMENT_ITEMS);

        Assert.Multiple(() =>
        {
            Assert.That(oneLeft, Is.EqualTo(new[] { ((string?)key, NeedsYouOwner.YOU) }), "one still waits");
            Assert.That(none, Is.Empty, "all decided");
        });
    }

    // ---- REFINEMENT_QUESTION ----

    [Test, Category("AC9"), Category("AC12"), Category("TP-022")]
    public async Task Should_KeepAQuestionListed_Until_APersonCommentsAfterIt()
    {
        var key = await ProposalFileAsync("Story", "Import supplier invoices");
        await Ai.Issues(await SessionAsync(World.Milo)).CommentAsync(key, "Amounts are in euros.", Cancellation);
        Host.Time.Advance(TimeSpan.FromMinutes(1));
        await ProposalAskedRoundAsync(Nora, key, Questioned("A CSV upload creates one invoice per row"));
        var asked = await ProposalItemsAsync(Nora, NeedsYouKind.REFINEMENT_QUESTION);
        var milo = await ProposalItemsAsync(World.Milo, NeedsYouKind.REFINEMENT_QUESTION);

        Host.Time.Advance(TimeSpan.FromMinutes(1));
        await Ai.Issues(await ProposalAssistantAsync(Nora)).CommentAsync(key, "The assistant's guess: it is skipped.", Cancellation);
        var afterAssistant = await ProposalIssueItemsAsync(Nora, NeedsYouKind.REFINEMENT_QUESTION);

        Host.Time.Advance(TimeSpan.FromMinutes(1));
        await Ai.Issues(await SessionAsync(World.Milo)).CommentAsync(key, "A duplicate is refused.", Cancellation);
        var afterPerson = await ProposalItemsAsync(Nora, NeedsYouKind.REFINEMENT_QUESTION);
        var proposed = await ProposalIssueItemsAsync(Nora, NeedsYouKind.REFINEMENT_ITEMS);

        Assert.That(asked, Has.Count.EqualTo(1), "the comment before the round does not answer it");
        Assert.Multiple(() =>
        {
            ProposalAssertShape(asked[0], World.Alpha, AlphaKey);
            Assert.That(asked[0].Owner, Is.EqualTo(NeedsYouOwner.YOU), "owner");
            Assert.That(asked[0].IssueKey, Is.EqualTo(key), "issueKey");
            Assert.That(asked[0].Title, Is.EqualTo("Import supplier invoices"), "title");
            Assert.That(milo, Is.Empty, "another person's round");
            Assert.That(afterAssistant, Is.EqualTo(new[] { ((string?)key, NeedsYouOwner.YOU) }), "a token's comment");
            Assert.That(afterPerson, Is.Empty, "a person's comment");
            Assert.That(proposed, Is.EqualTo(new[] { ((string?)key, NeedsYouOwner.YOU) }), "the criteria still wait");
        });
    }

    [Test, Category("AC9"), Category("AC12"), Category("TP-022")]
    public async Task Should_ListAServerAgentsQuestionForAnyone_Until_APersonComments()
    {
        var key = await ProposalFileAsync("Story", "Export invoices to accounting");
        await ProposalServerAgentRoundAsync(key, Questioned("The export holds one line per invoice"));
        var nora = await ProposalIssueItemsAsync(Nora, NeedsYouKind.REFINEMENT_QUESTION);
        var mara = await ProposalIssueItemsAsync(World.Mara, NeedsYouKind.REFINEMENT_QUESTION);

        Host.Time.Advance(TimeSpan.FromMinutes(1));
        await Ai.Issues(await SessionAsync(World.Milo)).CommentAsync(key, "A duplicate is refused.", Cancellation);
        var after = await ProposalItemsAsync(Nora, NeedsYouKind.REFINEMENT_QUESTION);

        var anyone = new[] { ((string?)key, NeedsYouOwner.ANYONE) };
        Assert.Multiple(() =>
        {
            Assert.That(nora, Is.EqualTo(anyone), "Nora");
            Assert.That(mara, Is.EqualTo(anyone), "Mara");
            Assert.That(after, Is.Empty, "answered");
        });
    }

    [Test, Category("AC9"), Category("AC12"), Category("TP-022")]
    public async Task Should_DropTheQuestion_When_ALaterRoundAsksNone()
    {
        var key = await ProposalFileAsync("Story", "Import supplier invoices");
        await ProposalAskedRoundAsync(Nora, key, Questioned("A CSV upload creates one invoice per row"));
        var before = await ProposalIssueItemsAsync(Nora, NeedsYouKind.REFINEMENT_QUESTION);

        Host.Time.Advance(TimeSpan.FromMinutes(1));
        await ProposalAskedRoundAsync(Nora, key, Criteria("A row with no amount is reported"));
        var after = await ProposalItemsAsync(Nora, NeedsYouKind.REFINEMENT_QUESTION);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(new[] { ((string?)key, NeedsYouOwner.YOU) }), "asked");
            Assert.That(after, Is.Empty, "the latest round has no question");
        });
    }

    // ---- CASE_REVIEW ----

    [Test, Category("AC10"), Category("TP-023")]
    public async Task Should_GiveCasesToThePartsOwnerInACutRelease_ElseToTheAssignee()
    {
        var released = await ProposalFileAsync("Task", "Refund a card payment", assignee: World.Milo);
        await ProposalCutWithOwnerAsync(released, Nora);
        var assigned = await ProposalFileAsync("Task", "Show the refund receipt", assignee: Nora);
        var nobodys = await ProposalFileAsync("Task", "Export refunds");
        foreach (var key in new[] { released, assigned, nobodys })
        {
            await ProposalSuggestCaseAsync(Nora, key);
            await ProposalProposeCaseAsync(Nora, key);
        }

        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.CASE_REVIEW);
        var milo = await ProposalIssueItemsAsync(World.Milo, NeedsYouKind.CASE_REVIEW);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Select(item => (item.IssueKey, item.Owner, item.Title)),
                Is.EquivalentTo(new[]
                {
                    ((string?)released, NeedsYouOwner.YOU, "Refund a card payment"),
                    ((string?)assigned, NeedsYouOwner.YOU, "Show the refund receipt"),
                    ((string?)nobodys, NeedsYouOwner.ANYONE, "Export refunds"),
                }),
                "Nora: one item per issue");
            Assert.That(milo, Is.EqualTo(new[] { ((string?)nobodys, NeedsYouOwner.ANYONE) }), "Milo");
            foreach (var item in nora)
            {
                ProposalAssertShape(item, World.Alpha, AlphaKey);
            }
        });
    }

    [Test, Category("AC10"), Category("TP-023")]
    public async Task Should_ListAnIssue_When_ItHasOnlyASuggestionOrOnlyAProposal()
    {
        var suggested = await ProposalFileAsync("Task", "Refund a card payment", assignee: Nora);
        var proposed = await ProposalFileAsync("Task", "Show the refund receipt", assignee: Nora);
        await ProposalSuggestCaseAsync(Nora, suggested);
        await ProposalProposeCaseAsync(Nora, proposed);

        var nora = await ProposalIssueItemsAsync(Nora, NeedsYouKind.CASE_REVIEW);

        Assert.That(
            nora,
            Is.EquivalentTo(new[] { ((string?)suggested, NeedsYouOwner.YOU), ((string?)proposed, NeedsYouOwner.YOU) }));
    }

    [Test, Category("AC10"), Category("AC12"), Category("TP-023")]
    public async Task Should_DropAnIssue_Only_When_EverySuggestedAndProposedCaseIsDecided()
    {
        var key = await ProposalFileAsync("Task", "Refund a card payment", assignee: Nora);
        await ProposalSuggestCaseAsync(Nora, key);
        var proposalId = await ProposalProposeCaseAsync(Nora, key);
        var suggestions = new SuggestClient(Ai, await SessionAsync(Nora));
        var suggestionId = (await suggestions.ListAsync(key, Cancellation)).Single().Id;

        await suggestions.AcceptAsync(key, suggestionId, Cancellation);
        var oneLeft = await ProposalIssueItemsAsync(Nora, NeedsYouKind.CASE_REVIEW);
        await ProposalRejectCaseAsync(Nora, proposalId);
        var none = await ProposalItemsAsync(Nora, NeedsYouKind.CASE_REVIEW);

        Assert.Multiple(() =>
        {
            Assert.That(oneLeft, Is.EqualTo(new[] { ((string?)key, NeedsYouOwner.YOU) }), "the proposal still waits");
            Assert.That(none, Is.Empty, "all decided");
        });
    }

    // ---- CASE_PROPOSAL ----

    [Test, Category("AC10"), Category("AC12"), Category("TP-024")]
    public async Task Should_ListProposalsTiedToNoIssueAsOneItemForAnyone_WithTheirCount()
    {
        var key = await ProposalFileAsync("Task", "Refund a card payment", assignee: Nora);
        var untied = new List<Guid>();
        foreach (var number in new[] { 1, 2, 3 })
        {
            untied.Add(await ProposalProposeUntiedAsync(Nora, World.Alpha, $"Untied case {number}"));
        }

        await ProposalProposeCaseAsync(Nora, key);

        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.CASE_PROPOSAL);
        var milo = await ProposalItemsAsync(World.Milo, NeedsYouKind.CASE_PROPOSAL);
        var mara = await ProposalItemsAsync(World.Mara, NeedsYouKind.CASE_PROPOSAL);
        await ProposalRejectCaseAsync(Nora, untied[0]);
        await ProposalRejectCaseAsync(Nora, untied[1]);
        var oneLeft = await ProposalItemsAsync(Nora, NeedsYouKind.CASE_PROPOSAL);
        await ProposalRejectCaseAsync(Nora, untied[2]);
        var none = await ProposalItemsAsync(Nora, NeedsYouKind.CASE_PROPOSAL);

        Assert.That(nora, Has.Count.EqualTo(1), "one item per project");
        Assert.Multiple(() =>
        {
            ProposalAssertShape(nora[0], World.Alpha, AlphaKey);
            Assert.That(nora[0].Owner, Is.EqualTo(NeedsYouOwner.ANYONE), "owner");
            Assert.That(nora[0].Count, Is.EqualTo(3), "count, the proposal tied to an issue left out");
            Assert.That(nora[0].IssueKey, Is.Null, "issueKey");
            Assert.That(milo.Select(item => (item.Owner, item.Count)), Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, 3) }), "Milo");
            Assert.That(mara.Select(item => (item.Owner, item.Count)), Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, 3) }), "Mara");
            Assert.That(oneLeft.Select(item => item.Count), Is.EqualTo(new[] { 1 }), "two decided");
            Assert.That(none, Is.Empty, "all decided");
        });
    }

    [Test, Category("AC10"), Category("TP-024")]
    public async Task Should_ListOneProposalItemPerProject_OfTheProjectsTheReaderOpens()
    {
        await ProposalProposeUntiedAsync(World.Bo, World.Alpha, "Alpha case 1");
        await ProposalProposeUntiedAsync(World.Bo, World.Alpha, "Alpha case 2");
        await ProposalProposeUntiedAsync(World.Bo, World.Beta, "Beta case 1");

        var bo = await ProposalItemsAsync(World.Bo, NeedsYouKind.CASE_PROPOSAL);
        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.CASE_PROPOSAL);

        Assert.Multiple(() =>
        {
            Assert.That(
                bo.Select(item => (item.ProjectId, item.Count)),
                Is.EquivalentTo(new[] { (World.Alpha, 2), (World.Beta, 1) }),
                "Bo");
            Assert.That(nora.Select(item => (item.ProjectId, item.Count)), Is.EqualTo(new[] { (World.Alpha, 2) }), "Nora");
        });
    }

    // ---- REVIEW_REQUESTED ----

    [Test, Category("AC10"), Category("AC12"), Category("TP-025")]
    public async Task Should_ListARequestedReviewForThePersonAskedAndEachMemberOfATeamAsked()
    {
        await ProposalEnablePlanReviewsAsync();
        var mara = await SessionAsync(World.Mara);
        var teams = Ai.Teams(await SessionAsync(World.Ada));
        var team = await teams.CreateAsync(new TeamInput(null, "Testers", null), HttpStatusCode.Created, Cancellation);
        await teams.PutMemberAsync(team.Id, Nora, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);
        await teams.PutMemberAsync(team.Id, World.Milo, new TeamMemberInput(false), HttpStatusCode.OK, Cancellation);
        var flow = new ReviewFlow(Ai, World.Alpha, Ids, Cancellation);
        var forNora = await flow.PlanAsync(mara, "Release 2.4 regression");
        await flow.MovePlanAsync(mara, forNora, PlanStatusInputStatus.IN_REVIEW);
        var forTeam = await flow.PlanAsync(mara, "Release 2.5 regression");
        await flow.MovePlanAsync(mara, forTeam, PlanStatusInputStatus.IN_REVIEW);
        var r1 = (await flow.OnlyReviewAsync(mara, ReviewSubjectType.PLAN, forNora)).Id;
        var r2 = (await flow.OnlyReviewAsync(mara, ReviewSubjectType.PLAN, forTeam)).Id;
        await Ai.Reviews(mara).AssignAsync(World.Alpha, r1, new ReviewAssignmentInput(null, Nora), HttpStatusCode.Created, Cancellation);
        await Ai.Reviews(mara).AssignAsync(World.Alpha, r2, new ReviewAssignmentInput(team.Id, null), HttpStatusCode.Created, Cancellation);

        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.REVIEW_REQUESTED);
        var milo = await ProposalItemsAsync(World.Milo, NeedsYouKind.REVIEW_REQUESTED);
        var asker = await ProposalItemsAsync(World.Mara, NeedsYouKind.REVIEW_REQUESTED);
        var max = await ProposalItemsAsync(World.Max, NeedsYouKind.REVIEW_REQUESTED);
        // The submitter may not approve their own plan, so the other Manager decides.
        var decider = await SessionAsync(World.Max);
        await flow.MovePlanAsync(decider, forNora, PlanStatusInputStatus.APPROVED);
        await flow.MovePlanAsync(decider, forTeam, PlanStatusInputStatus.APPROVED);
        var noraAfter = await ProposalItemsAsync(Nora, NeedsYouKind.REVIEW_REQUESTED);
        var miloAfter = await ProposalItemsAsync(World.Milo, NeedsYouKind.REVIEW_REQUESTED);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Select(item => (item.ReviewId, item.Owner)),
                Is.EquivalentTo(new[] { ((Guid?)r1, NeedsYouOwner.YOU), ((Guid?)r2, NeedsYouOwner.YOU) }),
                "Nora");
            Assert.That(
                milo.Select(item => (item.ReviewId, item.Owner)),
                Is.EqualTo(new[] { ((Guid?)r2, NeedsYouOwner.YOU) }),
                "Milo");
            Assert.That(asker, Is.Empty, "Mara asked for them and was asked nothing");
            Assert.That(max, Is.Empty, "Max");
            Assert.That(noraAfter, Is.Empty, "Nora after the decision");
            Assert.That(miloAfter, Is.Empty, "Milo after the decision");
            foreach (var item in nora)
            {
                ProposalAssertShape(item, World.Alpha, AlphaKey);
            }
        });
    }

    // ---- AI_WAITING ----

    // W-AI, one case per reason of plan 039: who sees the one item, as whose, and that it goes with its cause.
    [Category("AC11"), Category("AC12"), Category("TP-026")]
    [TestCase(AiJobWaitingReason.NEEDS_A_PERSON, NeedsYouOwner.YOU, null, null)]
    [TestCase(AiJobWaitingReason.NO_SERVER_AGENT, NeedsYouOwner.ANYONE, NeedsYouOwner.ANYONE, NeedsYouOwner.ANYONE)]
    [TestCase(AiJobWaitingReason.SERVER_AGENT_OFF, NeedsYouOwner.ANYONE, NeedsYouOwner.ANYONE, NeedsYouOwner.ANYONE)]
    [TestCase(AiJobWaitingReason.KEY_REFUSED, NeedsYouOwner.ANYONE, NeedsYouOwner.ANYONE, NeedsYouOwner.YOU)]
    [TestCase(AiJobWaitingReason.BUDGET_SPENT, NeedsYouOwner.ANYONE, NeedsYouOwner.ANYONE, NeedsYouOwner.YOU)]
    public async Task Should_ListWaitingAiWorkOncePerReason_OwnedAsTheReasonSays(
        AiJobWaitingReason reason, NeedsYouOwner? nora, NeedsYouOwner? milo, NeedsYouOwner? managers)
    {
        await CauseAsync(reason);
        var older = await WaitingJobAsync(reason, ProposalAt(16, 8, 50));
        var newer = await WaitingJobAsync(reason, ProposalAt(16, 8, 59));

        var seen = await WaitingSeenAsync();
        await RemoveCauseAsync(reason, older, newer);
        var after = await WaitingSeenAsync();

        Assert.Multiple(() =>
        {
            foreach (var (who, items, owner) in new[]
                     {
                         ("Nora", seen.Nora, nora), ("Milo", seen.Milo, milo), ("Mara", seen.Mara, managers), ("Max", seen.Max, managers),
                     })
            {
                Assert.That(items.Select(item => item.Owner), Is.EqualTo(Listed(owner)), who);
                foreach (var item in items)
                {
                    ProposalAssertShape(item, World.Alpha, AlphaKey);
                    Assert.That(item.WaitingReason, Is.EqualTo(reason), $"{who} waitingReason");
                    Assert.That(item.Count, Is.EqualTo(2), $"{who} count");
                    Assert.That(item.Since, Is.EqualTo(ProposalAt(16, 8, 50)), $"{who} since");
                    Assert.That(item.IssueKey, Is.Null, $"{who} issueKey");
                }
            }

            Assert.That(after.Nora, Is.Empty, "Nora after");
            Assert.That(after.Milo, Is.Empty, "Milo after");
            Assert.That(after.Mara, Is.Empty, "Mara after");
            Assert.That(after.Max, Is.Empty, "Max after");
        });
    }

    [Test, Category("AC11"), Category("AC12"), Category("TP-026")]
    public async Task Should_CountOnlyTheJobsStillWaiting_When_OneIsCancelled()
    {
        var older = await ProposalAgentJobAsync(World.Alpha, null, ProposalAt(16, 8, 50));
        await ProposalAgentJobAsync(World.Alpha, null, ProposalAt(16, 8, 59));

        await ProposalCancelJobAsync(Nora, older);
        var items = await ProposalItemsAsync(Nora, NeedsYouKind.AI_WAITING);

        Assert.That(
            items.Select(item => (item.WaitingReason, item.Count, item.Since)),
            Is.EqualTo(new[] { ((AiJobWaitingReason?)AiJobWaitingReason.NO_SERVER_AGENT, 1, ProposalAt(16, 8, 59)) }));
    }

    [Test, Category("AC11"), Category("TP-026")]
    public async Task Should_ListOneWaitingItemPerProjectAndReason_OfTheProjectsTheReaderOpens()
    {
        await ProposalAgentJobAsync(World.Alpha, null, ProposalAt(16, 8, 50));
        await ProposalAgentJobAsync(World.Alpha, null, ProposalAt(16, 8, 51));
        await ProposalPersonJobAsync(World.Alpha, Nora, ProposalAt(16, 8, 52));
        await ProposalAgentJobAsync(World.Beta, null, ProposalAt(16, 8, 53));
        await ProposalAgentJobAsync(World.UmbraProject, null, ProposalAt(16, 8, 54));

        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.AI_WAITING);
        var bo = await ProposalItemsAsync(World.Bo, NeedsYouKind.AI_WAITING);
        var nina = await ProposalHomeAsync(World.Nina);

        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Select(item => (item.ProjectId, item.WaitingReason, item.Count)),
                Is.EquivalentTo(new[]
                {
                    (World.Alpha, (AiJobWaitingReason?)AiJobWaitingReason.NO_SERVER_AGENT, 2),
                    (World.Alpha, (AiJobWaitingReason?)AiJobWaitingReason.NEEDS_A_PERSON, 1),
                }),
                "Nora");
            Assert.That(
                bo.Select(item => (item.ProjectId, item.WaitingReason, item.Count)),
                Is.EquivalentTo(new[]
                {
                    (World.Alpha, (AiJobWaitingReason?)AiJobWaitingReason.NO_SERVER_AGENT, 2),
                    (World.Beta, (AiJobWaitingReason?)AiJobWaitingReason.NO_SERVER_AGENT, 1),
                }),
                "Bo");
            Assert.That(nina.Items, Is.Empty, "no project");
        });
    }

    [Test, Category("AC11"), Category("TP-026")]
    public async Task Should_NotListAQueuedRunningOrEndedJobAsWaiting()
    {
        await SaveAgentAsync(World.Alpha);
        await ProposalAgentJobAsync(World.Alpha, null, ProposalAt(16, 8, 50));
        await JobAsync(World.Alpha, Due() with { Status = "RUNNING", LeaseUntil = Now.AddMinutes(10), Unattended = false, RequestedBy = Nora });
        await JobAsync(World.Alpha, Due() with { Status = "DONE", Unattended = false, RequestedBy = Nora });
        await JobAsync(World.Alpha, Due() with { Status = "CANCELLED", Unattended = false, RequestedBy = Nora });
        await ProposalPersonJobAsync(World.Alpha, Nora, ProposalAt(16, 8, 58));

        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.AI_WAITING);

        Assert.That(
            nora.Select(item => (item.WaitingReason, item.Count)),
            Is.EqualTo(new[] { ((AiJobWaitingReason?)AiJobWaitingReason.NEEDS_A_PERSON, 1) }));
    }

    // TP-040: the AI work list is the screen the item links to, so both must read the same jobs the same way (D6).
    [Test, Category("AC11"), Category("TP-040")]
    public async Task Should_AgreeWithTheAiWorkList_OnEachReasonsCountAndEachFailedJob()
    {
        await Seed.ProjectGrantAsync(World.Company, RoleIds.Member, Nora, World.Beta, Cancellation);
        await SaveAgentAsync(World.Alpha, enabled: false, budget: 1_000);
        await SpentAsync(World.Alpha, 1_000);
        await ProposalAgentJobAsync(World.Alpha, null, ProposalAt(16, 8, 40));
        await ProposalAgentJobAsync(World.Alpha, World.Milo, ProposalAt(16, 8, 41));
        await ProposalPersonJobAsync(World.Alpha, Nora, ProposalAt(16, 8, 42));
        await ProposalPersonJobAsync(World.Alpha, Nora, ProposalAt(16, 8, 43));
        await ProposalPersonJobAsync(World.Alpha, World.Milo, ProposalAt(16, 8, 44));
        await ProposalFailedJobAsync(World.Alpha, Nora, ProposalAt(16, 8, 45));
        await ProposalFailedJobAsync(World.Alpha, null, ProposalAt(16, 8, 46));
        await ProposalFailedJobAsync(World.Alpha, World.Milo, ProposalAt(16, 8, 47));
        await JobAsync(World.Alpha, Due() with { Status = "RUNNING", LeaseUntil = Now.AddMinutes(10) });
        await JobAsync(World.Alpha, Due() with { Status = "CANCELLED" });
        await ProposalAgentJobAsync(World.Beta, null, ProposalAt(16, 8, 48));
        await ProposalFailedJobAsync(World.Beta, null, ProposalAt(16, 8, 49));

        var home = (await ProposalHomeAsync(Nora)).Items;
        var listedWaiting = new List<(Guid Project, AiJobWaitingReason? Reason, int Count)>();
        var listedFailed = new List<(Guid Project, NeedsYouOwner Owner)>();
        foreach (var project in new[] { World.Alpha, World.Beta })
        {
            var jobs = (await Ai.AiJobs(await SessionAsync(Nora)).ListAsync(project, Cancellation, ("size", "100"))).Items;
            listedWaiting.AddRange(jobs
                .Where(job => job.State == AiJobState.WAITING
                              && (job.WaitingReason != AiJobWaitingReason.NEEDS_A_PERSON || job.RequestedBy?.Id == Nora))
                .GroupBy(job => job.WaitingReason)
                .Select(group => (project, group.Key, group.Count())));
            listedFailed.AddRange(jobs
                .Where(job => job.State == AiJobState.FAILED && (job.RequestedBy is null || job.RequestedBy.Id == Nora))
                .Select(job => (project, job.RequestedBy is null ? NeedsYouOwner.ANYONE : NeedsYouOwner.YOU)));
        }

        var waiting = home.Where(item => item.Kind == NeedsYouKind.AI_WAITING)
            .Select(item => (item.ProjectId, item.WaitingReason, item.Count))
            .ToList();
        var failed = home.Where(item => item.Kind == NeedsYouKind.AI_FAILED)
            .Select(item => (item.ProjectId, item.Owner))
            .ToList();
        Assert.Multiple(() =>
        {
            Assert.That(
                waiting,
                Is.EquivalentTo(new[]
                {
                    (World.Alpha, (AiJobWaitingReason?)AiJobWaitingReason.SERVER_AGENT_OFF, 2),
                    (World.Alpha, (AiJobWaitingReason?)AiJobWaitingReason.NEEDS_A_PERSON, 2),
                    (World.Beta, (AiJobWaitingReason?)AiJobWaitingReason.NO_SERVER_AGENT, 1),
                }),
                "waiting");
            Assert.That(waiting, Is.EquivalentTo(listedWaiting), "as the AI work list reads");
            Assert.That(
                failed,
                Is.EquivalentTo(new[]
                {
                    (World.Alpha, NeedsYouOwner.YOU), (World.Alpha, NeedsYouOwner.ANYONE), (World.Beta, NeedsYouOwner.ANYONE),
                }),
                "failed");
            Assert.That(failed, Is.EquivalentTo(listedFailed), "as the AI work list reads");
        });
    }

    // ---- AI_FAILED ----

    [Test, Category("AC11"), Category("AC12"), Category("TP-027")]
    public async Task Should_ListAFailedJobForWhoeverAsked_ForSevenDaysAndUntilItIsRetried()
    {
        var asked = await ProposalFailedJobAsync(World.Alpha, Nora, ProposalAt(16, 8, 58));
        await ProposalFailedJobAsync(World.Alpha, null, ProposalAt(16, 8, 59));
        await ProposalFailedJobAsync(World.Alpha, World.Milo, ProposalAt(16, 9, 0));

        Host.Time.SetUtcNow(ProposalAt(22, 9, 0));
        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.AI_FAILED);
        var milo = await ProposalItemsAsync(World.Milo, NeedsYouKind.AI_FAILED);
        var retried = await Ai.AiJobs(await SessionAsync(Nora)).RetryRawAsync(World.Alpha, asked, Cancellation);
        var afterRetry = await ProposalItemsAsync(Nora, NeedsYouKind.AI_FAILED);
        Host.Time.SetUtcNow(ProposalAt(24, 9, 0));
        var noraLater = await ProposalItemsAsync(Nora, NeedsYouKind.AI_FAILED);
        var miloLater = await ProposalItemsAsync(World.Milo, NeedsYouKind.AI_FAILED);

        Expect(retried, HttpStatusCode.OK);
        Assert.Multiple(() =>
        {
            Assert.That(
                nora.Select(item => (item.Owner, item.Since)),
                Is.EqualTo(new[] { (NeedsYouOwner.YOU, ProposalAt(16, 8, 58)), (NeedsYouOwner.ANYONE, ProposalAt(16, 8, 59)) }),
                "Nora, 6 days later");
            Assert.That(
                milo.Select(item => (item.Owner, item.Since)),
                Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, ProposalAt(16, 8, 59)), (NeedsYouOwner.YOU, ProposalAt(16, 9, 0)) }),
                "Milo, 6 days later");
            foreach (var item in nora)
            {
                ProposalAssertShape(item, World.Alpha, AlphaKey);
                Assert.That(item.Count, Is.EqualTo(1), "count");
            }

            Assert.That(
                afterRetry.Select(item => (item.Owner, item.Since)),
                Is.EqualTo(new[] { (NeedsYouOwner.ANYONE, ProposalAt(16, 8, 59)) }),
                "the retried job left");
            Assert.That(noraLater, Is.Empty, "Nora, 8 days later");
            Assert.That(miloLater, Is.Empty, "Milo, 8 days later");
        });
    }

    [Test, Category("AC11"), Category("TP-027")]
    public async Task Should_NotListAFailedJobOfAProjectTheReaderCannotOpen()
    {
        await ProposalFailedJobAsync(World.Alpha, null, ProposalAt(16, 8, 50));
        await ProposalFailedJobAsync(World.Beta, null, ProposalAt(16, 8, 51));
        await ProposalFailedJobAsync(World.UmbraProject, null, ProposalAt(16, 8, 52));

        var nora = await ProposalItemsAsync(Nora, NeedsYouKind.AI_FAILED);
        var nina = await ProposalHomeAsync(World.Nina);

        Assert.Multiple(() =>
        {
            Assert.That(nora.Select(item => item.ProjectId), Is.EqualTo(new[] { World.Alpha }), "Nora");
            Assert.That(nina.Items, Is.Empty, "no project");
        });
    }

    // ---- arrangements ----

    private static CaseBody Criteria(params string[] criteria) =>
        new CaseBody().With("summary", "Proposed criteria").With("criteria", criteria);

    private static CaseBody Questioned(params string[] criteria) => Criteria(criteria).With("questions", new[] { Question });

    private static NeedsYouOwner[] Listed(NeedsYouOwner? owner) => owner is { } one ? [one] : [];

    /// <summary>Alpha is put into the state that makes a job wait for <paramref name="reason"/>.</summary>
    private async Task CauseAsync(AiJobWaitingReason reason)
    {
        switch (reason)
        {
            case AiJobWaitingReason.SERVER_AGENT_OFF:
                await SaveAgentAsync(World.Alpha, enabled: false);
                break;
            case AiJobWaitingReason.KEY_REFUSED:
                await SaveAgentAsync(World.Alpha);
                await Seed.ServerAgentRefusedAsync(World.Company, World.Alpha, Now, Cancellation);
                break;
            case AiJobWaitingReason.BUDGET_SPENT:
                await SaveAgentAsync(World.Alpha, budget: 1_000);
                await SpentAsync(World.Alpha, 1_000);
                break;
            default:
                // NEEDS_A_PERSON is the job's own, and NO_SERVER_AGENT is the project as seeded.
                break;
        }
    }

    /// <summary>A job Nora asked for that waits for <paramref name="reason"/>.</summary>
    private Task<Guid> WaitingJobAsync(AiJobWaitingReason reason, DateTimeOffset createdAt) =>
        reason == AiJobWaitingReason.NEEDS_A_PERSON
            ? ProposalPersonJobAsync(World.Alpha, Nora, createdAt)
            : ProposalAgentJobAsync(World.Alpha, Nora, createdAt);

    /// <summary>The cause is resolved, so the jobs read queued; a person's job has none to resolve and is cancelled.</summary>
    private async Task RemoveCauseAsync(AiJobWaitingReason reason, Guid older, Guid newer)
    {
        switch (reason)
        {
            case AiJobWaitingReason.NEEDS_A_PERSON:
                await ProposalCancelJobAsync(Nora, older);
                await ProposalCancelJobAsync(Nora, newer);
                break;
            case AiJobWaitingReason.BUDGET_SPENT:
            case AiJobWaitingReason.SERVER_AGENT_OFF:
                // On, with the default budget, under the key it has.
                await SaveAgentAsync(World.Alpha, withKey: false);
                break;
            default:
                await SaveAgentAsync(World.Alpha);
                break;
        }
    }

    private async Task<(
        IReadOnlyList<NeedsYouItem> Nora,
        IReadOnlyList<NeedsYouItem> Milo,
        IReadOnlyList<NeedsYouItem> Mara,
        IReadOnlyList<NeedsYouItem> Max)> WaitingSeenAsync() =>
        (await ProposalItemsAsync(Nora, NeedsYouKind.AI_WAITING),
            await ProposalItemsAsync(World.Milo, NeedsYouKind.AI_WAITING),
            await ProposalItemsAsync(World.Mara, NeedsYouKind.AI_WAITING),
            await ProposalItemsAsync(World.Max, NeedsYouKind.AI_WAITING));
}
