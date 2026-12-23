using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using RefinementView = Tcms.Http.Contract.Refinement;

namespace Tcms.IntegrationTests.Acceptance.Refinement;

/// <summary>
/// The read, the material, filing and rejecting of <c>docs/specs/2026-12-20-story-refinement-design.md</c> (plan 048, TP-004–TP-028), over
/// the setup and worked examples of <c>docs/test-cases/048-story-refinement-proposals.md</c>. No test accepts: a rejected item is made by
/// filing, then rejecting.
/// </summary>
[TestFixture]
public sealed class RefinementFilingTests : ApiTest
{
    private static readonly string[] StandardItems =
    [
        "CRITERION | - | - | A file over 10 MB is refused",
        "CRITERION | - | - | A row with a bad date is reported with its line number",
        "CRITERION | - | - | The upload shows how many rows were imported",
        "CRITERION | - | - | Only a finance user can upload",
        "ISSUE | Sub-task | Backend | Parse the CSV file",
        "ISSUE | Sub-task | Backend | Store imported invoices",
        "ISSUE | Sub-task | Frontend | Build the upload screen",
    ];

    private FilingWorld? world;
    private FilingFlow? flow;

    private FilingWorld World => world ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorldAsync has not run.");

    private FilingFlow Flow => flow ?? throw new InvalidOperationException("The world is not seeded; SeedTheWorldAsync has not run.");

    [SetUp]
    public async Task SeedTheWorldAsync()
    {
        world = await new FilingSeeder(Seed, Api, IssuedSessionAsync, Cancellation).SeedAsync();
        flow = new FilingFlow(Api, world, Cancellation);
    }

    // ---- filing and what the read then shows ----

    [Test, Category("AC2"), Category("AC4"), Category("TP-004")]
    public async Task Should_ListTheFilingForReviewAsRoundOne_When_APersonFilesOnAStory()
    {
        var outcome = await Flow.Milo.FileAsync("PAY-2", FilingBodies.Standard(), Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Round, Is.EqualTo(1));
            Assert.That(outcome.ProposalId, Is.Not.Null);
            Assert.That(outcome.Items.Select(item => item.Added), Is.EqualTo(new[] { true, true, true, true, true, true, true }));
            Assert.That(outcome.Items.Select(item => item.Skipped), Is.All.Null);
            Assert.That(read.Refinable, Is.True);
            Assert.That(read.BlockedBy, Is.Null);
            Assert.That(read.AcceptedCount, Is.Zero);
            Assert.That(read.RejectedCount, Is.Zero);
            Assert.That(read.Rejected, Is.Empty);
            Assert.That(read.Latest?.Round, Is.EqualTo(1));
            Assert.That(read.Latest?.ProposalId, Is.EqualTo(outcome.ProposalId));
            Assert.That(read.Latest?.Summary, Is.EqualTo("Criteria and three sub-tasks for the CSV import"));
            Assert.That(read.Latest?.Questions, Is.EqualTo(new[] { "What happens to a row whose invoice number already exists?" }));
            Assert.That(read.Latest?.ByAssistant, Is.False);
            Assert.That(read.Latest?.CreatedBy?.Id, Is.EqualTo(World.Milo.Id));
            Assert.That(FilingLines.Items(read.Waiting), Is.EqualTo(StandardItems));
        });
    }

    [Test, Category("AC2"), Category("TP-004")]
    public async Task Should_CarryEachItemsDetails_When_ProposedIssuesHaveCriteriaAndNeeds()
    {
        await Flow.Milo.FileAsync("PAY-2", FilingBodies.Standard(), Cancellation);

        var waiting = await Flow.WaitingAsync("PAY-2");

        var parse = waiting.Single(item => item.Title == "Parse the CSV file");
        var store = waiting.Single(item => item.Title == "Store imported invoices");
        var screen = waiting.Single(item => item.Title == "Build the upload screen");
        Assert.Multiple(() =>
        {
            Assert.That(parse.Description, Is.EqualTo("Read the file row by row."));
            Assert.That(parse.Criteria, Is.EqualTo(new[] { "A quoted comma stays inside its field" }));
            Assert.That(parse.Needs, Is.Empty);
            Assert.That(
                screen.Needs.Select(need => (need.ItemId, need.IssueKey, need.Title)),
                Is.EqualTo(new[] { ((Guid?)store.Id, (string?)null, "Store imported invoices") }));
        });
    }

    [Test, Category("AC2"), Category("TP-004")]
    public async Task Should_LeaveTheStoryAndTheProjectUnchanged_When_AFilingIsStored()
    {
        await Flow.Milo.FileAsync("PAY-2", FilingBodies.Standard(), Cancellation);

        var criteria = await Flow.CriteriaAsync("PAY-2");
        var keys = await Flow.ProjectIssueKeysAsync();
        var found = await Flow.SearchAsync("Parse the CSV file");

        Assert.Multiple(() =>
        {
            Assert.That(
                criteria,
                Is.EqualTo(new[] { "[x] A CSV upload creates one invoice per row", "[ ] A row with no amount is reported" }));
            Assert.That(keys, Is.EquivalentTo(new[] { "PAY-1", "PAY-2", "PAY-3", "PAY-4" }));
            Assert.That(found, Is.Empty);
        });
    }

    [TestCaseSource(typeof(FilingCases), nameof(FilingCases.ChildTypeColumns))]
    [Category("AC3")]
    public async Task Should_StoreOnlyAllowedTypesWithTheirStack_When_TheProjectHasThisSetOfActiveStacks(
        string stacks, string refined, string[] outcomes, string[] stored)
    {
        await Flow.UseStacksAsync(stacks);
        var issues = refined == "PAY-1" ? FilingBodies.EpicRows() : FilingBodies.StoryRows();

        var outcome = await Flow.Milo.FileAsync(refined, FilingBodies.Of(issues: issues), Cancellation);
        var waiting = await Flow.WaitingAsync(refined);

        Assert.Multiple(() =>
        {
            Assert.That(FilingLines.Outcomes(outcome), Is.EqualTo(outcomes));
            Assert.That(FilingLines.Stacks(waiting), Is.EqualTo(stored));
        });
    }

    [Test, Category("AC4"), Category("TP-009")]
    public async Task Should_ShowTheTrimmedQuestion_When_AFilingHoldsQuestionsAlone()
    {
        var outcome = await Flow.Milo.FileAsync(
            "PAY-2", FilingBodies.Of(questions: ["  Which encoding does the file use?  ", "   "]), Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Round, Is.EqualTo(1));
            Assert.That(outcome.Items, Is.Empty);
            Assert.That(read.Latest?.Questions, Is.EqualTo(new[] { "Which encoding does the file use?" }));
            Assert.That(read.Waiting, Is.Empty);
        });
    }

    [Test, Category("AC13"), Category("TP-010")]
    public async Task Should_SkipAsExists_When_TheStoryAlreadySaysItInAnotherCaseOrSpacing()
    {
        var deleted = await Flow.FileIssueAsync("Sub-task", "Delete old uploads", parentKey: "PAY-2");
        await Flow.DeleteIssueAsync(deleted);

        var outcome = await Flow.Milo.FileAsync(
            "PAY-2",
            FilingBodies.Of(
                criteria: ["  a ROW   with no amount is reported ", "A row with no amount is reported."],
                issues:
                [
                    FilingBodies.Issue("Sub-task", "add the IMPORT endpoint", stack: "Backend"),
                    FilingBodies.Issue("Sub-task", "Delete old uploads", stack: "Backend"),
                ]),
            Cancellation);

        Assert.That(
            outcome.Items.Select(item => item.Skipped),
            Is.EqualTo(new RefinementSkipReason?[] { RefinementSkipReason.EXISTS, null, RefinementSkipReason.EXISTS, null }));
    }

    [Test, Category("AC13"), Category("TP-011")]
    public async Task Should_SkipTheSecondAsDuplicate_When_OneFilingSaysATextTwice()
    {
        var outcome = await Flow.Milo.FileAsync(
            "PAY-2",
            FilingBodies.Of(
                criteria: ["Uploads are logged", " uploads  ARE logged"],
                issues:
                [
                    FilingBodies.Issue("Sub-task", "Log uploads", stack: "Backend"),
                    FilingBodies.Issue("Sub-task", "Log uploads", stack: "Backend"),
                    FilingBodies.Issue("Sub-task", "Uploads are logged", stack: "Backend"),
                ]),
            Cancellation);
        var waiting = await Flow.WaitingAsync("PAY-2");

        Assert.Multiple(() =>
        {
            Assert.That(
                outcome.Items.Select(item => item.Skipped),
                Is.EqualTo(
                    new RefinementSkipReason?[] { null, RefinementSkipReason.DUPLICATE, null, RefinementSkipReason.DUPLICATE, null }));
            Assert.That(
                FilingLines.Titles(waiting), Is.EqualTo(new[] { "Uploads are logged", "Log uploads", "Uploads are logged" }));
        });
    }

    // ---- rejecting ----

    [Test, Category("AC11"), Category("TP-012")]
    public async Task Should_MoveTheItemsFromWaitingToRejected_When_APersonRejectsThem()
    {
        await Flow.FileStandardAsync();

        var answered = await Flow.RejectAsync("PAY-2", "Only a finance user can upload", "Parse the CSV file");
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(answered.Waiting, Has.Count.EqualTo(5));
            Assert.That(read.Waiting, Has.Count.EqualTo(5));
            Assert.That(read.RejectedCount, Is.EqualTo(2));
            Assert.That(read.Rejected, Is.EquivalentTo(new[] { "Only a finance user can upload", "Parse the CSV file" }));
            Assert.That(read.AcceptedCount, Is.Zero);
        });
    }

    [Test, Category("AC11"), Category("TP-012")]
    public async Task Should_Answer200AndChangeNothing_When_ARejectedItemIsRejectedAgain()
    {
        await Flow.FileStandardAsync();
        var finance = await Flow.IdsAsync("PAY-2", "Only a finance user can upload");
        await Flow.Milo.RejectAsync("PAY-2", finance, Cancellation);

        var again = await Flow.Milo.RejectAsync("PAY-2", finance, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(again.RejectedCount, Is.EqualTo(1));
            Assert.That(again.Waiting, Has.Count.EqualTo(6));
        });
    }

    [Test, Category("AC11"), Category("TP-012")]
    public async Task Should_NotProposeItAgain_When_ARejectedTextIsFiledInAnotherCaseOrSpacing()
    {
        await Flow.FileStandardAsync();
        await Flow.RejectAsync("PAY-2", "Only a finance user can upload", "Parse the CSV file");

        var outcome = await Flow.Milo.FileAsync(
            "PAY-2",
            FilingBodies.Of(
                criteria: ["only  A FINANCE user can upload", "Parse the CSV file"],
                issues: [FilingBodies.Issue("Sub-task", "parse the csv FILE", stack: "Backend")]),
            Cancellation);

        Assert.That(
            outcome.Items.Select(item => item.Skipped),
            Is.EqualTo(new RefinementSkipReason?[] { RefinementSkipReason.REJECTED_BEFORE, null, RefinementSkipReason.REJECTED_BEFORE }));
    }

    [Test, Category("AC11"), Category("TP-012")]
    public async Task Should_StillAllowTheTextElsewhereAndByHand_When_ItWasRejectedOnOneStory()
    {
        await Flow.FileStandardAsync();
        await Flow.RejectAsync("PAY-2", "Only a finance user can upload");

        var elsewhere = await Flow.Milo.FileAsync("PAY-4", FilingBodies.Criteria("Only a finance user can upload"), Cancellation);
        await Flow.AddCriterionByHandAsync("PAY-2", "Only a finance user can upload");
        var criteria = await Flow.CriteriaAsync("PAY-2");

        Assert.Multiple(() =>
        {
            Assert.That(FilingLines.Outcomes(elsewhere), Is.EqualTo(new[] { "Only a finance user can upload: added" }));
            Assert.That(
                criteria,
                Is.EqualTo(
                    new[]
                    {
                        "[x] A CSV upload creates one invoice per row",
                        "[ ] A row with no amount is reported",
                        "[ ] Only a finance user can upload",
                    }));
        });
    }

    [TestCase("MiloAssistant")]
    [TestCase("Ci")]
    [Category("AC6"), Category("TP-018")]
    public async Task Should_Answer403PersonRequired_When_ATokenRejects(string actor)
    {
        await Flow.FileStandardAsync();
        var ids = await Flow.IdsAsync("PAY-2", "Only a finance user can upload");

        var response = await Flow.As(Flow.Actor(actor)).RejectRawAsync("PAY-2", ids, Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("person-required"), response.Content);
            Assert.That(read.Waiting, Has.Count.EqualTo(7));
            Assert.That(read.RejectedCount, Is.Zero);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    [Category("AC13"), Category("TP-019")]
    public async Task Should_Answer409AndRejectNothing_When_AnItemWasSuperseded(bool withTheWaitingOne)
    {
        var ids = await Flow.SupersededIdsAsync(withTheWaitingOne);

        var response = await Flow.Milo.RejectRawAsync("PAY-2", ids, Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("proposal-superseded"), response.Content);
            Assert.That(FilingLines.Titles(read.Waiting), Is.EqualTo(new[] { "Uploads are logged" }));
            Assert.That(read.RejectedCount, Is.Zero);
        });
    }

    [TestCase("PAY-4")]
    [TestCase("OPS")]
    [Category("AC19"), Category("TP-019")]
    public async Task Should_Answer400OnTheFirstId_When_TheItemIsNotThisIssues(string source)
    {
        await Flow.FileStandardAsync();
        var foreign = await Flow.ForeignItemAsync(source);

        var response = await Flow.Milo.RejectRawAsync("PAY-2", [foreign], Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("itemIds[0]"), response.Content);
            Assert.That(read.Waiting, Has.Count.EqualTo(7));
            Assert.That(read.RejectedCount, Is.Zero);
        });
    }

    [TestCase(0)]
    [TestCase(28)]
    [Category("AC19"), Category("TP-019")]
    public async Task Should_Answer400_When_TheNumberOfIdsIsOutsideOneToTwentySeven(int count)
    {
        await Flow.FileStandardAsync();
        var ids = Enumerable.Range(0, count).Select(_ => Ids.NewId()).ToList();

        var response = await Flow.Milo.RejectRawAsync("PAY-2", ids, Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("itemIds"), response.Content);
            Assert.That(read.RejectedCount, Is.Zero);
        });
    }

    // ---- asking again: rounds ----

    [Test, Category("AC13"), Category("TP-013")]
    public async Task Should_ReplaceWhatWaitedAndKeepWhatWasRejected_When_ASecondFilingAddsItems()
    {
        await Flow.FileStandardAsync();
        var roundOne = (await Flow.WaitingAsync("PAY-2")).Select(item => item.Id).ToList();
        await Flow.RejectAsync("PAY-2", "Only a finance user can upload", "Parse the CSV file");

        var outcome = await Flow.Milo.FileAsync(
            "PAY-2",
            FilingBodies.Of(
                summary: "Round two",
                criteria:
                [
                    "only  A FINANCE user can upload",
                    "A file over 10 MB is refused",
                    "A duplicate invoice number is reported",
                    " a duplicate invoice number is reported ",
                ],
                issues:
                [
                    FilingBodies.Issue("Sub-task", "Parse the CSV file", stack: "Backend"),
                    FilingBodies.Issue("Sub-task", "Store imported invoices", stack: "Backend"),
                ]),
            Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Round, Is.EqualTo(2));
            Assert.That(
                outcome.Items.Select(item => item.Skipped),
                Is.EqualTo(
                    new RefinementSkipReason?[]
                    {
                        RefinementSkipReason.REJECTED_BEFORE, null, null, RefinementSkipReason.DUPLICATE,
                        RefinementSkipReason.REJECTED_BEFORE, null,
                    }));
            Assert.That(read.Latest?.Round, Is.EqualTo(2));
            Assert.That(read.Latest?.Summary, Is.EqualTo("Round two"));
            Assert.That(read.Latest?.Questions, Is.Empty);
            Assert.That(
                FilingLines.Titles(read.Waiting),
                Is.EqualTo(new[] { "A file over 10 MB is refused", "A duplicate invoice number is reported", "Store imported invoices" }));
            Assert.That(read.Waiting.Select(item => item.Id).Intersect(roundOne), Is.Empty);
            Assert.That(read.AcceptedCount, Is.Zero);
            Assert.That(read.RejectedCount, Is.EqualTo(2));
            Assert.That(read.Rejected, Is.EquivalentTo(new[] { "Only a finance user can upload", "Parse the CSV file" }));
        });
    }

    [Test, Category("AC13"), Category("TP-014")]
    public async Task Should_KeepWhatWaitsAndReplaceTheQuestions_When_ALaterFilingHoldsQuestionsAlone()
    {
        await Flow.FileStandardAsync();
        var before = (await Flow.WaitingAsync("PAY-2")).Select(item => item.Id).ToList();

        var outcome = await Flow.Milo.FileAsync(
            "PAY-2", FilingBodies.Of(questions: ["Which encoding does the file use?"]), Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Round, Is.EqualTo(2));
            Assert.That(read.Waiting.Select(item => item.Id), Is.EqualTo(before));
            Assert.That(read.Latest?.Questions, Is.EqualTo(new[] { "Which encoding does the file use?" }));
            Assert.That(read.Latest?.Summary, Is.Null);
        });
    }

    [Test, Category("AC13"), Category("TP-015")]
    public async Task Should_StoreNothing_When_EverythingIsSkippedAndNothingIsAsked()
    {
        await Flow.FileStandardAsync();
        var before = (await Flow.WaitingAsync("PAY-2")).Select(item => item.Id).ToList();

        var outcome = await Flow.Milo.FileAsync(
            "PAY-2",
            FilingBodies.Of(summary: "nothing new", criteria: ["A row with no amount is reported"], questions: ["  "]),
            Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.ProposalId, Is.Null);
            Assert.That(outcome.Round, Is.Null);
            Assert.That(FilingLines.Outcomes(outcome), Is.EqualTo(new[] { "A row with no amount is reported: EXISTS" }));
            Assert.That(read.Latest?.Round, Is.EqualTo(1));
            Assert.That(read.Latest?.Summary, Is.EqualTo("Criteria and three sub-tasks for the CSV import"));
            Assert.That(read.Latest?.Questions, Is.EqualTo(new[] { "What happens to a row whose invoice number already exists?" }));
            Assert.That(read.Waiting.Select(item => item.Id), Is.EqualTo(before));
        });
    }

    [Test, Category("AC13"), Category("TP-028")]
    public async Task Should_StoreTwoRounds_When_TwoFilingsAreSentTogether()
    {
        var outcomes = await Flow.FileTwiceAtOnceAsync();
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcomes.Select(outcome => outcome.Round), Is.EquivalentTo(new int?[] { 1, 2 }));
            Assert.That(read.Latest?.Round, Is.EqualTo(2));
            Assert.That(
                FilingLines.Titles(read.Waiting),
                Is.EqualTo(new[] { outcomes.Single(outcome => outcome.Round == 2).Items[0].Title }));
        });
    }

    // ---- the material ----

    [Test, Category("AC13"), Category("TP-016")]
    public async Task Should_ServeTheStoryAsItNowIs_When_TheMaterialIsRead()
    {
        await Flow.FileStandardAsync();
        await Flow.RejectAsync("PAY-2", "Only a finance user can upload");

        var material = await Flow.As(World.MiloAssistant).MaterialAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(material.Key, Is.EqualTo("PAY-2"));
            Assert.That(material.Title, Is.EqualTo("Import supplier invoices"));
            Assert.That(material.TypeName, Is.EqualTo("Story"));
            Assert.That(material.Level, Is.EqualTo(IssueLevel.STORY));
            Assert.That(
                material.Description,
                Is.EqualTo("Finance uploads a CSV of supplier invoices and each row becomes an invoice."));
            Assert.That(
                material.Criteria,
                Is.EqualTo(new[] { "A CSV upload creates one invoice per row", "A row with no amount is reported" }));
            Assert.That(
                material.Comments.Select(comment => (comment.Author?.Id, comment.Body)),
                Is.EqualTo(new[] { ((Guid?)World.Milo.Id, "Amounts are always in euros.") }));
            Assert.That((material.Parent?.Key, material.Parent?.Title), Is.EqualTo(("PAY-1", "Supplier payments")));
            Assert.That(
                material.Children.Select(child => (child.Key, child.Title, child.TypeName, child.StackName, child.Status)),
                Is.EqualTo(new[] { ("PAY-3", "Add the import endpoint", "Sub-task", (string?)"Backend", "To do") }));
            Assert.That(material.Pages.Select(page => page.Title), Is.EqualTo(new[] { "Invoice CSV format" }));
            Assert.That(
                material.AllowedTypes.Select(type => (type.Name, type.NeedsStack)), Is.EqualTo(new[] { ("Sub-task", true) }));
            Assert.That(material.Stacks, Is.EquivalentTo(new[] { "Backend", "Frontend" }));
            Assert.That(material.Accepted, Is.Empty);
            Assert.That(material.Rejected, Is.EqualTo(new[] { "Only a finance user can upload" }));
            Assert.That(
                material.Waiting,
                Is.EquivalentTo(
                    new[]
                    {
                        "A file over 10 MB is refused",
                        "A row with a bad date is reported with its line number",
                        "The upload shows how many rows were imported",
                        "Parse the CSV file",
                        "Store imported invoices",
                        "Build the upload screen",
                    }));
        });
    }

    [Test, Category("AC13"), Category("TP-016")]
    public async Task Should_AllowStoriesWithoutAStackAndTasksWithOne_When_TheMaterialOfAnEpicIsRead()
    {
        var material = await Flow.Milo.MaterialAsync("PAY-1", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(material.Level, Is.EqualTo(IssueLevel.EPIC));
            Assert.That(material.Parent, Is.Null);
            Assert.That(
                material.AllowedTypes.Select(type => (type.Name, type.NeedsStack)),
                Is.EquivalentTo(new[] { ("Story", false), ("Task", true), ("Bug", true), ("Spike", true) }));
        });
    }

    [Test, Category("AC13"), Category("TP-027")]
    public async Task Should_CutTheDescriptionAndTheComments_When_TheyAreOverWhatAJobTakes()
    {
        var key = await Flow.FileIssueAsync("Story", "A long story", parentKey: "PAY-1", description: FilingBodies.Text(8001));
        await Flow.CommentThirtyOneTimesAsync(key);

        var material = await Flow.Milo.MaterialAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(material.Description, Has.Length.EqualTo(8000));
            Assert.That(material.Comments, Has.Count.EqualTo(30));
            Assert.That(material.Comments[0].Body, Does.StartWith("Comment 02"));
            Assert.That(material.Comments[0].Body, Has.Length.EqualTo(2000));
            Assert.That(material.Comments[1].Body, Is.EqualTo("Comment 03"));
            Assert.That(material.Comments[29].Body, Is.EqualTo("Comment 31"));
        });
    }

    // ---- who files, and what the read says of an issue ----

    [TestCase("MiloAssistant")]
    [TestCase("Ci")]
    [Category("AC5"), Category("TP-017")]
    public async Task Should_StoreTheProposalAsAnAssistants_When_ATokenFiles(string actor)
    {
        var filer = Flow.Actor(actor);

        var outcome = await Flow.As(filer).FileAsync("PAY-2", FilingBodies.Standard(), Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);
        var keys = await Flow.ProjectIssueKeysAsync();

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Round, Is.EqualTo(1));
            Assert.That(FilingLines.Items(read.Waiting), Is.EqualTo(StandardItems));
            Assert.That(read.Latest?.ByAssistant, Is.True);
            Assert.That(keys, Is.EquivalentTo(new[] { "PAY-1", "PAY-2", "PAY-3", "PAY-4" }));
        });
    }

    [TestCase("Milo")]
    [TestCase("MiloAssistant")]
    [Category("AC2"), Category("AC22"), Category("TP-022")]
    public async Task Should_AnswerAnEmptyRefinement_When_TheStoryWasNeverRefined(string actor)
    {
        var read = await Flow.As(Flow.Actor(actor)).ReadAsync("PAY-4", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.Refinable, Is.True);
            Assert.That(read.BlockedBy, Is.Null);
            Assert.That(read.Latest, Is.Null);
            Assert.That(read.Waiting, Is.Empty);
            Assert.That(read.AcceptedCount, Is.Zero);
            Assert.That(read.RejectedCount, Is.Zero);
            Assert.That(read.Rejected, Is.Empty);
        });
    }

    [Test, Category("AC2"), Category("TP-022")]
    public async Task Should_SayNotRefinable_When_ASubTaskIsRead()
    {
        var read = await Flow.Milo.ReadAsync("PAY-3", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.Refinable, Is.False);
            Assert.That(read.BlockedBy, Is.EqualTo(RefinementBlocker.NOT_REFINABLE));
            Assert.That(read.Waiting, Is.Empty);
        });
    }

    // ---- done, frozen and not refinable ----

    [TestCase("done story", "issue-done")]
    [TestCase("done story in a cut release", "issue-done")]
    [TestCase("story in a cut release", "release-frozen")]
    [TestCase("story in a closed release", "release-frozen")]
    [TestCase("sub-task", "not-refinable")]
    [TestCase("done sub-task", "not-refinable")]
    [TestCase("bug", "not-refinable")]
    [Category("AC16"), Category("TP-020")]
    public async Task Should_Answer422AndStoreNothing_When_TheSubjectCannotBeRefined(string subject, string problem)
    {
        var key = await Flow.SubjectAsync(subject);

        var response = await Flow.Milo.FileRawAsync(key, FilingBodies.Criteria("Totals match"), Cancellation);
        var read = await Flow.Milo.ReadAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo(problem), response.Content);
            Assert.That(read.Latest, Is.Null);
            Assert.That(read.Waiting, Is.Empty);
        });
    }

    [TestCase("done story", RefinementBlocker.DONE)]
    [TestCase("done story in a cut release", RefinementBlocker.DONE)]
    [TestCase("story in a cut release", RefinementBlocker.RELEASE_FROZEN)]
    [TestCase("story in a closed release", RefinementBlocker.RELEASE_FROZEN)]
    [Category("AC16"), Category("TP-021")]
    public async Task Should_StillListAndRejectWhatWaits_When_TheStoryIsDoneOrFrozen(string subject, RefinementBlocker blocker)
    {
        await Flow.FileStandardAsync();
        var key = await Flow.SubjectAsync(subject);

        var read = await Flow.Milo.ReadAsync(key, Cancellation);
        RefinementView rejected = await Flow.RejectAsync(key, "Only a finance user can upload");

        Assert.Multiple(() =>
        {
            Assert.That(read.Refinable, Is.False);
            Assert.That(read.BlockedBy, Is.EqualTo(blocker));
            Assert.That(FilingLines.Items(read.Waiting), Is.EqualTo(StandardItems));
            Assert.That(rejected.Waiting, Has.Count.EqualTo(6));
            Assert.That(rejected.Rejected, Is.EqualTo(new[] { "Only a finance user can upload" }));
        });
    }

    // ---- isolation ----

    [TestCaseSource(typeof(FilingCases), nameof(FilingCases.OutsiderCells))]
    [Category("AC19"), Category("TP-023")]
    public async Task Should_Answer404AndChangeNothing_When_TheCallerCannotSeeTheProject(string actor, string operation)
    {
        await Flow.FileStandardAsync();
        var waiting = (await Flow.WaitingAsync("PAY-2")).Select(item => item.Id).ToList();
        var token = Flow.Actor(actor).Token;

        var response = await Flow.SendAsync(operation, token, "PAY-2", waiting[0]);
        var unknown = await Flow.SendAsync(operation, token, "PAY-999", waiting[0]);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(response.Content, Is.EqualTo(unknown.Content));
            Assert.That(read.Latest?.Round, Is.EqualTo(1));
            Assert.That(read.Waiting.Select(item => item.Id), Is.EqualTo(waiting));
            Assert.That(read.RejectedCount, Is.Zero);
        });
    }

    [TestCase("read")]
    [TestCase("material")]
    [TestCase("file")]
    [TestCase("reject")]
    [Category("AC19"), Category("TP-023")]
    public async Task Should_Answer401AndStoreNothing_When_NobodyIsSignedIn(string operation)
    {
        var response = await Flow.SendAsync(operation, string.Empty, "PAY-2", Ids.NewId());
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
            Assert.That(read.Latest, Is.Null);
        });
    }

    // ---- history ----

    [Test, Category("AC20"), Category("TP-024")]
    public async Task Should_RecordWhoProposedAndWhoRejected_When_TheTrailIsRead()
    {
        await Flow.FileStandardAsync();
        await Flow.RejectAsync("PAY-2", "Only a finance user can upload");
        await Flow.Milo.FileAsync("PAY-2", FilingBodies.Criteria("A row with no amount is reported"), Cancellation);
        await Flow.As(World.Mara).FileAsync("PAY-2", FilingBodies.Criteria("Uploads are logged"), Cancellation);

        var proposed = await Access.AuditRowsAsync(World.Company, "issue.refinement_proposed", Cancellation);
        var rejected = await Access.AuditRowsAsync(World.Company, "issue.refinement_rejected", Cancellation);
        var issueId = await TrackerRows.IssueIdAsync(World.Company, "PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                proposed.Select(row => row.ActorTokenId), Is.EquivalentTo(new Guid?[] { World.MiloAssistantTokenId, null }));
            Assert.That(
                proposed.Where(row => row.ActorTokenId is null).Select(row => row.ActorUserId),
                Is.EqualTo(new Guid?[] { World.Mara.Id }));
            Assert.That(
                rejected.Select(row => (row.ActorUserId, row.ActorTokenId)),
                Is.EqualTo(new[] { ((Guid?)World.Milo.Id, (Guid?)null) }));
            Assert.That(proposed.Concat(rejected).Select(row => row.ProjectId), Is.All.EqualTo(World.Project));
            Assert.That(proposed.Concat(rejected).Select(row => row.TargetIds.Contains(issueId)), Is.All.True);
        });
    }

    // ---- limits ----

    [Test, Category("AC23"), Category("TP-025")]
    public async Task Should_KeepFifteenCriteriaTwelveIssuesAndTenQuestions_When_AFilingIsOverEveryLimit()
    {
        var outcome = await Flow.Milo.FileAsync("PAY-2", FilingBodies.OverEveryLimit(), Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                FilingLines.Outcomes(outcome).Where(line => !line.EndsWith(": added", StringComparison.Ordinal)),
                Is.EqualTo(new[] { "A row with no amount is reported: EXISTS", "Rule 16: TOO_MANY", "Step 13: TOO_MANY" }));
            Assert.That(read.Waiting.Count(item => item.Kind == RefinementItemKind.CRITERION), Is.EqualTo(15));
            Assert.That(read.Waiting.Count(item => item.Kind == RefinementItemKind.ISSUE), Is.EqualTo(12));
            Assert.That((read.Waiting[0].Title, read.Waiting[14].Title), Is.EqualTo(("Rule 01", "Rule 15")));
            Assert.That((read.Waiting[15].Title, read.Waiting[26].Title), Is.EqualTo(("Step 01", "Step 12")));
            Assert.That(read.Latest?.Questions, Has.Count.EqualTo(10));
            Assert.That((read.Latest?.Questions[0], read.Latest?.Questions[9]), Is.EqualTo(("Q01", "Q10")));
        });
    }

    [TestCaseSource(typeof(FilingCases), nameof(FilingCases.TextLimits))]
    [Category("AC2"), Category("TP-026")]
    public async Task Should_StoreTheFiling_When_ATextIsAtItsLimit(CaseBody atLimit, CaseBody overLimit, string field)
    {
        var outcome = await Flow.Milo.FileAsync("PAY-2", atLimit, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(outcome.Round, Is.EqualTo(1), field);
            Assert.That(outcome.Items.Select(item => item.Added), Is.EqualTo(new[] { true }), field);
        });
    }

    [TestCaseSource(typeof(FilingCases), nameof(FilingCases.TextLimits))]
    [Category("AC2"), Category("TP-026")]
    public async Task Should_Answer400NamingTheFieldAndStoreNothing_When_ATextIsOverItsLimit(
        CaseBody atLimit, CaseBody overLimit, string field)
    {
        var response = await Flow.Milo.FileRawAsync("PAY-2", overLimit, Cancellation);
        var read = await Flow.Milo.ReadAsync("PAY-2", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Has.Some.StartsWith(field), response.Content);
            Assert.That(read.Latest, Is.Null);
        });
    }
}
