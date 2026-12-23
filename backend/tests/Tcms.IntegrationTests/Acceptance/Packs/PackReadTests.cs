using System.Net;
using System.Text.RegularExpressions;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Packs;

/// <summary>
/// Reading a part: its material, its questions, what went stale, what moved and what each release state allows (spec
/// <c>docs/specs/2026-12-20-area-packs-design.md</c>, AC4, AC8, AC10, AC17 and AC18; cases <c>docs/test-cases/044-area-packs.md</c>).
/// </summary>
public sealed class PackReadTests : PackEntryTest
{
    [Test, Category("AC4"), Category("TP-007")]
    public async Task Should_CarryEverythingAWriterMayUse_When_ThePartsMaterialIsRead()
    {
        var shop = await PackEntryMaterialShopAsync();

        var response = await AssistantPacks.MaterialRawAsync(Release, Payments, 1, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var material = ApiClient.Deserialize<PackMaterial>(response);
        Assert.That(material.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { shop.Story, shop.Receipt }));
        var story = material.Issues[0];
        var receipt = material.Issues[1];
        Assert.Multiple(() =>
        {
            Assert.That(story.Title, Is.EqualTo("Refund a card payment"));
            Assert.That(story.Type.Name, Is.EqualTo("Story"));
            Assert.That(story.Summary, Is.EqualTo("Support can refund a card payment."));
            Assert.That(story.Description, Is.EqualTo("Support refunds a card payment from the payment page."));
            Assert.That(
                story.AcceptanceCriteria,
                Is.EqualTo(new[] { "A refund above 500.00 EUR needs a second approver.", "A refund is refused 31 days after payment." }));
            Assert.That(
                story.Comments.Select(comment => (comment.Author?.Id, comment.At, comment.Body)),
                Is.EqualTo(new[] { ((Guid?)World.Member.Id, TargetNow, "Refunds go back to the original card only.") }));
            Assert.That(
                Regex.Count(response.Content ?? string.Empty, "Refunds go back to the original card only"),
                Is.EqualTo(1),
                "a comment's text arrives only in comments");
            Assert.That(story.Parent?.Key, Is.EqualTo(shop.Epic));
            Assert.That(story.Parent?.Title, Is.EqualTo("Refunds and receipts"));
            Assert.That(story.Parent?.AcceptanceCriteria, Is.EqualTo(new[] { "Every money movement is logged." }));
            Assert.That(
                story.Tasks.Select(task => (task.Key, task.Title, task.Description)),
                Is.EqualTo(new[] { (shop.Task, "Refund endpoint", (string?)"POST /refunds with the payment id and amount.") }));
            Assert.That(
                story.Specs.Select(spec => (spec.PageKey, spec.Excerpt, spec.Url)),
                Is.EquivalentTo(new[]
                {
                    ((string?)shop.Page.Key, (string?)"Partial refunds are allowed.", (string?)null),
                    (null, null, "https://example.test/psp-rules"),
                }));
            Assert.That(
                story.Specs.Where(spec => spec.PageKey == shop.Page.Key).Select(spec => spec.Title),
                Is.EqualTo(new[] { "Refund policy" }));
            Assert.That(story.Files, Is.EqualTo(new[] { "refund-screen.png" }));
            Assert.That(story.Needs, Is.Empty);
            Assert.That(story.Verdicts, Is.Empty);
            Assert.That(receipt.Title, Is.EqualTo("Email the receipt"));
            Assert.That(
                receipt.Needs.Select(need => (need.Key, need.Stack?.Name, need.Behind)),
                Is.EqualTo(new[] { (shop.Button, (string?)"Frontend", true) }));
            Assert.That(material.Issues.Select(issue => issue.StackName), Is.All.EqualTo("Backend"));
            Assert.That(material.Issues.Select(issue => issue.MaterialVersion), Is.All.Not.Empty);
            Assert.That(material.Issues.Select(issue => issue.Write), Is.All.True);
        });
    }

    [Test, Category("AC17"), Category("TP-016")]
    public async Task Should_ReadEveryQuestionInTheReleasePagesOrder_When_ThePartsEntriesHaveQuestions()
    {
        var keys = await PackEntryCutAsync("Refund a card payment", "Email the receipt");
        await AssistantPacks.SaveAsync(
            Release,
            keys[1],
            PackEntryBodies.Entry("The receipt is emailed.").With(
                "questions",
                new[] { PackEntryBodies.Question("Is the receipt sent for a part refund?", "Yes, one receipt each time.") }),
            Cancellation);
        await AssistantPacks.SaveAsync(
            Release,
            keys[0],
            PackEntryBodies.Entry("Refunds go back to the card.").With(
                "questions",
                new[]
                {
                    PackEntryBodies.Question("Is a refund of exactly 500.00 EUR approved by one person?", "Yes, one approver is enough."),
                    PackEntryBodies.Question("Does day 31 count from midnight?", "Yes, midnight UTC."),
                }),
            Cancellation);

        var pack = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);
        var noPart = await MemberPacks.PackRawAsync(Release, Payments, 2, Cancellation);
        var noPartMaterial = await MemberPacks.MaterialRawAsync(Release, Payments, 2, Cancellation);
        var noPartNote = await MemberPacks.NoteRawAsync(Release, PackEntryBodies.Note(Payments, 2, "No such part."), Cancellation);
        var emptyArea = await MemberPacks.PackRawAsync(Release, Search, 1, Cancellation);
        var unknownArea = await MemberPacks.PackRawAsync(Release, Ids.NewId(), 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(pack.Issues.Select(issue => issue.Key), Is.EqualTo(keys));
            Assert.That(
                pack.Issues[0].Entry?.Questions.Select(open => (open.Question, open.Assume)),
                Is.EqualTo(new[]
                {
                    ("Is a refund of exactly 500.00 EUR approved by one person?", "Yes, one approver is enough."),
                    ("Does day 31 count from midnight?", "Yes, midnight UTC."),
                }));
            Assert.That(
                pack.Issues[1].Entry?.Questions.Select(open => (open.Question, open.Assume)),
                Is.EqualTo(new[] { ("Is the receipt sent for a part refund?", "Yes, one receipt each time.") }));
            Assert.That(noPart.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noPart.Content);
            Assert.That(noPartMaterial.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noPartMaterial.Content);
            Assert.That(noPartNote.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noPartNote.Content);
            Assert.That(emptyArea.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), emptyArea.Content);
            Assert.That(unknownArea.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), unknownArea.Content);
        });
    }

    [Test, Category("AC8"), Category("TP-017")]
    public async Task Should_SayTheIssueChanged_When_SomethingTheEntryWasWrittenFromChanged()
    {
        var shop = await PackEntryChangeShopAsync();
        var issues = Api.Issues(World.Member.Token);
        var before = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);

        await issues.UpdateAsync(shop.Retitled, new CaseBody().With("title", "Refund a card payment in part"), Cancellation);
        await issues.UpdateAsync(shop.Redescribed, new CaseBody().With("description", "The receipt goes to the payer."), Cancellation);
        await issues.UpdateAsync(
            shop.CriterionEdited,
            new CaseBody().With(
                "acceptanceCriteria",
                new[] { new CaseBody().With("text", "A refund is refused 30 days after payment.").With("done", false) }),
            Cancellation);
        await issues.UpdateAsync(
            shop.CriterionAdded,
            new CaseBody().With(
                "acceptanceCriteria",
                new[]
                {
                    new CaseBody().With("text", "A refund is refused 31 days after payment.").With("done", false),
                    new CaseBody().With("text", "A second refund of one payment is refused.").With("done", false),
                }),
            Cancellation);
        await issues.UpdateAsync(shop.TaskRetitled, new CaseBody().With("title", "Refund endpoint, version two"), Cancellation);
        await issues.UpdateAsync(
            shop.TaskRedescribed, new CaseBody().With("description", "GET /payments.csv, one row each."), Cancellation);
        await Api.DocPages(World.Manager.Token).EditAsync(
            World.Project,
            shop.Page.Id,
            DocPageBodies.WithBlocks("Refund policy", DocPageBodies.Paragraph(shop.Page.Blocks[0].Id, "Partial refunds are refused.")),
            Cancellation);
        await PackEntryMirrorLinksAsync();
        await MemberVerdicts.RecordAsync(Release, shop.Failed, VerdictBodies.Failed("Receipt total is wrong"), Cancellation);
        await issues.CommentAsync(shop.Commented, "Only the last year is listed.", Cancellation);
        await issues.EditCommentAsync(shop.CommentEdited, shop.Comment, "Reasons are required.", Cancellation);
        await MemberVerdicts.RecordAsync(Release, shop.Passed, VerdictBodies.Passed(), Cancellation);
        await issues.UpdateAsync(shop.Passed, new CaseBody().With("assigneeId", World.Manager.Id), Cancellation);
        var screen = await VerdictDraftAsync(World.Member, "search.png", "image/png");
        await Api.IssueFiles(World.Member.Token).AttachAsync(shop.Passed, [screen], Cancellation);
        await issues.UpdateAsync(shop.Restored, new CaseBody().With("title", "Refund filters, sorted"), Cancellation);
        await issues.UpdateAsync(shop.Restored, new CaseBody().With("title", "Refund filters"), Cancellation);
        var after = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.Issues.Select(issue => issue.Entry?.ChangedSince), Is.EqualTo(Enumerable.Repeat<bool?>(false, 13)));
            Assert.That(
                after.Issues.Where(issue => issue.Entry?.ChangedSince == true).Select(issue => issue.Key),
                Is.EquivalentTo(new[]
                {
                    shop.Retitled, shop.Redescribed, shop.CriterionEdited, shop.CriterionAdded, shop.TaskRetitledStory,
                    shop.TaskRedescribedStory, shop.Linked, shop.Failed, shop.Commented, shop.CommentEdited,
                }));
            Assert.That(
                after.Issues.Where(issue => issue.Entry?.ChangedSince == false).Select(issue => issue.Key),
                Is.EquivalentTo(new[] { shop.Untouched, shop.Passed, shop.Restored }));
            Assert.That(after.Issues.Select(issue => issue.Entry?.RedraftRequested), Is.EqualTo(Enumerable.Repeat<bool?>(false, 13)));
        });
    }

    [Test, Category("AC10"), Category("TP-018")]
    public async Task Should_TakeItsEntryWithIt_When_AnIssueMovesToAnotherPartAndThenAnotherArea()
    {
        await PackEntrySplitAsync(2);
        var keys = await PackEntryCutAsync("Refund a card payment", "Staff refund list", "Export payments as CSV");
        var (stays, moves, last) = (keys[0], keys[1], keys[2]);
        var held = (await MemberPacks.SaveAsync(Release, moves, PackEntryBodies.Entry("Nora's line"), Cancellation)).Entry;

        await new AreaClient(Api, World.Member.Token).MovePartAsync(Release, moves, 2, Cancellation);
        var left = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);
        var arrived = await MemberPacks.PackAsync(Release, Payments, 2, Cancellation);
        await Api.Issues(World.Member.Token).UpdateAsync(moves, new CaseBody().With("areaId", Checkout), Cancellation);
        var otherArea = await MemberPacks.PackAsync(Release, Checkout, 1, Cancellation);
        var leftAgain = await MemberPacks.PackAsync(Release, Payments, 2, Cancellation);

        var inThePart = arrived.Issues.SingleOrDefault(issue => issue.Key == moves)?.Entry;
        var inTheArea = otherArea.Issues.SingleOrDefault(issue => issue.Key == moves)?.Entry;
        Assert.Multiple(() =>
        {
            Assert.That(left.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { stays }));
            Assert.That(arrived.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { moves, last }));
            Assert.That(
                (inThePart?.Body, inThePart?.Held, inThePart?.EditedBy?.Id, inThePart?.LockVersion),
                Is.EqualTo(((string?)"Nora's line", (bool?)true, (Guid?)World.Member.Id, held?.LockVersion)));
            Assert.That(otherArea.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { moves }));
            Assert.That(
                (inTheArea?.Body, inTheArea?.Held, inTheArea?.EditedBy?.Id, inTheArea?.LockVersion),
                Is.EqualTo(((string?)"Nora's line", (bool?)true, (Guid?)World.Member.Id, held?.LockVersion)));
            Assert.That(leftAgain.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { last }));
        });
    }

    [Test, Category("AC18"), Category("TP-019")]
    public async Task Should_BeReadAndNotChanged_When_TheReleaseIsClosed()
    {
        var key = (await PackEntryCutAsync("Staff refund list"))[0];
        await MemberPacks.SaveAsync(Release, key, PackEntryBodies.Entry("Nora's line"), Cancellation);
        await ManagerPacks.NoteAsync(Release, PackEntryBodies.Note(Payments, 1, "Use the sandbox shop."), Cancellation);
        await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Passed(), Cancellation);
        var steps = new StepClient(Api, World.Member.Token);
        await steps.MarkAsync(Release, StepBodies.Step([]), Cancellation);
        await steps.SmokeAsync(Release, StepBodies.Smoke("PASS"), Cancellation);
        await steps.CloseAsync(Release, StepBodies.Step([]), Cancellation);
        var outsider = PackEntryAs(World.Outsider);
        var noGrant = PackEntryAs(World.NoGrant);
        var write = PackEntryBodies.Entry("Too late");

        var material = await MemberPacks.MaterialAsync(Release, Payments, 1, Cancellation);
        var save = await MemberPacks.SaveRawAsync(Release, key, write, Cancellation);
        var assistantSave = await AssistantPacks.SaveRawAsync(Release, key, write, Cancellation);
        var note = await ManagerPacks.NoteRawAsync(Release, PackEntryBodies.Note(Payments, 1, "Too late"), Cancellation);
        RestSharp.RestResponse[] foreign =
        [
            await outsider.PackRawAsync(Release, Payments, 1, Cancellation),
            await outsider.MaterialRawAsync(Release, Payments, 1, Cancellation),
            await outsider.SaveRawAsync(Release, key, write, Cancellation),
            await noGrant.PackRawAsync(Release, Payments, 1, Cancellation),
            await noGrant.MaterialRawAsync(Release, Payments, 1, Cancellation),
            await noGrant.SaveRawAsync(Release, key, write, Cancellation),
        ];
        var pack = await MemberPacks.PackAsync(Release, Payments, 1, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(material.Issues.Select(issue => issue.Key), Is.EqualTo(new[] { key }));
            AssertProblem(save, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(assistantSave, HttpStatusCode.UnprocessableEntity, "release-frozen");
            AssertProblem(note, HttpStatusCode.UnprocessableEntity, "release-frozen");
            Assert.That(foreign.Select(response => response.StatusCode), Is.All.EqualTo(HttpStatusCode.NotFound));
            Assert.That(pack.Issues.Select(issue => issue.Entry?.Body), Is.EqualTo(new[] { "Nora's line" }));
            Assert.That(pack.Note, Is.EqualTo("Use the sandbox shop."));
        });
    }

    [Test, Category("AC18"), Category("TP-020")]
    public async Task Should_Answer422ReleaseNotCut_When_TheReleaseIsOpen()
    {
        var key = await VerdictDoneAsync("Staff refund list", Payments);

        var pack = await MemberPacks.PackRawAsync(Release, Payments, 1, Cancellation);
        var material = await MemberPacks.MaterialRawAsync(Release, Payments, 1, Cancellation);
        var save = await MemberPacks.SaveRawAsync(Release, key, PackEntryBodies.Entry("Too early"), Cancellation);
        var note = await MemberPacks.NoteRawAsync(Release, PackEntryBodies.Note(Payments, 1, "Too early"), Cancellation);

        Assert.Multiple(() =>
        {
            AssertProblem(pack, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            AssertProblem(material, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            AssertProblem(save, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            AssertProblem(note, HttpStatusCode.UnprocessableEntity, "release-not-cut");
        });
    }
}
