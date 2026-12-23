using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// Plan 047 Q1: suggesting existing cases for an issue, deciding them and adding links (test plan 047 TP-007 to TP-016).
/// </summary>
public sealed class CaseSuggestionTests : SuggestTest
{
    private const string Accepted = "issue.case_suggestion_accepted";

    private const string Rejected = "issue.case_suggestion_rejected";

    [Test, Category("AC1"), Category("TP-007")]
    public async Task Should_GiveTheIssueAndItsAreasLiveCasesNewestFirst_When_TheMaterialIsRead()
    {
        var cases = await SuggestShopAsync();
        await SuggestSeedCaseAsync(SuggestRow(9, "Refund by cheque") with { Deleted = true }, Payments);
        await Seed.CaseTagAsync(World.Company, cases[1].Id, "refunds", Cancellation);
        var epic = await SuggestFileAsync("Epic", "Payments", body => body
            .With("description", "Everything about money in and out.")
            .With("acceptanceCriteria", new[] { "Every money movement is logged." }));
        var story = await SuggestFileAsync("Story", "Refund a card payment", body => body
            .With("parentKey", epic)
            .With("areaId", Payments)
            .With("summary", "Support can refund a card payment.")
            .With("description", "Support refunds a card payment from the payment page.")
            .With(
                "acceptanceCriteria",
                new[]
                {
                    "A full refund returns the whole amount to the card.",
                    "A refund above 500.00 EUR needs a second approver.",
                    "The customer gets a receipt by email.",
                }));
        var endpoint = await SuggestFileAsync("Sub-task", "Refund endpoint", body => body
            .With("parentKey", story)
            .With("description", "POST /refunds with the payment id and amount."));
        var button = await SuggestFileAsync("Sub-task", "Refund button", body => body
            .With("parentKey", story)
            .With("description", "A button on the payment page."));
        var sessions = await SuggestIssueAsync("Delete stale sessions nightly", null);
        await Api.Issues(World.Member.Token).CommentAsync(story, "Refunds go back to the original card only.", Cancellation);
        await SuggestLinkByHandAsync(story, cases[4]);
        await MemberSuggestions.RejectAsync(story, await SuggestOneAsync(story, cases[2]), Cancellation);
        await SuggestWaitingAsync(story, cases[3]);
        await SuggestProposalAsync(story, "Refund is logged", rejected: false);
        await SuggestProposalAsync(story, "Refund is audited", rejected: true);
        await SuggestChangedAtAsync(cases[5], 1);
        await SuggestChangedAtAsync(cases[1], 2);
        await SuggestChangedAtAsync(cases[2], 3);
        await SuggestChangedAtAsync(cases[3], 4);
        await SuggestChangedAtAsync(cases[4], 5);
        await SuggestChangedAtAsync(cases[8], 7);
        await SuggestChangedAtAsync(cases[7], 8);
        await SuggestChangedAtAsync(cases[6], 9);

        var material = await AssistantSuggestions.MaterialAsync(story, Cancellation);
        var unsorted = await AssistantSuggestions.MaterialAsync(sessions, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(material.Key, Is.EqualTo(story));
            Assert.That(material.Title, Is.EqualTo("Refund a card payment"));
            Assert.That(material.Type.Name, Is.EqualTo("Story"));
            Assert.That(material.Summary, Is.EqualTo("Support can refund a card payment."));
            Assert.That(material.Description, Is.EqualTo("Support refunds a card payment from the payment page."));
            Assert.That(
                material.AcceptanceCriteria,
                Is.EqualTo(new[]
                {
                    "A full refund returns the whole amount to the card.",
                    "A refund above 500.00 EUR needs a second approver.",
                    "The customer gets a receipt by email.",
                }));
            Assert.That(material.Comments.Select(comment => comment.Body), Is.EqualTo(new[] { "Refunds go back to the original card only." }));
            Assert.That(material.Comments.Select(comment => comment.Author?.Id), Is.EqualTo(new Guid?[] { World.Member.Id }));
            Assert.That(material.Parent?.Key, Is.EqualTo(epic));
            Assert.That(material.Parent?.Title, Is.EqualTo("Payments"));
            Assert.That(material.Parent?.Description, Is.EqualTo("Everything about money in and out."));
            Assert.That(material.Parent?.AcceptanceCriteria, Is.EqualTo(new[] { "Every money movement is logged." }));
            Assert.That(
                material.Tasks.Select(task => (task.Key, task.Title, task.Description)),
                Is.EquivalentTo(new (string, string, string?)[]
                {
                    (endpoint, "Refund endpoint", "POST /refunds with the payment id and amount."),
                    (button, "Refund button", "A button on the payment page."),
                }));
            Assert.That(material.Sheet, Is.Null, "no sheet was written yet");
            Assert.That(material.AreaId, Is.EqualTo(Payments));
            Assert.That(material.AreaName, Is.EqualTo("Payments"));
            Assert.That(
                material.Candidates.Select(candidate => candidate.Key),
                Is.EqualTo(new[] { "TC-4", "TC-3", "TC-2", "TC-1", "TC-5" }),
                "the area's live cases that are not deprecated, the most recently changed first");
            Assert.That(material.CandidatesTruncated, Is.False);
            Assert.That(material.Linked, Is.EqualTo(new[] { "TC-4" }));
            Assert.That(material.Decided, Is.EqualTo(new[] { "TC-2" }), "a waiting suggestion is not decided");
            Assert.That(material.ProposedTitles, Is.EquivalentTo(new[] { "Refund is logged", "Refund is audited" }));
        });

        var first = material.Candidates.Single(candidate => candidate.Key == "TC-1");
        Assert.Multiple(() =>
        {
            Assert.That(first.Title, Is.EqualTo("Refund a card payment in full"));
            Assert.That(first.Objective, Is.EqualTo("Money goes back to the card"));
            Assert.That(first.Priority, Is.EqualTo(Priority.HIGH));
            Assert.That(first.LifecycleStatus, Is.EqualTo(LifecycleStatus.APPROVED));
            Assert.That(first.Tags, Is.EqualTo(new[] { "refunds" }));
            Assert.That(unsorted.AreaId, Is.Null);
            Assert.That(unsorted.AreaName, Is.Null);
            Assert.That(unsorted.Candidates, Is.Empty, "an issue with no area has no candidates");
            Assert.That(unsorted.CandidatesTruncated, Is.False);
            Assert.That(unsorted.Parent, Is.Null);
            Assert.That(unsorted.Tasks, Is.Empty);
        });

        foreach (var key in new[] { story, endpoint, button })
        {
            await InAsync(key, Backend);
            await DoneAsync(key);
        }

        await CutAsync(Release);
        await new PackEntryClient(Api, World.Member.Token).SaveAsync(
            Release,
            story,
            PackEntryBodies.Entry("Check a full and a partial refund.")
                .With("questions", new[] { PackEntryBodies.Question("Which card gets the money?", "The original card.") }),
            Cancellation);

        var written = await AssistantSuggestions.MaterialAsync(story, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(written.Sheet?.Body, Is.EqualTo("Check a full and a partial refund."));
            Assert.That(
                written.Sheet?.Questions.Select(question => (question.Question, question.Assume)),
                Is.EqualTo(new[] { ("Which card gets the money?", "The original card.") }));
        });
    }

    [Test, Category("AC1"), Category("AC3"), Category("TP-008")]
    public async Task Should_ListWhatAnAssistantSuggestedByCaseKey_When_ItIsStillWorthReviewing()
    {
        var cases = await SuggestShopAsync();
        var list = await SuggestIssueAsync("Staff refund list", Payments);
        var sessions = await SuggestIssueAsync("Delete stale sessions nightly", null);
        var cache = await SuggestIssueAsync("Cache the build", Payments);

        var response = await AssistantSuggestions.SuggestRawAsync(
            list, [("TC-4", "Checks the receipt"), ("TC-1", "  Checks the full refund  ")], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var outcome = ApiClient.Deserialize<CaseSuggestionsOutcome>(response);
        using var sent = JsonDocument.Parse(ApiClient.Body(response));
        var waiting = await MemberSuggestions.ListAsync(list, Cancellation);
        var linked = await SuggestLinkedKeysAsync(list);
        Assert.Multiple(() =>
        {
            Assert.That(Lines(outcome), Is.EqualTo(new[] { "TC-4 added", "TC-1 added" }), "one outcome per case, in the order sent");
            Assert.That(
                sent.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("skipped").ValueKind),
                Is.EqualTo(new[] { JsonValueKind.Null, JsonValueKind.Null }),
                "an added case carries skipped: null");
            Assert.That(waiting.Select(item => item.CaseKey), Is.EqualTo(new[] { "TC-1", "TC-4" }), "ordered by case key");
            Assert.That(waiting.Select(item => item.CaseId), Is.EqualTo(new[] { cases[1].Id, cases[4].Id }));
            Assert.That(waiting.Select(item => item.CaseTitle), Is.EqualTo(new[] { "Refund a card payment in full", "Refund receipt is emailed" }));
            Assert.That(waiting.Select(item => item.Reason), Is.EqualTo(new[] { "Checks the full refund", "Checks the receipt" }), "trimmed");
            Assert.That(waiting.Select(item => item.CreatedBy?.Id), Is.EqualTo(new Guid?[] { World.Member.Id, World.Member.Id }), "the token's owner");
            Assert.That(waiting.Select(item => item.Id), Is.Unique.And.Not.Contains(Guid.Empty));
            Assert.That(linked, Is.Empty, "nothing is linked until a person accepts");
        });

        var anywhere = await AssistantSuggestions.SuggestAsync(
            sessions, [("TC-7", "Ends the session"), ("TC-8", "Locks the account")], Cancellation);

        Assert.That(Lines(anywhere), Is.EqualTo(new[] { "TC-7 added", "TC-8 added" }), "with no area any case of the project is taken");

        await SuggestWaitingAsync(cache, cases[1], cases[2]);
        await Api.Cases(World.Member.Token).DeleteAsync(World.Project, cases[1].Id, HttpStatusCode.NoContent, Cancellation);
        await SuggestLinkByHandAsync(cache, cases[2]);

        Assert.That(await SuggestWaitingKeysAsync(cache), Is.Empty, "one case was deleted and the other linked by hand");

        var refused = await SuggestIssueAsync("Export refunds", Payments);
        (string Case, (string, string)[] Suggestions)[] rows =
        [
            ("no suggestion", []),
            ("21 suggestions", Unknown(21)),
            ("a blank reason", [("TC-3", "   ")]),
            ("a reason of 501 characters", [("TC-3", new string('r', 501))]),
        ];
        foreach (var (name, suggestions) in rows)
        {
            var answer = await AssistantSuggestions.SuggestRawAsync(refused, suggestions, Cancellation);
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"{name}: {answer.Content}");
        }

        Assert.That(await SuggestWaitingKeysAsync(refused), Is.Empty, "a 400 files nothing");

        var atTheEdges = await AssistantSuggestions.SuggestAsync(
            refused, [("TC-3", "r"), ("TC-4", new string('r', 500))], Cancellation);
        var twenty = await AssistantSuggestions.SuggestAsync(refused, Unknown(20), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(Lines(atTheEdges), Is.EqualTo(new[] { "TC-3 added", "TC-4 added" }), "1 and 500 characters are a reason");
            Assert.That(twenty.Items, Has.Count.EqualTo(20), "20 suggestions are one request");
        });
    }

    [Test, Category("AC4"), Category("TP-009")]
    public async Task Should_LinkTheCaseAtOnce_When_APersonAcceptsItsSuggestion()
    {
        var cases = await SuggestShopAsync();
        var list = await SuggestIssueAsync("Staff refund list", Payments);
        var suggestion = await SuggestOneAsync(list, cases[1]);

        var after = await MemberSuggestions.AcceptAsync(list, suggestion, Cancellation);

        var linked = await SuggestLinkedKeysAsync(list);
        var waiting = await SuggestWaitingKeysAsync(list);
        var records = await Access.AuditRowsAsync(World.Company, Accepted, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(after.Select(item => item.CaseKey), Is.EqualTo(new[] { "TC-1" }), "the issue's linked cases are the answer");
            Assert.That(after.Select(item => item.CaseId), Is.EqualTo(new[] { cases[1].Id }));
            Assert.That(linked, Is.EqualTo(new[] { "TC-1" }));
            Assert.That(waiting, Is.Empty);
            Assert.That(records.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }), "one audit row");
        });

        var again = await MemberSuggestions.AcceptAsync(list, suggestion, Cancellation);
        var rejected = await MemberSuggestions.RejectRawAsync(list, suggestion, Cancellation);

        AssertProblem(rejected, HttpStatusCode.Conflict, "already-decided");
        var kept = await SuggestLinkedKeysAsync(list);
        Assert.Multiple(() =>
        {
            Assert.That(again.Select(item => item.CaseKey), Is.EqualTo(new[] { "TC-1" }), "linked once");
            Assert.That(kept, Is.EqualTo(new[] { "TC-1" }));
        });
    }

    [Test, Category("AC4"), Category("TP-010")]
    public async Task Should_NeverSuggestTheCaseAgain_When_APersonRejectsItsSuggestion()
    {
        var cases = await SuggestShopAsync();
        var list = await SuggestIssueAsync("Staff refund list", Payments);
        var suggestion = await SuggestOneAsync(list, cases[2]);

        var after = await MemberSuggestions.RejectAsync(list, suggestion, Cancellation);

        var waiting = await SuggestWaitingKeysAsync(list);
        var records = await Access.AuditRowsAsync(World.Company, Rejected, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(after, Is.Empty, "nothing is linked");
            Assert.That(waiting, Is.Empty);
            Assert.That(records.Select(row => row.ActorUserId), Is.EqualTo(new Guid?[] { World.Member.Id }), "one audit row");
        });

        var resent = await AssistantSuggestions.SuggestAsync(list, [("TC-2", "Checks the remainder")], Cancellation);
        var accepted = await MemberSuggestions.AcceptRawAsync(list, suggestion, Cancellation);

        Assert.That(Lines(resent), Is.EqualTo(new[] { "TC-2 ALREADY_DECIDED" }));
        AssertProblem(accepted, HttpStatusCode.Conflict, "already-decided");

        var again = await MemberSuggestions.RejectAsync(list, suggestion, Cancellation);
        await SuggestLinkByHandAsync(list, cases[2]);

        var linked = await SuggestLinkedKeysAsync(list);
        Assert.Multiple(() =>
        {
            Assert.That(again, Is.Empty, "rejecting again changes nothing");
            Assert.That(linked, Is.EqualTo(new[] { "TC-2" }), "a rejected case can still be linked by hand");
        });
    }

    [Test, Category("AC5"), Category("TP-011")]
    public async Task Should_KeepWhatIsLinkedAndRefuseAForeignCaseWhole_When_LinksAreAdded()
    {
        var cases = await SuggestShopAsync();
        var elsewhere = await SuggestSeedCaseAsync(SuggestRow(20, "A case of the other project"), null, World.OtherProject);
        var list = await SuggestIssueAsync("Staff refund list", Payments);
        await SuggestLinkByHandAsync(list, cases[1]);

        var added = await MemberSuggestions.AddAsync(list, [cases[1].Id, cases[2].Id], Cancellation);

        Assert.That(added.Select(item => item.CaseKey), Is.EqualTo(new[] { "TC-1", "TC-2" }), "each once");

        var refused = await MemberSuggestions.AddRawAsync(list, [cases[4].Id, elsewhere.Id], Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseIds"), refused.Content);
        Assert.That(await SuggestLinkedKeysAsync(list), Is.EqualTo(new[] { "TC-1", "TC-2" }), "nothing of a refused write is added");
    }

    [Test, Category("AC6"), Category("TP-012")]
    public async Task Should_RefuseWithPersonRequired_When_ATokenDecidesASuggestion()
    {
        var cases = await SuggestShopAsync();
        var list = await SuggestIssueAsync("Staff refund list", Payments);
        var suggestion = await SuggestOneAsync(list, cases[1]);
        var byCi = await CiSuggestions.SuggestAsync(list, [("TC-2", "Checks the remainder")], Cancellation);
        Assert.That(Lines(byCi), Is.EqualTo(new[] { "TC-2 added" }), "a CI credential may suggest");

        foreach (var (name, token) in new[] { ("assistant", AssistantSuggestions), ("CI", CiSuggestions) })
        {
            var accept = await token.AcceptRawAsync(list, suggestion, Cancellation);
            var reject = await token.RejectRawAsync(list, suggestion, Cancellation);

            Assert.That(accept.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{name} accept: {accept.Content}");
            Assert.That(ApiClient.Deserialize<Problem>(accept).Type, Is.EqualTo("person-required"), $"{name} accept: {accept.Content}");
            Assert.That(reject.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"{name} reject: {reject.Content}");
            Assert.That(ApiClient.Deserialize<Problem>(reject).Type, Is.EqualTo("person-required"), $"{name} reject: {reject.Content}");
        }

        var material = await CiSuggestions.MaterialRawAsync(list, Cancellation);
        var waiting = await SuggestWaitingKeysAsync(list);
        var linked = await SuggestLinkedKeysAsync(list);
        Assert.Multiple(() =>
        {
            Assert.That(material.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"CI material: {material.Content}");
            Assert.That(waiting, Is.EqualTo(new[] { "TC-1", "TC-2" }), "both still wait");
            Assert.That(linked, Is.Empty);
        });

        var byPerson = await MemberSuggestions.AcceptAsync(list, suggestion, Cancellation);

        Assert.That(byPerson.Select(item => item.CaseKey), Is.EqualTo(new[] { "TC-1" }), "a signed-in person decides the same one");
    }

    [Test, Category("AC7"), Category("TP-013")]
    public async Task Should_SkipEachWithItsReasonAndAddTheRest_When_SomeCasesMayNotBeSuggested()
    {
        var cases = await SuggestShopAsync();
        await SuggestSeedCaseAsync(SuggestRow(20, "A case of the other project"), null, World.OtherProject);
        await SuggestSeedCaseAsync(SuggestRow(21, "A deleted case") with { Deleted = true }, Payments);
        var list = await SuggestIssueAsync("Staff refund list", Payments);
        await MemberSuggestions.RejectAsync(list, await SuggestOneAsync(list, cases[5]), Cancellation);
        await MemberSuggestions.AcceptAsync(list, await SuggestOneAsync(list, cases[4]), Cancellation);
        await SuggestLinkByHandAsync(list, cases[1]);
        await SuggestWaitingAsync(list, cases[2]);

        var outcome = await AssistantSuggestions.SuggestAsync(
            list,
            new[] { "TC-20", "TC-21", "TC-999", "TC-6", "TC-1", "TC-2", "TC-5", "TC-4", "TC-3" }
                .Select(key => (key, "Checks the refund list"))
                .ToList(),
            Cancellation);

        var waiting = await SuggestWaitingKeysAsync(list);
        Assert.Multiple(() =>
        {
            Assert.That(
                Lines(outcome),
                Is.EqualTo(new[]
                {
                    "TC-20 NOT_FOUND",
                    "TC-21 NOT_FOUND",
                    "TC-999 NOT_FOUND",
                    "TC-6 DEPRECATED",
                    "TC-1 ALREADY_LINKED",
                    "TC-2 ALREADY_SUGGESTED",
                    "TC-5 ALREADY_DECIDED",
                    "TC-4 ALREADY_DECIDED",
                    "TC-3 added",
                }));
            Assert.That(outcome.Items.Single(item => item.Added).Skipped, Is.Null);
            Assert.That(waiting, Is.EqualTo(new[] { "TC-2", "TC-3" }));
        });
    }

    [Test, Category("AC7"), Category("TP-014")]
    public async Task Should_RefuseTheTwentyFirstWaitingSuggestion_When_TwentyAlreadyWait()
    {
        var cases = new List<SuggestCase>();
        for (var number = 1; number <= 22; number++)
        {
            cases.Add(await SuggestSeedCaseAsync(SuggestRow(100 + number, $"F-{number:00}"), Payments));
        }

        var export = await SuggestIssueAsync("Export refunds", Payments);
        await SuggestWaitingAsync(export, cases.Take(19).ToArray());

        var twentieth = await AssistantSuggestions.SuggestAsync(export, [("TC-120", "Checks the export")], Cancellation);
        var over = await AssistantSuggestions.SuggestAsync(export, [("TC-121", "Checks the export")], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(Lines(twentieth), Is.EqualTo(new[] { "TC-120 added" }));
            Assert.That(Lines(over), Is.EqualTo(new[] { "TC-121 TOO_MANY" }));
        });

        await MemberSuggestions.RejectAsync(export, await SuggestIdAsync(export, cases[0]), Cancellation);
        var freed = await AssistantSuggestions.SuggestAsync(export, [("TC-121", "Checks the export")], Cancellation);

        var waiting = await SuggestWaitingKeysAsync(export);
        Assert.Multiple(() =>
        {
            Assert.That(Lines(freed), Is.EqualTo(new[] { "TC-121 added" }));
            Assert.That(waiting, Has.Count.EqualTo(20));
            Assert.That(waiting, Does.Contain("TC-121").And.Not.Contains("TC-101").And.Not.Contains("TC-122"));
        });
    }

    [Test, Category("AC16"), Category("TP-015")]
    public async Task Should_CutTheDescriptionCommentsAndCandidates_When_TheMaterialIsLargerThanItsLimits()
    {
        await SeedManyCasesAsync(1, 200);
        await SuggestSeedCaseAsync(SuggestRow(500, "A retired refund") with { Lifecycle = "DEPRECATED" }, Payments);
        var export = await SuggestIssueAsync("Export refunds", Payments);
        await SqlAsync(
            "UPDATE issue SET description = @description WHERE issue_key = @key",
            ("description", new string('a', 8000) + "Z"),
            ("key", export));
        var comments = Api.Issues(World.Member.Token);
        for (var number = 1; number <= 31; number++)
        {
            var body = number < 31 ? $"remark-{number:00}" : "remark-31 " + new string('x', 1990) + "Q";
            var comment = await comments.CommentAsync(export, body, Cancellation);
            await SqlAsync(
                "UPDATE issue_comment SET created_at = TIMESTAMPTZ '2026-03-01T00:00:00Z' + make_interval(mins => @minute) WHERE id = @id",
                ("minute", number),
                ("id", comment.Id));
        }

        var response = await AssistantSuggestions.MaterialRawAsync(export, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var material = ApiClient.Deserialize<CaseSuggestionMaterial>(response);
        var outsideTheComments = JsonNode.Parse(ApiClient.Body(response))!.AsObject();
        outsideTheComments.Remove("comments");
        Assert.Multiple(() =>
        {
            Assert.That(material.Description, Is.EqualTo(new string('a', 8000)));
            Assert.That(material.Comments, Has.Count.EqualTo(30), "the newest 30");
            Assert.That(material.Comments[0].Body, Is.EqualTo("remark-02"), "the oldest of them first");
            Assert.That(material.Comments[^1].Body, Is.EqualTo("remark-31 " + new string('x', 1990)), "cut at 2 000");
            Assert.That(material.Comments.Select(comment => comment.Body), Does.Not.Contain("remark-01"));
            Assert.That(outsideTheComments.ToJsonString(), Does.Not.Contain("remark-"), "a comment stays a comment");
            Assert.That(material.Candidates, Has.Count.EqualTo(200), "a deprecated case is no candidate");
            Assert.That(material.Candidates[0].Key, Is.EqualTo("TC-200"));
            Assert.That(material.Candidates[^1].Key, Is.EqualTo("TC-1"));
            Assert.That(material.CandidatesTruncated, Is.False);
        });

        await SeedManyCasesAsync(201, 201);

        var cut = await AssistantSuggestions.MaterialAsync(export, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(cut.Candidates, Has.Count.EqualTo(200));
            Assert.That(cut.Candidates[0].Key, Is.EqualTo("TC-201"));
            Assert.That(cut.Candidates[^1].Key, Is.EqualTo("TC-2"));
            Assert.That(cut.Candidates.Select(candidate => candidate.Key), Does.Not.Contain("TC-1"), "changed longest ago");
            Assert.That(cut.CandidatesTruncated, Is.True);
        });
    }

    [Test, Category("AC17"), Category("TP-016")]
    public async Task Should_Answer404AndChangeNothing_When_TheCallerCannotSeeTheIssue()
    {
        var cases = await SuggestShopAsync();
        var list = await SuggestIssueAsync("Staff refund list", Payments);
        var export = await SuggestIssueAsync("Export refunds", Payments);
        var suggestion = await SuggestOneAsync(list, cases[1]);

        foreach (var (name, actor) in new[] { ("another company's Manager", World.Outsider), ("a person with no grant", World.NoGrant) })
        {
            var stranger = SuggestionsAs(actor);
            var answers = new[]
            {
                ("list", await stranger.ListRawAsync(list, Cancellation)),
                ("suggest", await stranger.SuggestRawAsync(list, [("TC-2", "Checks the remainder")], Cancellation)),
                ("material", await stranger.MaterialRawAsync(list, Cancellation)),
                ("accept", await stranger.AcceptRawAsync(list, suggestion, Cancellation)),
                ("reject", await stranger.RejectRawAsync(list, suggestion, Cancellation)),
                ("add links", await stranger.AddRawAsync(list, [cases[1].Id], Cancellation)),
            };

            foreach (var (operation, answer) in answers)
            {
                Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{name}, {operation}: {answer.Content}");
            }
        }

        var throughAnother = await MemberSuggestions.AcceptRawAsync(export, suggestion, Cancellation);

        Assert.That(throughAnother.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"another issue's suggestion: {throughAnother.Content}");
        var waiting = await MemberSuggestions.ListAsync(list, Cancellation);
        var linked = await SuggestLinkedKeysAsync(list);
        var otherLinked = await SuggestLinkedKeysAsync(export);
        Assert.Multiple(() =>
        {
            Assert.That(waiting.Select(item => (item.Id, item.CaseKey)), Is.EqualTo(new[] { (suggestion, "TC-1") }), "still waiting, alone");
            Assert.That(linked, Is.Empty);
            Assert.That(otherLinked, Is.Empty);
        });
    }

    private static string[] Lines(CaseSuggestionsOutcome outcome) =>
        outcome.Items.Select(item => $"{item.CaseKey} {(item.Added ? "added" : item.Skipped?.ToString())}").ToArray();

    /// <summary><paramref name="count"/> suggestions naming keys no case holds.</summary>
    private static (string, string)[] Unknown(int count) =>
        Enumerable.Range(1, count).Select(number => ($"TC-{900 + number}", "Checks something")).ToArray();

    /// <summary>
    /// A proposed case titled <paramref name="title"/> for the issue, filed by the assistant and put on the issue by SQL: filing with
    /// an <c>issueKey</c> is the next task's.
    /// </summary>
    private async Task SuggestProposalAsync(string key, string title, bool rejected)
    {
        var filed = await Api.AiProposals(World.MemberAssistant.Token)
            .FileRawAsync(World.Project, ProposalBodies.Minimal(title), null, Cancellation);
        Assert.That(filed.StatusCode, Is.EqualTo(HttpStatusCode.Created), filed.Content);
        using var document = JsonDocument.Parse(ApiClient.Body(filed));
        var proposal = document.RootElement.GetProperty("id").GetGuid();
        if (rejected)
        {
            var answer = await Api.AiProposals(World.Member.Token).RejectRawAsync(World.Project, proposal, null, Cancellation);
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK), answer.Content);
        }

        await SqlAsync(
            "UPDATE ai_proposal SET issue_id = (SELECT id FROM issue WHERE issue_key = @key) WHERE id = @id",
            ("key", key),
            ("id", proposal));
    }

    /// <summary>
    /// Approved <c>Payments</c> cases <c>TC-<paramref name="first"/></c> to <c>TC-<paramref name="last"/></c> in one statement each
    /// for the rows and their area, a higher number changed later.
    /// </summary>
    private async Task SeedManyCasesAsync(int first, int last)
    {
        await SqlAsync(
            """
            INSERT INTO test_case (id, company_id, project_id, key, key_seq, title, step_format, priority, lifecycle_status,
                                   automation_status, current_version_no, lock_version, updated_at)
            SELECT gen_random_uuid(), @company, @project, 'TC-' || n, n, 'Bulk ' || n, 'STRUCTURED', 'MEDIUM', 'APPROVED',
                   'MANUAL', 1, 0, TIMESTAMPTZ '2026-02-01T00:00:00Z' + make_interval(mins => n)
              FROM generate_series(@first, @last) AS n
            """,
            ("company", World.Company),
            ("project", World.Project),
            ("first", first),
            ("last", last));
        await SqlAsync(
            """
            INSERT INTO case_classification (company_id, case_id, value_id, dimension_id)
            SELECT @company, c.id, v.id, v.dimension_id
              FROM test_case c, classification_value v
             WHERE c.company_id = @company AND c.project_id = @project AND c.key_seq BETWEEN @first AND @last AND v.id = @area
            """,
            ("company", World.Company),
            ("project", World.Project),
            ("area", Payments),
            ("first", first),
            ("last", last));
    }
}
