using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Sorting;

/// <summary>Plan 040: an area name no live area matches becomes a proposal (AC11) a Manager accepts or dismisses (AC12).</summary>
public sealed class AreaProposalTests : ApplyTest
{
    [Test, Category("AC11"), Category("TP-029")]
    public async Task Should_ProposeTheNameAndLeaveTheListAlone_When_NoLiveAreaMatches()
    {
        var key = await Flow.WaitingStoryAsync();

        var outcome = await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Refunds")], Cancellation);

        var issue = await ReadAsync(key);
        var areas = await AreasAsync();
        Assert.Multiple(() =>
        {
            Assert.That(outcome.Results.Single().ProposedArea, Is.EqualTo("Refunds"), "outcome");
            Assert.That(issue.ProposedArea, Is.EqualTo("Refunds"), "proposedArea");
            Assert.That(issue.Area, Is.Null, "area");
            Assert.That(areas.Values.Select(value => value.Name), Is.EquivalentTo(new[] { "Payments", "Checkout" }), "areas");
        });
    }

    [Test, Category("AC11"), Category("TP-029")]
    public async Task Should_KeepTheSuggestedArea_When_SortingNamesOneThatIsNotInTheList()
    {
        var key = await Flow.WaitingStoryAsync();
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Payments")], Cancellation);
        await Probe.WaitingAsync(key, 1, Cancellation);

        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Refunds")], Cancellation);

        var issue = await ReadAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(issue.Area?.Name, Is.EqualTo("Payments"), "area");
            Assert.That(issue.ProposedArea, Is.EqualTo("Refunds"), "proposedArea");
        });
    }

    [Test, Category("AC11"), Category("TP-030")]
    public async Task Should_ApplyALiveAreaAndOfferPendingNames_When_CaseDiffers()
    {
        var proposed = await Flow.WaitingStoryAsync("Proposes", 0);
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(proposed, area: "Refunds")], Cancellation);
        var live = await Flow.WaitingStoryAsync("Live", 1);
        var joins = await Flow.WaitingStoryAsync("Joins", 2);

        var batch = await Sorting.TakeAsync(World.Alpha, null, Cancellation);
        await Sorting.ApplyAsync(
            World.Alpha,
            [ApplyAnswers.Answer(live, area: "payments"), ApplyAnswers.Answer(joins, area: "REFUNDS")],
            Cancellation);

        var issue = await ReadAsync(live);
        var proposals = await Sorting.ProposalsAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(batch.ProposedAreas, Is.EqualTo(new[] { "Refunds" }), "offered by take");
            Assert.That(issue.Area?.Name, Is.EqualTo("Payments"), "area");
            Assert.That(issue.ProposedArea, Is.Null, "no proposal");
            Assert.That(proposals.Select(proposal => proposal.IssueCount), Is.EqualTo(new[] { 2 }), "one group of two");
        });
    }

    [Test, Category("AC11"), Category("AC12"), Category("TP-031")]
    public async Task Should_ClearTheProposal_When_APersonOrSortingGivesTheIssueALiveArea()
    {
        var byHand = await Flow.WaitingStoryAsync("By hand", 0);
        var bySorting = await Flow.WaitingStoryAsync("By sorting", 1);
        await Sorting.ApplyAsync(
            World.Alpha,
            [ApplyAnswers.Answer(byHand, area: "Refunds"), ApplyAnswers.Answer(bySorting, area: "Refunds")],
            Cancellation);
        await Probe.WaitingAsync(bySorting, 2, Cancellation);

        await Flow.SetAsync(byHand, World.Mila.Token, new CaseBody().With("areaId", World.Payments));
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(bySorting, area: "Checkout")], Cancellation);

        var issues = new[] { await ReadAsync(byHand), await ReadAsync(bySorting) };
        var proposals = await Sorting.ProposalsAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(issues.Select(issue => issue.ProposedArea), Is.All.Null, "proposedArea");
            Assert.That(issues.Select(issue => issue.Area?.Name), Is.EqualTo(new[] { "Payments", "Checkout" }), "area");
            Assert.That(proposals, Is.Empty, "proposals");
        });
    }

    [Test, Category("AC12"), Category("TP-032")]
    public async Task Should_AddTheAreaToEveryCarryingIssue_When_AManagerAcceptsAsProposed()
    {
        var keys = await Flow.WaitingStoriesAsync(3);
        await Sorting.ApplyAsync(
            World.Alpha,
            [
                ApplyAnswers.Answer(keys[0], area: "Refunds"),
                ApplyAnswers.Answer(keys[1], area: "refunds"),
                ApplyAnswers.Answer(keys[2], area: "REFUNDS"),
            ],
            Cancellation);

        var added = await ManagerSorting.AcceptAsync(World.Alpha, new CaseBody().With("name", "refunds"), Cancellation);

        var issues = new[] { await ReadAsync(keys[0]), await ReadAsync(keys[1]), await ReadAsync(keys[2]) };
        var areas = await AreasAsync();
        var proposals = await Sorting.ProposalsAsync(World.Alpha, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(added.Name, Is.EqualTo("Refunds").IgnoreCase, "added name");
            Assert.That(areas.Values, Has.Count.EqualTo(3), "areas");
            Assert.That(issues.Select(issue => issue.Area?.Id), Is.All.EqualTo(added.Id), "area");
            Assert.That(issues.Select(issue => issue.Suggested), Has.All.Contain(SortingField.AREA), "still suggested");
            Assert.That(issues.Select(issue => issue.ProposedArea), Is.All.Null, "proposedArea");
            Assert.That(proposals, Is.Empty, "proposals");
        });
    }

    [Test, Category("AC12"), Category("TP-033")]
    public async Task Should_AddTheCorrectedName_When_AManagerAcceptsRenamed()
    {
        var key = await Flow.WaitingStoryAsync();
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Exports")], Cancellation);

        await ManagerSorting.AcceptAsync(
            World.Alpha, new CaseBody().With("name", "Exports").With("newName", "Data export"), Cancellation);

        var issue = await ReadAsync(key);
        var areas = await AreasAsync();
        Assert.Multiple(() =>
        {
            Assert.That(issue.Area?.Name, Is.EqualTo("Data export"), "area");
            Assert.That(
                areas.Values.Select(value => value.Name), Is.EquivalentTo(new[] { "Payments", "Checkout", "Data export" }), "areas");
        });
    }

    [Test, Category("AC12"), Category("TP-033")]
    public async Task Should_UseTheExistingArea_When_AManagerAcceptsOntoIt()
    {
        var key = await Flow.WaitingStoryAsync();
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Chargebacks")], Cancellation);

        await ManagerSorting.AcceptAsync(
            World.Alpha, new CaseBody().With("name", "Chargebacks").With("areaId", World.Payments), Cancellation);

        var issue = await ReadAsync(key);
        var areas = await AreasAsync();
        Assert.Multiple(() =>
        {
            Assert.That(issue.Area?.Id, Is.EqualTo(World.Payments), "area");
            Assert.That(issue.ProposedArea, Is.Null, "proposedArea");
            Assert.That(areas.Values, Has.Count.EqualTo(2), "no new area");
        });
    }

    [Test, Category("AC12"), Category("TP-033")]
    public async Task Should_UseTheLiveAreaWithoutDuplicatingIt_When_TheNewNameIsAlreadyLive()
    {
        var key = await Flow.WaitingStoryAsync();
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Pay")], Cancellation);

        var used = await ManagerSorting.AcceptAsync(
            World.Alpha, new CaseBody().With("name", "Pay").With("newName", "payments"), Cancellation);

        var areas = await AreasAsync();
        Assert.Multiple(() =>
        {
            Assert.That(used.Id, Is.EqualTo(World.Payments), "the live area");
            Assert.That(areas.Values, Has.Count.EqualTo(2), "no duplicate");
        });
    }

    [TestCase("Mila")]
    [TestCase("MilaAssistant")]
    [Category("AC12"), Category("TP-034")]
    public async Task Should_Answer403AndChangeNothing_When_AMemberOrTheirTokenDecides(string who)
    {
        var key = await Flow.WaitingStoryAsync();
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(key, area: "Refunds")], Cancellation);
        var assistant = await Flow.AssistantOfAsync(World.Mila);
        var client = new ApplyClient(Api, who == "Mila" ? World.Mila.Token : assistant.Token);

        var accept = await client.AcceptRawAsync(World.Alpha, new CaseBody().With("name", "Refunds"), Cancellation);
        var dismiss = await client.DismissRawAsync(World.Alpha, "Refunds", Cancellation);

        var issue = await ReadAsync(key);
        var areas = await AreasAsync();
        var refusals = new[] { ApiClient.Deserialize<Problem>(accept), ApiClient.Deserialize<Problem>(dismiss) };
        Assert.Multiple(() =>
        {
            Assert.That(accept.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), accept.Content);
            Assert.That(dismiss.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), dismiss.Content);
            Assert.That(refusals.Select(problem => problem.Status), Is.All.EqualTo(403), "problem status");
            Assert.That(issue.ProposedArea, Is.EqualTo("Refunds"), "proposedArea");
            Assert.That(areas.Values, Has.Count.EqualTo(2), "areas");
        });
    }

    [Test, Category("AC12"), Category("TP-034")]
    public async Task Should_LetAMemberGiveOneIssueAnExistingArea_When_ItCarriesAProposal()
    {
        var keys = await Flow.WaitingStoriesAsync(2);
        await Sorting.ApplyAsync(
            World.Alpha,
            [ApplyAnswers.Answer(keys[0], area: "Refunds"), ApplyAnswers.Answer(keys[1], area: "Refunds")],
            Cancellation);

        await Flow.SetAsync(keys[0], World.Mila.Token, new CaseBody().With("areaId", World.Checkout));

        var proposals = await Sorting.ProposalsAsync(World.Alpha, Cancellation);
        var issue = await ReadAsync(keys[0]);
        Assert.Multiple(() =>
        {
            Assert.That(issue.Area?.Name, Is.EqualTo("Checkout"), "area");
            Assert.That(proposals.Single().IssueKeys, Is.EqualTo(new[] { keys[1] }), "only the other still carries it");
        });
    }

    [Test, Category("AC12"), Category("TP-035")]
    public async Task Should_RemoveTheProposalFromEveryIssue_When_AManagerDismissesIt()
    {
        var keys = await Flow.WaitingStoriesAsync(2);
        await Sorting.ApplyAsync(
            World.Alpha,
            [ApplyAnswers.Answer(keys[0], area: "Legacy"), ApplyAnswers.Answer(keys[1], area: "Legacy")],
            Cancellation);

        var response = await ManagerSorting.DismissRawAsync(World.Alpha, "legacy", Cancellation);

        var issues = new[] { await ReadAsync(keys[0]), await ReadAsync(keys[1]) };
        var areas = await AreasAsync();
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(issues.Select(issue => issue.ProposedArea), Is.All.Null, "proposedArea");
            Assert.That(issues.Select(issue => issue.Area), Is.All.Null, "area");
            Assert.That(areas.Values, Has.Count.EqualTo(2), "areas");
        });
    }

    [Test, Category("AC12"), Category("TP-036")]
    public async Task Should_GroupCountAndListTheNewestFirst_When_ProposalsAreListed()
    {
        var bulk = await Flow.WaitingStoriesAsync(21);
        await Sorting.ApplyAsync(World.Alpha, bulk.Take(20).Select(key => ApplyAnswers.Answer(key, area: "Bulk")).ToList(), Cancellation);
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(bulk[20], area: "bulk")], Cancellation);
        var later = await Flow.WaitingStoryAsync("Later", 30);
        await Sorting.ApplyAsync(World.Alpha, [ApplyAnswers.Answer(later, area: "Later")], Cancellation);

        var proposals = await Sorting.ProposalsAsync(World.Alpha, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(proposals.Select(proposal => proposal.Name), Is.EqualTo(new[] { "Later", "Bulk" }).IgnoreCase, "newest first");
            Assert.That(proposals.Select(proposal => proposal.IssueCount), Is.EqualTo(new[] { 1, 21 }), "counts");
            Assert.That(proposals[^1].IssueKeys, Has.Count.EqualTo(20), "the first 20 keys");
            Assert.That(proposals[^1].IssueKeys, Is.SubsetOf(bulk), "keys of the group");
        });
    }

    [Test, Category("AC12"), Category("TP-036")]
    public async Task Should_Answer404_When_NoIssueCarriesTheName()
    {
        var accept = await ManagerSorting.AcceptRawAsync(World.Alpha, new CaseBody().With("name", "Nothing"), Cancellation);
        var dismiss = await ManagerSorting.DismissRawAsync(World.Alpha, "Nothing", Cancellation);

        var areas = await AreasAsync();
        var refusals = new[] { ApiClient.Deserialize<Problem>(accept), ApiClient.Deserialize<Problem>(dismiss) };
        Assert.Multiple(() =>
        {
            Assert.That(accept.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), accept.Content);
            Assert.That(dismiss.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), dismiss.Content);
            Assert.That(refusals.Select(problem => problem.Status), Is.All.EqualTo(404), "problem status");
            Assert.That(areas.Values, Has.Count.EqualTo(2), "areas");
        });
    }
}
