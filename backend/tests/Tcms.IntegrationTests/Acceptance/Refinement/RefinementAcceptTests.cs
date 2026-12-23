using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// Plan 048 Q2: accepting refinement items (B3). Test plan §10.5, TP-029–TP-050; the literals are the test cases'
/// (<c>docs/test-cases/048-story-refinement-proposals.md</c>).
/// </summary>
public sealed class RefinementAcceptTests : ApiTest
{
    private const string Story = "PAY-2";
    private const string Epic = "PAY-1";
    private const string OtherStory = "PAY-4";

    private AcceptWorld? world;

    private AcceptWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorld has not run.");

    private AcceptClient AsMilo => As(World.Milo);

    [SetUp]
    public async Task SeedTheWorld() =>
        world = await new AcceptSeeder(Seed, Api, IssuedSessionAsync, Cancellation).SeedAsync();

    [Test, Category("AC7"), Category("TP-029")]
    public async Task Should_AddTheCriterionLastAndUnticked_When_OneCriterionIsAccepted()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        var before = Criteria(await IssueAsync(Story));

        var result = await AcceptAsync(Story, round[AcceptBodies.C3]);

        var after = Criteria(await IssueAsync(Story));
        Assert.Multiple(() =>
        {
            Assert.That(result.CriteriaAdded, Is.EqualTo(1));
            Assert.That(result.Created, Is.Empty);
            Assert.That(
                after.Select(criterion => (criterion.Text, criterion.Done)),
                Is.EqualTo(new[]
                {
                    ("A CSV upload creates one invoice per row", true),
                    ("A row with no amount is reported", false),
                    (AcceptBodies.C3, false),
                }));
            Assert.That(after.Take(2).Select(criterion => criterion.Id), Is.EqualTo(before.Select(criterion => criterion.Id)));
            Assert.That(result.Refinement.Waiting.Select(item => item.Title), Does.Not.Contain(AcceptBodies.C3));
            Assert.That(result.Refinement.Waiting, Has.Count.EqualTo(6));
            Assert.That(result.Refinement.AcceptedCount, Is.EqualTo(1));
        });
    }

    [Test, Category("AC8"), Category("TP-030")]
    public async Task Should_CreateAnOrdinarySubTaskAsOnScreen_When_AProposedIssueIsAccepted()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());

        var result = await AcceptAsync(Story, round[AcceptBodies.T1]);

        Assert.That(result.Created.Select(created => (created.ItemId, created.Key)), Is.EqualTo(new[] { (round[AcceptBodies.T1], "PAY-5") }));
        var issue = await IssueAsync("PAY-5");
        Assert.Multiple(() =>
        {
            Assert.That(issue.ParentKey, Is.EqualTo(Story));
            Assert.That(issue.Type.Name, Is.EqualTo("Sub-task"));
            Assert.That(issue.Title, Is.EqualTo(AcceptBodies.T1));
            Assert.That(issue.Description, Is.EqualTo("Read the file row by row."));
            Assert.That(
                Criteria(issue).Select(criterion => (criterion.Text, criterion.Done)),
                Is.EqualTo(new[] { ("A quoted comma stays inside its field", false) }));
            Assert.That(issue.StackId, Is.EqualTo(World.Backend));
            Assert.That(issue.Status.Name, Is.EqualTo("To do"));
            Assert.That(issue.Reporter?.Id, Is.EqualTo(World.Milo.Id));
            Assert.That(issue.Assignee, Is.Null);
            Assert.That(issue.Priority, Is.EqualTo(Priority.MEDIUM));
            Assert.That(issue.Release, Is.Null);
        });
    }

    [Test, Category("AC8"), Category("TP-031")]
    public async Task Should_WaitForSortingWithAConfirmedStack_When_AProposedIssueIsAccepted()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());

        await AcceptAsync(Story, round[AcceptBodies.T1]);

        var accepted = await IssueAsync("PAY-5");
        var issues = Api.Issues(World.Milo.Token);
        var typed = await issues.CreateAsync(
            IssueBodies.New(World.Project, await issues.TypeIdAsync(World.Project, "Sub-task", Cancellation), "Typed by hand")
                .With("parentKey", Story)
                .With("stackId", World.Backend),
            Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(typed.SortingPending, Is.True, "The typed issue waits for sorting.");
            Assert.That(accepted.SortingPending, Is.EqualTo(typed.SortingPending));
            Assert.That(accepted.StackId, Is.EqualTo(World.Backend));
            Assert.That(accepted.Suggested, Does.Not.Contain(SortingField.STACK));
        });
    }

    [Test, Category("AC3"), Category("AC8"), Category("TP-032")]
    public async Task Should_GiveTheStoryNoStackAndTheTasksTheirs_When_AnEpicsItemsAreAccepted()
    {
        var round = await FiledAsync(Epic, AcceptBodies.EpicFiling());

        var result = await AcceptAsync(Epic, round.All);

        Assert.That(result.Created.Select(created => created.Key), Is.EquivalentTo(new[] { "PAY-5", "PAY-6", "PAY-7" }));
        var story = await IssueAsync("PAY-5");
        var task = await IssueAsync("PAY-6");
        var bug = await IssueAsync("PAY-7");
        var refinement = await AsMilo.ReadAsync("PAY-5", Cancellation);
        var epicCriteria = Criteria(await IssueAsync(Epic));
        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { story, task, bug }.Select(issue => (issue.Title, issue.Type.Name, issue.ParentKey, issue.Status.Name, issue.StackId)),
                Is.EqualTo(new[]
                {
                    (AcceptBodies.EpicStory, "Story", (string?)Epic, "New", (Guid?)null),
                    (AcceptBodies.EpicTask, "Task", Epic, "To do", World.Backend),
                    (AcceptBodies.EpicBug, "Bug", Epic, "To do", World.Backend),
                }));
            Assert.That(refinement.Refinable, Is.True, "The accepted story can itself be refined.");
            Assert.That(epicCriteria.Select(criterion => criterion.Text), Is.EqualTo(new[] { AcceptBodies.EpicCriterion }));
        });
    }

    [Test, Category("AC9"), Category("TP-033")]
    public async Task Should_CreateWhatWasEdited_When_ItemsAreEditedBeforeAccepting()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());

        await AsMilo.AcceptAsync(
            Story, AcceptBodies.Accept(AcceptBodies.Item(round[AcceptBodies.C1]).With("title", "A file over 5 MB is refused")), Cancellation);
        await AsMilo.AcceptAsync(
            Story,
            AcceptBodies.Accept(AcceptBodies.Item(round[AcceptBodies.T1])
                .With("title", "Parse the CSV")
                .With("description", "")
                .With("criteria", new[] { "Blank lines are skipped" })
                .With("stackId", World.Frontend)),
            Cancellation);
        await AsMilo.AcceptAsync(
            Story,
            AcceptBodies.Accept(AcceptBodies.Item(round[AcceptBodies.T2])
                .With("description", "Write the rows in one go.")
                .With("stackId", null)),
            Cancellation);
        await AcceptAsync(Story, round[AcceptBodies.T3]);

        var story = await IssueAsync(Story);
        var parse = await IssueAsync("PAY-5");
        var store = await IssueAsync("PAY-6");
        var screen = await IssueAsync("PAY-7");
        Assert.Multiple(() =>
        {
            Assert.That(Criteria(story).Select(criterion => criterion.Text), Does.Contain("A file over 5 MB is refused").And.Not.Contain(AcceptBodies.C1));
            Assert.That(parse.Title, Is.EqualTo("Parse the CSV"));
            Assert.That(parse.Description, Is.Null.Or.Empty, "An empty description clears it.");
            Assert.That(Criteria(parse).Select(criterion => criterion.Text), Is.EqualTo(new[] { "Blank lines are skipped" }));
            Assert.That(parse.StackId, Is.EqualTo(World.Frontend));
            Assert.That(store.Title, Is.EqualTo(AcceptBodies.T2), "An absent title keeps the proposal.");
            Assert.That(store.Description, Is.EqualTo("Write the rows in one go."));
            Assert.That(store.StackId, Is.Null, "stackId null clears the stack.");
            Assert.That(screen.Title, Is.EqualTo(AcceptBodies.T3));
            Assert.That(screen.StackId, Is.EqualTo(World.Frontend), "An absent stackId keeps the proposed stack.");
            Assert.That(screen.Needs, Is.Empty, "The other end has no stack, so the need is dropped.");
        });
    }

    [Test, Category("AC9"), Category("TP-033")]
    public async Task Should_CreateTheEditedType_When_AProposedIssuesTypeIsChanged()
    {
        var round = await FiledAsync(Epic, AcceptBodies.EpicFiling());
        var bug = await Api.Issues(World.Milo.Token).TypeIdAsync(World.Project, "Bug", Cancellation);

        await AsMilo.AcceptAsync(
            Epic, AcceptBodies.Accept(AcceptBodies.Item(round[AcceptBodies.EpicTask]).With("typeId", bug)), Cancellation);

        var created = await IssueAsync("PAY-5");
        Assert.Multiple(() =>
        {
            Assert.That(created.Title, Is.EqualTo(AcceptBodies.EpicTask));
            Assert.That(created.Type.Name, Is.EqualTo("Bug"));
            Assert.That(created.StackId, Is.EqualTo(World.Backend));
        });
    }

    [Test, Category("AC10"), Category("TP-034")]
    public async Task Should_AddAndCreateEverythingInFilingOrder_When_AllItemsAreAcceptedAtOnce()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());

        // Sent backwards, so that the order of the result can only come from the filing.
        var result = await AcceptAsync(Story, [.. round.All.Reverse()]);

        var story = await IssueAsync(Story);
        Assert.Multiple(() =>
        {
            Assert.That(result.CriteriaAdded, Is.EqualTo(4));
            Assert.That(
                result.Created.Select(created => (created.ItemId, created.Key)),
                Is.EquivalentTo(new[]
                {
                    (round[AcceptBodies.T1], "PAY-5"),
                    (round[AcceptBodies.T2], "PAY-6"),
                    (round[AcceptBodies.T3], "PAY-7"),
                }));
            Assert.That(
                Criteria(story).Select(criterion => criterion.Text),
                Is.EqualTo(new[]
                {
                    "A CSV upload creates one invoice per row", "A row with no amount is reported",
                    AcceptBodies.C1, AcceptBodies.C2, AcceptBodies.C3, AcceptBodies.C4,
                }));
            Assert.That(result.Refinement.Waiting, Is.Empty);
            Assert.That(result.Refinement.AcceptedCount, Is.EqualTo(7));
        });
    }

    /// <summary>Test cases <c>W-7</c>: seven waiting items are <c>items[0]</c>…<c>items[6]</c>, and one of them cannot be created.</summary>
    [TestCase("EmptyTaskTitle", "items[4].title")]
    [TestCase("ArchivedStack", "items[6].stackId")]
    [TestCase("TypeNotAllowed", "items[4].typeId")]
    [TestCase("EmptyCriterion", "items[0].title")]
    [TestCase("AnotherIssuesItem", "items[1].itemId")]
    [TestCase("TitleTooLong", "items[5].title")]
    [TestCase("NineCriteria", "items[5].criteria")]
    [Category("AC10"), Category("TP-035")]
    public async Task Should_CreateNothingAndNameTheItem_When_OneItemOfAnAcceptCannotBeCreated(string row, string field)
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        var items = new[]
        {
            AcceptBodies.C1, AcceptBodies.C2, AcceptBodies.C3, AcceptBodies.C4, AcceptBodies.T1, AcceptBodies.T2, AcceptBodies.T3,
        }.Select(title => AcceptBodies.Item(round[title])).ToArray();
        switch (row)
        {
            case "EmptyTaskTitle":
                items[4].With("title", "");
                break;
            case "ArchivedStack":
                await Api.Stacks(World.Mara.Token).ArchiveAsync(World.Frontend, HttpStatusCode.OK, Cancellation);
                break;
            case "TypeNotAllowed":
                items[4].With("typeId", await Api.Issues(World.Milo.Token).TypeIdAsync(World.Project, "Task", Cancellation));
                break;
            case "EmptyCriterion":
                items[0].With("title", "");
                break;
            case "AnotherIssuesItem":
                var other = await FiledAsync(OtherStory, AcceptBodies.Criteria("Totals match"));
                items[1] = AcceptBodies.Item(other["Totals match"]);
                break;
            case "TitleTooLong":
                items[5].With("title", new string('x', 501));
                break;
            case "NineCriteria":
                items[5].With("criteria", Enumerable.Range(1, 9).Select(number => $"Check {number}").ToArray());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(row), row, "No such row.");
        }

        var before = await StateAsync(Story);

        var response = await AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(items), Cancellation);

        AssertInvalid(response, field);
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
        Assert.That(await TypeAnIssueAsync("Typed after the refusal"), Is.EqualTo("PAY-5"), "No issue number was spent.");
    }

    [Test, Category("AC2"), Category("AC13"), Category("TP-036")]
    public async Task Should_AnswerProposalSuperseded_When_ASupersededItemIsAccepted()
    {
        var (round, waiting) = await DecidedAndSupersededAsync();
        var before = await StateAsync(Story);

        var criterion = await AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(round[AcceptBodies.C3]), Cancellation);
        var issue = await AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(round[AcceptBodies.T1]), Cancellation);
        var mixed = await AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(waiting, round[AcceptBodies.C3]), Cancellation);

        AssertProblem(criterion, HttpStatusCode.Conflict, "proposal-superseded");
        AssertProblem(issue, HttpStatusCode.Conflict, "proposal-superseded");
        AssertProblem(mixed, HttpStatusCode.Conflict, "proposal-superseded");
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
    }

    [Test, Category("AC2"), Category("TP-036")]
    public async Task Should_AnswerAlreadyDecided_When_ARejectedItemIsAccepted()
    {
        var (round, waiting) = await DecidedAndSupersededAsync();
        var before = await StateAsync(Story);

        var alone = await AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(round[AcceptBodies.C4]), Cancellation);
        var mixed = await AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(waiting, round[AcceptBodies.C4]), Cancellation);

        AssertProblem(alone, HttpStatusCode.Conflict, "already-decided");
        AssertProblem(mixed, HttpStatusCode.Conflict, "already-decided");
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
    }

    [Test, Category("AC2"), Category("TP-036")]
    public async Task Should_CreateNothing_When_AnAcceptedItemIsAcceptedAgain()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        await AcceptAsync(Story, round[AcceptBodies.C1], round[AcceptBodies.T1]);
        var before = await StateAsync(Story);

        var again = await AcceptAsync(Story, round[AcceptBodies.C1], round[AcceptBodies.T1]);

        Assert.Multiple(() =>
        {
            Assert.That(again.Created, Is.Empty);
            Assert.That(again.CriteriaAdded, Is.Zero);
        });
        var after = await StateAsync(Story);
        Assert.That(WithoutAudit(after), Is.EqualTo(WithoutAudit(before)));
    }

    [Test, Category("AC2"), Category("TP-036")]
    public async Task Should_AnswerAlreadyDecided_When_AnAcceptedItemIsRejected()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        await AcceptAsync(Story, round[AcceptBodies.C1]);
        var before = await StateAsync(Story);

        var response = await AsMilo.RejectRawAsync(Story, [round[AcceptBodies.C1]], Cancellation);

        AssertProblem(response, HttpStatusCode.Conflict, "already-decided");
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
    }

    [Test, Category("AC12"), Category("TP-037")]
    public async Task Should_LinkTheNeed_When_TheNeedingItemIsAcceptedFirst()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());

        await AcceptAsync(Story, round[AcceptBodies.T3]);
        var alone = await IssueAsync("PAY-5");
        await AcceptAsync(Story, round[AcceptBodies.T2]);

        Assert.That(alone.Needs, Is.Empty, "The other end is not an issue yet.");
        await AssertNeedAsync("PAY-5", "PAY-6");
    }

    [Test, Category("AC12"), Category("TP-037")]
    public async Task Should_LinkTheNeed_When_TheNeededItemIsAcceptedFirst()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());

        await AcceptAsync(Story, round[AcceptBodies.T2]);
        await AcceptAsync(Story, round[AcceptBodies.T3]);

        await AssertNeedAsync("PAY-6", "PAY-5");
    }

    [Test, Category("AC12"), Category("TP-037")]
    public async Task Should_LinkTheNeed_When_BothItemsAreAcceptedTogether()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());

        await AcceptAsync(Story, round[AcceptBodies.T2], round[AcceptBodies.T3]);

        await AssertNeedAsync("PAY-6", "PAY-5");
    }

    [Test, Category("AC12"), Category("TP-038")]
    public async Task Should_LinkToTheExistingChildAndBetweenEachOther_When_NeedsAreAccepted()
    {
        var round = await FiledAsync(
            Story,
            AcceptBodies.Issues(
                AcceptBodies.Issue("Sub-task", "Show import errors", "Frontend", null, "PAY-3"),
                AcceptBodies.Issue("Sub-task", "Api", "Backend", "a", "b"),
                AcceptBodies.Issue("Sub-task", "Page", "Frontend", "b", "a")));

        await AcceptAsync(Story, round.All);

        var errors = await IssueAsync("PAY-5");
        var apiTask = await IssueAsync("PAY-6");
        var page = await IssueAsync("PAY-7");
        Assert.Multiple(() =>
        {
            Assert.That(NeedKeys(errors), Is.EqualTo(new[] { "PAY-3" }));
            Assert.That(NeedKeys(apiTask), Is.EqualTo(new[] { "PAY-7" }));
            Assert.That(NeedKeys(page), Is.EqualTo(new[] { "PAY-6" }));
        });
    }

    /// <summary>
    /// Test cases <c>TC-RFN-031</c>: <c>Show import errors</c> needs <c>store</c> and <c>PAY-3</c>; the person removes all of them, or
    /// keeps the existing child's alone.
    /// </summary>
    [TestCase(true, false)]
    [TestCase(false, false)]
    [TestCase(true, true)]
    [Category("AC12"), Category("TP-039")]
    public async Task Should_LinkOnlyTheKeptNeeds_When_APersonRemovesNeeds(bool needingFirst, bool keepTheChild)
    {
        var round = await FiledAsync(
            Story,
            AcceptBodies.Issues(
                AcceptBodies.Issue("Sub-task", AcceptBodies.T2, "Backend", "store"),
                AcceptBodies.Issue("Sub-task", "Show import errors", "Frontend", null, "store", "PAY-3")));
        CaseBody[] kept = keepTheChild ? [new CaseBody().With("issueKey", "PAY-3")] : [];
        var errors = AcceptBodies.Accept(AcceptBodies.Item(round["Show import errors"]).With("needs", kept));
        var store = AcceptBodies.Accept(round[AcceptBodies.T2]);

        var first = await AsMilo.AcceptAsync(Story, needingFirst ? errors : store, Cancellation);
        var second = await AsMilo.AcceptAsync(Story, needingFirst ? store : errors, Cancellation);

        var created = first.Created.Concat(second.Created).ToDictionary(one => one.ItemId, one => one.Key);
        var needing = await IssueAsync(created[round["Show import errors"]]);
        var needed = await IssueAsync(created[round[AcceptBodies.T2]]);
        Assert.Multiple(() =>
        {
            Assert.That(NeedKeys(needing), Is.EqualTo(keepTheChild ? new[] { "PAY-3" } : []));
            Assert.That(needed.NeededBy, Is.Empty);
        });
    }

    /// <summary>Test cases <c>W-9</c>, rows a–h: the need is dropped and neither the filing nor an accept fails.</summary>
    [TestCase("SameStack")]
    [TestCase("EndWithNoStack")]
    [TestCase("OtherEndRejected")]
    [TestCase("UnknownRef")]
    [TestCase("KeyThatIsNoChild")]
    [TestCase("RefSkippedAsExisting")]
    [TestCase("OtherEndSuperseded")]
    [TestCase("StackEditedToTheSame")]
    [Category("AC12"), Category("TP-040")]
    public async Task Should_DropTheNeedWithoutFailing_When_ItCannotBeKept(string row)
    {
        var parent = row == "EndWithNoStack" ? Epic : Story;
        var createdKeys = row switch
        {
            "SameStack" => await AcceptBothAsync(AcceptBodies.Issues(
                AcceptBodies.Issue("Sub-task", AcceptBodies.T2, "Backend", "m"),
                AcceptBodies.Issue("Sub-task", AcceptBodies.T3, "Backend", null, "m"))),
            "EndWithNoStack" => await AcceptBothAsync(AcceptBodies.Issues(
                AcceptBodies.Issue("Story", AcceptBodies.EpicStory, null, "m"),
                AcceptBodies.Issue("Task", AcceptBodies.EpicTask, "Backend", null, "m"))),
            "OtherEndRejected" => await AcceptTheNeedingOneAsync(
                AcceptBodies.Issues(
                    AcceptBodies.Issue("Sub-task", AcceptBodies.T2, "Backend", "m"),
                    AcceptBodies.Issue("Sub-task", AcceptBodies.T3, "Frontend", null, "m")),
                rejectFirst: AcceptBodies.T2),
            "UnknownRef" => await AcceptTheNeedingOneAsync(
                AcceptBodies.Issues(AcceptBodies.Issue("Sub-task", AcceptBodies.T3, "Frontend", null, "ghost"))),
            "KeyThatIsNoChild" => await AcceptTheNeedingOneAsync(
                AcceptBodies.Issues(AcceptBodies.Issue("Sub-task", AcceptBodies.T3, "Frontend", null, OtherStory))),
            "RefSkippedAsExisting" => await AcceptTheNeedingOneAsync(
                AcceptBodies.Issues(
                    AcceptBodies.Issue("Sub-task", "Add the import endpoint", "Backend", "api"),
                    AcceptBodies.Issue("Sub-task", AcceptBodies.T3, "Frontend", null, "api")),
                skipped: "Add the import endpoint"),
            "OtherEndSuperseded" => await AcceptThenSupersedeTheNeededOneAsync(),
            "StackEditedToTheSame" => await AcceptBothAsync(
                AcceptBodies.Issues(
                    AcceptBodies.Issue("Sub-task", AcceptBodies.T2, "Backend", "m"),
                    AcceptBodies.Issue("Sub-task", AcceptBodies.T3, "Frontend", null, "m")),
                moveToFrontend: AcceptBodies.T2),
            _ => throw new ArgumentOutOfRangeException(nameof(row), row, "No such row."),
        };

        Assert.That(createdKeys, Is.Not.Empty);
        foreach (var key in createdKeys)
        {
            var issue = await IssueAsync(key);
            Assert.That(issue.Needs, Is.Empty, $"{row}: {key} '{issue.Title}' needs nothing.");
            Assert.That(issue.NeededBy, Is.Empty, $"{row}: nothing needs {key} '{issue.Title}'.");
        }

        async Task<string[]> AcceptBothAsync(CaseBody filing, string? moveToFrontend = null)
        {
            var round = await FiledAsync(parent, filing);
            var items = round.All.Select(AcceptBodies.Item).ToArray();
            if (moveToFrontend is not null)
            {
                items[Array.IndexOf(round.All, round[moveToFrontend])].With("stackId", World.Frontend);
            }

            var result = await AsMilo.AcceptAsync(parent, AcceptBodies.Accept(items), Cancellation);
            Assert.That(result.Created, Has.Count.EqualTo(2));
            return [.. result.Created.Select(one => one.Key)];
        }

        async Task<string[]> AcceptTheNeedingOneAsync(CaseBody filing, string? rejectFirst = null, string? skipped = null)
        {
            var round = await FiledAsync(parent, filing, skipped);
            if (rejectFirst is not null)
            {
                await AsMilo.RejectAsync(parent, [round[rejectFirst]], Cancellation);
            }

            var result = await AcceptAsync(parent, round[AcceptBodies.T3]);
            Assert.That(result.Created, Has.Count.EqualTo(1));
            return [result.Created[0].Key];
        }

        async Task<string[]> AcceptThenSupersedeTheNeededOneAsync()
        {
            var needing = await AcceptTheNeedingOneAsync(AcceptBodies.Issues(
                AcceptBodies.Issue("Sub-task", AcceptBodies.T2, "Backend", "m"),
                AcceptBodies.Issue("Sub-task", AcceptBodies.T3, "Frontend", null, "m")));
            var next = await FiledAsync(parent, AcceptBodies.Issues(AcceptBodies.Issue("Sub-task", AcceptBodies.T2, "Backend")));
            var result = await AcceptAsync(parent, next[AcceptBodies.T2]);
            Assert.That(result.Created, Has.Count.EqualTo(1));
            return [.. needing, result.Created[0].Key];
        }
    }

    [Test, Category("AC13"), Category("TP-041")]
    public async Task Should_RepeatNothingAcceptedAndReadTheIssueAsItIs_When_AskingAgainAfterAnAccept()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        await AcceptAsync(Story, round[AcceptBodies.C1], round[AcceptBodies.T1]);

        var outcome = await As(World.MiloAssistant).ProposeAsync(
            Story,
            AcceptBodies.Criteria(AcceptBodies.C1, "Uploads are logged")
                .With("issues", new[] { AcceptBodies.Issue("Sub-task", AcceptBodies.T1, "Backend") }),
            Cancellation);

        var refinement = await AsMilo.ReadAsync(Story, Cancellation);
        var material = await AsMilo.MaterialAsync(Story, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(outcome.Round, Is.EqualTo(2));
            Assert.That(
                outcome.Items.Select(item => (item.Title, item.Added, item.Skipped)),
                Is.EquivalentTo(new[]
                {
                    (AcceptBodies.C1, false, (RefinementSkipReason?)RefinementSkipReason.EXISTS),
                    ("Uploads are logged", true, null),
                    (AcceptBodies.T1, false, RefinementSkipReason.EXISTS),
                }));
            Assert.That(refinement.AcceptedCount, Is.EqualTo(2));
            Assert.That(refinement.Waiting.Select(item => item.Title), Is.EqualTo(new[] { "Uploads are logged" }));
            Assert.That(material.Accepted, Is.EquivalentTo(new[] { AcceptBodies.C1, AcceptBodies.T1 }));
            Assert.That(material.Children.Select(child => child.Key), Is.EquivalentTo(new[] { "PAY-3", "PAY-5" }));
        });
    }

    [Test, Category("AC14"), Category("TP-042")]
    public async Task Should_LeaveStatusStackAssigneeAndReleaseAsTheyWere_When_EverythingIsAccepted()
    {
        var issues = Api.Issues(World.Mara.Token);
        await MoveAsync(Story, "To do");
        await issues.UpdateAsync(
            Story,
            new CaseBody().With("stackId", World.Frontend).With("release", "TARGET").With("assigneeId", World.Mara.Id),
            Cancellation);
        var before = await IssueAsync(Story);
        Assert.Multiple(() =>
        {
            Assert.That(before.Status.Name, Is.EqualTo("To do"));
            Assert.That(before.StackId, Is.EqualTo(World.Frontend));
            Assert.That(before.Assignee?.Id, Is.EqualTo(World.Mara.Id));
            Assert.That(before.Release?.Id, Is.EqualTo(World.FrontendRelease));
        });
        var round = await FiledAsync(Story, AcceptBodies.F1());

        await AcceptAsync(Story, round.All);

        var after = await IssueAsync(Story);
        Assert.Multiple(() =>
        {
            Assert.That(after.Status.Name, Is.EqualTo("To do"));
            Assert.That(after.StackId, Is.EqualTo(World.Frontend));
            Assert.That(after.Assignee?.Id, Is.EqualTo(World.Mara.Id));
            Assert.That(after.Release?.Id, Is.EqualTo(World.FrontendRelease));
            Assert.That(after.ReleaseState, Is.EqualTo(before.ReleaseState));
            Assert.That(Criteria(after), Has.Count.EqualTo(6), "Only the criteria and the children grew.");
            Assert.That(after.Children, Has.Count.EqualTo(4));
        });
    }

    [TestCase(false, "issue-done")]
    [TestCase(true, "release-frozen")]
    [Category("AC16"), Category("TP-043")]
    public async Task Should_AcceptNothing_When_TheStoryIsDoneOrInACutRelease(bool frozen, string type)
    {
        var round = await FiledAsync(OtherStory, AcceptBodies.F1());
        if (frozen)
        {
            await FreezeAsync(OtherStory);
        }
        else
        {
            await MoveAsync(OtherStory, "Done");
        }

        var before = await StateAsync(OtherStory);

        var response = await AsMilo.AcceptRawAsync(OtherStory, AcceptBodies.Accept(round.All), Cancellation);

        AssertProblem(response, HttpStatusCode.UnprocessableEntity, type);
        Assert.That(await StateAsync(OtherStory), Is.EqualTo(before));
        Assert.That((await AsMilo.ReadAsync(OtherStory, Cancellation)).Waiting, Has.Count.EqualTo(7), "The items still wait.");
    }

    [TestCase("MiloAssistant")]
    [TestCase("Ci")]
    [Category("AC6"), Category("TP-044")]
    public async Task Should_RefuseATokenAndCreateNothing_When_AnAssistantOrCiAccepts(string who)
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        var before = await StateAsync(Story);

        var response = await As(Actor(who)).AcceptRawAsync(Story, AcceptBodies.Accept(round.All), Cancellation);

        AssertProblem(response, HttpStatusCode.Forbidden, "person-required");
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
    }

    [TestCase("Zed")]
    [TestCase("Pia")]
    [TestCase("PiaAssistant")]
    [TestCase("Uma")]
    [Category("AC19"), Category("TP-045")]
    public async Task Should_AnswerNotFoundAsForAnUnknownKey_When_AnOutsiderAccepts(string who)
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        var before = await StateAsync(Story);
        var body = AcceptBodies.Accept(round.All);

        var response = await As(Actor(who)).AcceptRawAsync(Story, body, Cancellation);
        var unknown = await As(Actor(who)).AcceptRawAsync("PAY-9999", body, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), unknown.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        var unknownProblem = ApiClient.Deserialize<Problem>(unknown);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Type, Is.EqualTo(unknownProblem.Type));
            Assert.That(problem.Title, Is.EqualTo(unknownProblem.Title));
        });
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
    }

    [Test, Category("AC20"), Category("TP-046")]
    public async Task Should_RecordWhoAcceptedAndEachIssueCreated_When_ItemsAreAccepted()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        await AsMilo.RejectAsync(Story, [round[AcceptBodies.C4]], Cancellation);

        await AcceptAsync(Story, round[AcceptBodies.T1], round[AcceptBodies.T2]);

        var story = await IssueIdAsync(Story);
        Guid[] children = [await IssueIdAsync("PAY-5"), await IssueIdAsync("PAY-6")];
        var proposed = await AuditAsync("issue.refinement_proposed");
        var accepted = await AuditAsync("issue.refinement_accepted");
        var created = await AuditAsync("issue.created");
        Assert.Multiple(() =>
        {
            Assert.That(proposed.Where(row => row.TargetIds.Contains(story)).Select(row => row.ActorTokenId), Has.Exactly(1).Not.Null);
            Assert.That(accepted, Is.Not.Empty);
            Assert.That(accepted.Select(row => (row.ActorUserId, row.ActorTokenId)), Is.All.EqualTo(((Guid?)World.Milo.Id, (Guid?)null)));
            Assert.That(accepted.SelectMany(row => row.TargetIds), Does.Contain(story));
            foreach (var child in children)
            {
                Assert.That(
                    created.Where(row => row.TargetIds.Contains(child)).Select(row => (row.ActorUserId, row.ActorTokenId)),
                    Is.EqualTo(new[] { ((Guid?)World.Milo.Id, (Guid?)null) }),
                    "Each child is filed in the history as any issue is, by the person.");
            }
        });
    }

    [Test, Category("AC21"), Category("TP-047")]
    public async Task Should_CountExactlyWhatWaitsOnTheCard_When_ItemsAreFiledAndDecided()
    {
        var counts = new List<int> { await CardWaitingAsync(Story) };

        var round = await FiledAsync(Story, AcceptBodies.F1());
        counts.Add(await CardWaitingAsync(Story));
        await AcceptAsync(Story, round[AcceptBodies.C1]);
        counts.Add(await CardWaitingAsync(Story));
        await AsMilo.RejectAsync(Story, [round[AcceptBodies.C4]], Cancellation);
        counts.Add(await CardWaitingAsync(Story));
        var next = await FiledAsync(Story, AcceptBodies.Criteria("Uploads are logged", "Uploads are kept", "Uploads are listed"));
        counts.Add(await CardWaitingAsync(Story));
        await AsMilo.RejectAsync(Story, next.All, Cancellation);
        counts.Add(await CardWaitingAsync(Story));

        Assert.That(counts, Is.EqualTo(new[] { 0, 7, 6, 5, 3, 0 }));
    }

    [Test, Category("AC8"), Category("TP-048")]
    public async Task Should_CreateOneIssue_When_OneItemIsAcceptedTwiceAtOnce()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        var body = AcceptBodies.Accept(round[AcceptBodies.T1]);
        await using var held = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, await IssueIdAsync(Story),
            "SELECT id FROM issue WHERE id = @run FOR UPDATE", Cancellation);

        var requests = Task.WhenAll(
            AsMilo.AcceptRawAsync(Story, body, Cancellation), AsMilo.AcceptRawAsync(Story, body, Cancellation));
        await held.AwaitWaitersAsync(2, requests, Cancellation);
        await held.CommitAsync(Cancellation);
        var responses = await requests;

        Assert.That(
            responses.Select(response => response.StatusCode),
            Is.All.EqualTo(HttpStatusCode.OK),
            string.Join(" | ", responses.Select(response => response.Content)));
        var created = responses.Select(response => ApiClient.Deserialize<RefinementAcceptResult>(response).Created).ToList();
        var story = await IssueAsync(Story);
        Assert.Multiple(() =>
        {
            Assert.That(created.Select(one => one.Count), Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(created.SelectMany(one => one).Select(one => one.Key), Is.EqualTo(new[] { "PAY-5" }));
            Assert.That(story.Children.Select(child => child.Key), Is.EquivalentTo(new[] { "PAY-3", "PAY-5" }));
        });
    }

    /// <summary>
    /// Test plan 048 OQ10: the edit is written and not yet committed when the accept reads the story, and commits while the accept waits
    /// for the row. The spec's answer is the ordinary stale-write refusal.
    /// </summary>
    [Test, Category("AC10"), Category("TP-049")]
    public async Task Should_RefuseTheAcceptAndKeepTheEdit_When_TheStoryChangesUnderIt()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        await using var edit = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, await IssueIdAsync(Story),
            "UPDATE issue SET title = 'Import supplier invoices, revised', lock_version = lock_version + 1 WHERE id = @run",
            Cancellation);

        var request = AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(round[AcceptBodies.C1]), Cancellation);
        await edit.AwaitWaitersAsync(1, request, Cancellation);
        await edit.CommitAsync(Cancellation);
        var response = await request;

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var story = await IssueAsync(Story);
        var refinement = await AsMilo.ReadAsync(Story, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(story.Title, Is.EqualTo("Import supplier invoices, revised"));
            Assert.That(Criteria(story), Has.Count.EqualTo(2));
            Assert.That(refinement.Waiting, Has.Count.EqualTo(7));
            Assert.That(refinement.AcceptedCount, Is.Zero);
        });
    }

    /// <summary>The 28 are one waiting item said 28 times, which only the limit on the list refuses.</summary>
    [TestCase(0)]
    [TestCase(28)]
    [Category("AC10"), Category("TP-050")]
    public async Task Should_RefuseTheList_When_AnAcceptNamesNoneOrMoreThan27Items(int count)
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        var before = await StateAsync(Story);

        var response = await AsMilo.AcceptRawAsync(
            Story, AcceptBodies.Accept(Enumerable.Repeat(round[AcceptBodies.C1], count).ToArray()), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
    }

    [Test, Category("AC10"), Category("TP-050")]
    public async Task Should_AcceptThemAll_When_AnAcceptNames27Items()
    {
        var round = await FiledAsync(Story, AcceptBodies.FullRound());
        Assert.That(round.All, Has.Length.EqualTo(27));

        var result = await AcceptAsync(Story, round.All);

        var story = await IssueAsync(Story);
        Assert.Multiple(() =>
        {
            Assert.That(result.CriteriaAdded, Is.EqualTo(15));
            Assert.That(result.Created.Select(one => one.Key), Is.EquivalentTo(Enumerable.Range(5, 12).Select(number => $"PAY-{number}")));
            Assert.That(Criteria(story), Has.Count.EqualTo(17));
        });
    }

    [TestCase("title", "items[0].title")]
    [TestCase("criteria", "items[0].criteria")]
    [Category("AC10"), Category("TP-050")]
    public async Task Should_NameTheField_When_AnEditedItemIsOverItsLimit(string member, string field)
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        var item = AcceptBodies.Item(round[AcceptBodies.T1]);
        _ = member == "title"
            ? item.With("title", new string('x', 501))
            : item.With("criteria", Enumerable.Range(1, 9).Select(number => $"Check {number}").ToArray());
        var before = await StateAsync(Story);

        var response = await AsMilo.AcceptRawAsync(Story, AcceptBodies.Accept(item), Cancellation);

        AssertInvalid(response, field);
        Assert.That(await StateAsync(Story), Is.EqualTo(before));
    }

    private static IReadOnlyList<AcceptanceCriteria> Criteria(Issue issue) =>
        issue.AcceptanceCriteria?.OrderBy(criterion => criterion.Position).ToList() ?? [];

    private static string[] NeedKeys(Issue issue) => issue.Needs.Select(need => need.Key).ToArray();

    private static string[] WithoutAudit(string[] state) =>
        state.Where(line => !line.StartsWith("accept records ", StringComparison.Ordinal)).ToArray();

    private static void AssertProblem(RestResponse response, HttpStatusCode status, string type)
    {
        Assert.That(response.StatusCode, Is.EqualTo(status), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo(type), response.Content);
    }

    private static void AssertInvalid(RestResponse response, string field)
    {
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain(field), response.Content);
    }

    private AcceptClient As(StackActor actor) => new(Api, actor.Token);

    private StackActor Actor(string name) => name switch
    {
        "MiloAssistant" => World.MiloAssistant,
        "Ci" => World.Ci,
        "Zed" => World.Zed,
        "Pia" => World.Pia,
        "PiaAssistant" => World.PiaAssistant,
        "Uma" => World.Uma,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No such actor in the world."),
    };

    /// <summary>
    /// Files <paramref name="filing"/> as Milo's assistant and reads the ids of the new round back. Every item of it is added, but the one
    /// titled <paramref name="skipped"/>.
    /// </summary>
    private async Task<AcceptRound> FiledAsync(string key, CaseBody filing, string? skipped = null)
    {
        var outcome = await As(World.MiloAssistant).ProposeAsync(key, filing, Cancellation);
        Assert.That(
            outcome.Items.Where(item => !item.Added).Select(item => item.Title),
            Is.EqualTo(skipped is null ? [] : new[] { skipped }),
            $"The filing on {key} adds its items.");
        var waiting = (await AsMilo.ReadAsync(key, Cancellation)).Waiting;
        Assert.That(waiting, Has.Count.EqualTo(outcome.Items.Count(item => item.Added)), "What was added is what waits.");
        return new AcceptRound(waiting);
    }

    private Task<RefinementAcceptResult> AcceptAsync(string key, params Guid[] itemIds) =>
        AsMilo.AcceptAsync(key, AcceptBodies.Accept(itemIds), Cancellation);

    private Task<Issue> IssueAsync(string key) => Api.Issues(World.Milo.Token).GetAsync(key, Cancellation);

    /// <summary>
    /// <c>F1</c> filed, <c>C1</c> accepted, <c>C4</c> rejected, and then a second round that supersedes the rest; answers round 1 and the
    /// one item that waits.
    /// </summary>
    private async Task<(AcceptRound Round, Guid Waiting)> DecidedAndSupersededAsync()
    {
        var round = await FiledAsync(Story, AcceptBodies.F1());
        await AcceptAsync(Story, round[AcceptBodies.C1]);
        await AsMilo.RejectAsync(Story, [round[AcceptBodies.C4]], Cancellation);
        var next = await FiledAsync(Story, AcceptBodies.Criteria("Uploads are logged"));
        return (round, next["Uploads are logged"]);
    }

    /// <summary>Everything an accept could change about <paramref name="key"/> and its refinement, as lines to compare.</summary>
    private async Task<string[]> StateAsync(string key)
    {
        var issue = await IssueAsync(key);
        var refinement = await AsMilo.ReadAsync(key, Cancellation);
        var all = await Api.Issues(World.Milo.Token).ListAsync(World.Project, Cancellation);
        var records = await AuditAsync("issue.refinement_accepted");
        return
        [
            .. Criteria(issue).Select(criterion => $"criterion {criterion.Id} {criterion.Done} {criterion.Text}"),
            $"title {issue.Title}",
            $"status {issue.Status.Name}",
            $"stack {issue.StackId}",
            $"assignee {issue.Assignee?.Id}",
            $"release {issue.Release?.Id}",
            $"waiting {string.Join(',', refinement.Waiting.Select(item => item.Id))}",
            $"accepted {refinement.AcceptedCount} rejected {refinement.RejectedCount}",
            $"issues {string.Join(',', all.Select(one => one.Key).Order(StringComparer.Ordinal))}",
            $"accept records {records.Count}",
        ];
    }

    private Task<IReadOnlyList<AuditRow>> AuditAsync(string action) => Access.AuditRowsAsync(World.Company, action, Cancellation);

    /// <summary>A Task typed by Milo after the fact: its key says which number was next.</summary>
    private async Task<string> TypeAnIssueAsync(string title)
    {
        var issues = Api.Issues(World.Milo.Token);
        var type = await issues.TypeIdAsync(World.Project, "Task", Cancellation);
        return (await issues.CreateAsync(IssueBodies.New(World.Project, type, title), Cancellation)).Key;
    }

    private async Task<Guid> IssueIdAsync(string key)
    {
        await using var transaction = await CompanyTransaction.BeginAsync(Suite.OwnerConnectionString, World.Company, Cancellation);
        var ids = await transaction.QueryAsync(
            "SELECT id FROM issue WHERE issue_key = @key", reader => reader.GetGuid(0), Cancellation, ("key", key));
        return ids.Single();
    }

    private async Task AssertNeedAsync(string needing, string needed)
    {
        var one = await IssueAsync(needing);
        var other = await IssueAsync(needed);
        Assert.Multiple(() =>
        {
            Assert.That(NeedKeys(one), Is.EqualTo(new[] { needed }));
            Assert.That(other.NeededBy.Select(link => link.Key), Is.EqualTo(new[] { needing }));
        });
    }

    private async Task<int> CardWaitingAsync(string key)
    {
        var boards = Api.Boards(World.Milo.Token);
        var refinement = (await boards.ListAsync(World.Project, Cancellation)).Single(board => board.Kind == BoardKind.REFINEMENT);
        var contents = await boards.CardsAsync(refinement.Id, Cancellation);
        return contents.Lanes.SelectMany(lane => lane.Cards).Single(card => card.Key == key).RefinementWaiting;
    }

    private async Task MoveAsync(string key, string status)
    {
        var workflow = await Api.Workflows(World.Mara.Token).GetAsync(World.Project, Cancellation);
        await Api.Issues(World.Mara.Token).TransitionAsync(
            key, workflow.Statuses.Single(one => one.Name == status).Id, Cancellation);
    }

    /// <summary>
    /// The test cases' <c>E-FROZEN</c>: the story gets <c>Backend</c>, is finished, the Manager cuts the release, and a failed verdict
    /// takes it back out of <c>Done</c>.
    /// </summary>
    private async Task FreezeAsync(string key)
    {
        var issues = Api.Issues(World.Mara.Token);
        await issues.UpdateAsync(key, new CaseBody().With("stackId", World.Backend), Cancellation);
        await issues.IncludeAsync(key, Cancellation);
        var cuts = new CutClient(Api, World.Mara.Token);
        var preview = await cuts.PreviewAsync(World.BackendRelease, Cancellation);
        var seen = preview.Contents.Issues.Select(issue => issue.Key).ToArray();
        await cuts.CutAsync(World.BackendRelease, CutBodies.Of(seen, [], null, null), Cancellation);
        await new StepVerdictClient(Api, World.Milo.Token).RecordAsync(
            World.BackendRelease, key, StepBodies.Failed("SCREEN", "rounding off", null), Cancellation);
        Assert.That((await IssueAsync(key)).Status.Name, Is.Not.EqualTo("Done"), "A done story would read issue-done.");
    }

    /// <summary>The waiting items of one issue after a filing, found by title or in filing order.</summary>
    private sealed class AcceptRound(IReadOnlyList<RefinementItem> waiting)
    {
        public Guid[] All { get; } = waiting.Select(item => item.Id).ToArray();

        public Guid this[string title] => waiting.Single(item => item.Title == title).Id;
    }
}
