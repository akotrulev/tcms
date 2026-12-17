using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>POST /projects/{projectId}/cases/bulk</c> — mass edits, previewed before they happen — and <c>PUT …/cases/{caseId}/status</c> beside it,
/// the only two writers of <c>test_case.lifecycle_status</c>. Ported from <c>backend/src/test/java/com/tcms/repository/CaseBulkEndpointTest.java</c>,
/// one .NET group of tests per Java nested class (<c>Single_</c>, <c>ApproveGate_</c>, <c>Ladder_</c>, <c>Accounting_</c>, <c>Versions_</c>,
/// <c>Argument_</c>, <c>Request_</c>), plus the <c>Gate_</c> test each endpoint owes without a token.
/// </summary>
/// <remarks>
/// What the Java class caught: a Test Engineer approving two hundred cases (gating on <c>case:edit</c> passes every other test in the file);
/// approval reachable without review; a preview that writes; an id that vanishes from the accounting (<c>changed + unchanged + skipped</c> must
/// equal <c>total</c>); a bulk change to authored content with no version row; and an argument from another project. A refused row comes back
/// as one verdict among the selection's, so every test that selects a case it expects skipped asserts the verdict lists as the Java answered
/// them. Each test seeds two fresh companies, so a status one test moves is the test's own.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseBulkEndpointTests : BothBackendsTest
{
    private const string ApprovedOnlyByALead = "Only a test lead can change a case that is already approved.";

    private CaseBulkWorld world = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseBulkSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        engineer = await IssuedSessionAsync(Crew.Engineer, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
        outsider = await IssuedSessionAsync(Crew.Outsider, Crew.Umbra);
    }

    [Test]
    public async Task Single_Should_Answer200WithTheWholeCase_When_AnEngineerSubmitsOneDraft()
    {
        var response = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("IN_REVIEW"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = ApiClient.Deserialize<TestCase>(response);
        Assert.Multiple(() =>
        {
            Assert.That(served.LifecycleStatus, Is.EqualTo(LifecycleStatus.IN_REVIEW), "the whole case, not a status echo: the move changes updatedAt and updatedBy too");
            Assert.That(served.Title, Is.Not.Empty);
            Assert.That(served.Key, Is.EqualTo("TC-1"));
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"));
    }

    [Test]
    public async Task Single_Should_Answer200_When_ALeadApprovesACaseInReview()
    {
        var response = await Api.Cases(lead).SetStatusRawAsync(Crew.Banking, world.InReview, BulkBodies.Status("APPROVED"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.InReview, "lifecycle_status", Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task Single_Should_Answer403AndWriteNothing_When_AnEngineerAsksToApprove()
    {
        var response = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.InReview, BulkBodies.Status("APPROVED"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.InReview, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"));
    }

    [Test]
    public async Task Single_Should_Answer403WhereTheBulkPathSkips_When_AnEngineerPullsAnApprovedCaseBack()
    {
        var single = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Approved, BulkBodies.Status("DRAFT"), Cancellation);
        var batch = await Api.Cases(engineer).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("DRAFT", world.Approved), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(single.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "APPROVED → DRAFT is priced at case:approve because leaving an approval is an approval act: " + single.Content);
            Assert.That(batch.Skipped, Has.Count.EqualTo(1), "the same edge, the same caller, two endpoints: a refusal a person looking at one case can act on, and a verdict in a batch");
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Approved, "lifecycle_status", Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task Single_Should_Answer409WithTheLaddersSentence_When_ADraftIsApprovedDirectly()
    {
        var response = await Api.Cases(lead).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("APPROVED"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), "409 and not 400: the payload is well-formed and the permission is held, and the caller is a lead so the 409 is reached");
        Assert.That(ApiClient.Body(response), Does.Contain("Submit it for review first"));
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Single_Should_ComeBackAsADraft_When_ADeprecatedCaseIsSentStraightToReview()
    {
        var deprecated = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("DEPRECATED"), Cancellation);
        var refused = await Api.Cases(lead).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("IN_REVIEW"), Cancellation);
        var repaired = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("DRAFT"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(deprecated.StatusCode, Is.EqualTo(HttpStatusCode.OK), deprecated.Content);
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            Assert.That(ApiClient.Body(refused), Does.Contain("Return it to draft"));
            Assert.That(repaired.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the way out is DRAFT, at the edit key: a mis-click must not be unrepairable by the person who made it");
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Single_Should_Answer200AndWriteNoAuditRow_When_TheStatusIsTheOneTheCaseHas()
    {
        var before = (await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation)).Count;

        var response = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("DRAFT"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation), Has.Count.EqualTo(before), "a repeated click must not bury the change that actually happened under a row saying nothing happened");
    }

    [Test]
    public async Task Single_Should_GiveEachActItsOwnAuditVerb_When_ACaseIsSubmittedApprovedAndReturned()
    {
        var submitted = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("IN_REVIEW"), Cancellation);
        var approved = await Api.Cases(lead).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("APPROVED"), Cancellation);
        var returned = await Api.Cases(lead).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("DRAFT"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(submitted.StatusCode, Is.EqualTo(HttpStatusCode.OK), submitted.Content);
            Assert.That(approved.StatusCode, Is.EqualTo(HttpStatusCode.OK), approved.Content);
            Assert.That(returned.StatusCode, Is.EqualTo(HttpStatusCode.OK), returned.Content);
        });
        Assert.That(
            await CaseWrites.AuditActionsAsync(Crew.Acme, Cancellation),
            Is.EqualTo(new[] { "case.submitted", "case.approved", "case.unapproved" }),
            "`case.bulk.*` stays on the other endpoint because a batch is a different act");
    }

    [Test]
    public async Task Single_Should_Answer400OnTheField_When_TheStatusIsOneTheLadderDoesNotHave()
    {
        var response = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("ARCHIVED"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "not a 500: " + response.Content);
        Assert.That(ApiClient.Body(response), Does.Contain("status"));
    }

    [Test]
    public async Task Single_Should_Answer403_When_AViewerSetsAStatus()
    {
        var response = await Api.Cases(viewer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("IN_REVIEW"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "it can read the project, so it is not 404: " + response.Content);
    }

    [Test]
    public async Task Single_Should_Answer404_When_AMemberWithNoGrantSetsAStatus()
    {
        var response = await Api.Cases(noGrant).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("IN_REVIEW"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "never 403");
    }

    [Test]
    public async Task Single_Should_Answer404AndWriteNothing_When_TheCaseIsInASiblingProject()
    {
        var response = await Api.Cases(lead).SetStatusRawAsync(Crew.Banking, world.Mobile, BulkBodies.Status("IN_REVIEW"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the project gate is not the case gate: every permission check passes and only the project-scoped lookup keeps it out");
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Mobile, "lifecycle_status", Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Single_Should_WriteNoVersion_When_AStatusMoves()
    {
        var before = (await CaseWrites.VersionsOfAsync(Crew.Acme, world.Draft, Cancellation)).Count;

        var response = await Api.Cases(engineer).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("IN_REVIEW"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Draft, Cancellation), Has.Count.EqualTo(before), "lifecycle_status is not authored content: a version with an unchanged hash makes the NEXT ordinary save attribute its own content to this move");
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenSetsAStatus()
    {
        var response = await Api.Cases(string.Empty).SetStatusRawAsync(Crew.Banking, world.Draft, BulkBodies.Status("IN_REVIEW"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenSendsABulkOperation()
    {
        var response = await Api.Cases(string.Empty).BulkJsonRawAsync(Crew.Banking, BulkBodies.SetStatus("IN_REVIEW", world.Draft), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ApproveGate_Should_MoveBothDrafts_When_AnEngineerSubmitsThemForReview()
    {
        var result = await Api.Cases(engineer).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("IN_REVIEW", world.Draft, world.SecondDraft), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-1", "TC-5" }), "submitting needs only case:edit");
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"));
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.SecondDraft, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"));
    }

    [Test]
    public async Task ApproveGate_Should_SkipTheApprovedRowNotMoveIt_When_AnEngineerPullsAnApprovedCaseBackToReview()
    {
        var result = await Api.Cases(engineer).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("IN_REVIEW", world.Draft, world.Approved), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-1" }), "200, not 403: the selection is a filter's output and mixes statuses, so the rows the caller MAY move still move");
            Assert.That(result.Skipped.Select(skipped => skipped.Key), Is.EqualTo(new[] { "TC-3" }));
            Assert.That(result.Skipped[0].Reason, Is.EqualTo(ApprovedOnlyByALead));
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Approved, "lifecycle_status", Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task ApproveGate_Should_DeprecateTheDraft_When_AnEngineerRetiresUnsignedContent()
    {
        var result = await Api.Cases(engineer).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("DEPRECATED", world.Draft), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-1" }));
            Assert.That(result.Skipped, Is.Empty);
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("DEPRECATED"));
    }

    [Test]
    public async Task ApproveGate_Should_SkipTheApprovedRowNamingItsState_When_AnEngineerDeprecatesIt()
    {
        var result = await Api.Cases(engineer).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("DEPRECATED", world.Approved), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Skipped.Select(skipped => skipped.Key), Is.EqualTo(new[] { "TC-3" }));
            Assert.That(result.Skipped[0].Reason, Is.EqualTo(ApprovedOnlyByALead), "the sentence names the state the row is IN, not the one it was asked to reach: the fact the caller cannot see from a selection of four hundred");
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Approved, "lifecycle_status", Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task ApproveGate_Should_Answer403AndWriteNothing_When_AnEngineerApproves()
    {
        var response = await Api.Cases(engineer).BulkJsonRawAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.InReview), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "a Test Engineer holds case:edit, so a gate naming that permission lets this through: " + response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.InReview, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"), "a refused approval must not have written anything");
        Assert.That(await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation), Is.Empty);
    }

    [Test]
    public async Task ApproveGate_Should_GiveOppositeAdvice_When_AnEngineerAndAViewerAreRefusedAnApproval()
    {
        var engineers = await Api.Cases(engineer).BulkJsonRawAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.InReview), Cancellation);
        var viewers = await Api.Cases(viewer).BulkJsonRawAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.InReview), Cancellation);

        Assert.That(engineers.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), engineers.Content);
        Assert.That(viewers.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), viewers.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(engineers).Detail, Does.Contain("test lead").And.Contain("review"), "\"you cannot change cases here\" is false for an engineer who edits cases every day");
            Assert.That(ApiClient.Deserialize<Problem>(viewers).Detail, Does.Not.Contain("review"), "a Viewer holds neither permission, so advice about submitting for review would send them to the wrong place");
            Assert.That(ApiClient.Body(engineers), Does.Not.Contain("case:approve"), "a key is not actionable by someone who cannot grant it");
            Assert.That(ApiClient.Body(viewers), Does.Not.Contain("case:edit").And.Not.Contain("case:approve"));
        });
    }

    [Test]
    public async Task ApproveGate_Should_Approve_When_ALeadApprovesACaseInReview()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.InReview), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }));
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.InReview, "lifecycle_status", Cancellation), Is.EqualTo("APPROVED"));
    }

    [Test]
    public async Task Gate_Should_Answer403AndWriteNothing_When_AViewerSendsAnyAction()
    {
        var response = await Api.Cases(viewer).BulkJsonRawAsync(Crew.Banking, BulkBodies.SetStatus("IN_REVIEW", world.Draft), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "it can read, so 403 rather than 404: " + response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBody_When_AMemberWithNoGrantSendsAnAction()
    {
        var response = await Api.Cases(noGrant).BulkJsonRawAsync(Crew.Banking, BulkBodies.SetStatus("IN_REVIEW", world.Draft), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "persona 3: not a 403");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_ACallerInAnotherCompanySendsAnAction()
    {
        var response = await Api.Cases(outsider).BulkJsonRawAsync(Crew.Banking, BulkBodies.SetStatus("IN_REVIEW", world.Draft), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Ladder_Should_SkipADraftWithTheReason_When_ItIsApprovedDirectly()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.Draft, world.InReview), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }), "without this the case:approve gate guards a door standing beside an open one");
            Assert.That(result.Skipped.Select(skipped => skipped.Key), Is.EqualTo(new[] { "TC-1" }));
            Assert.That(result.Skipped[0].Reason, Is.EqualTo("A case is approved after it has been reviewed. Submit it for review first."));
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Ladder_Should_ReportUnchangedNotSkipped_When_ACaseIsAlreadyInTheTargetStatus()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.Approved, world.InReview), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Unchanged, Is.EqualTo(new[] { "TC-3" }), "compliant is not failed: folding the two together puts a warning on an operation that did exactly what was asked");
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }));
            Assert.That(result.Skipped, Is.Empty);
        });
    }

    [Test]
    public async Task Ladder_Should_SetInReview_When_TheActionIsSubmitForReview()
    {
        var operation = BulkBodies.Operation("SUBMIT_FOR_REVIEW", world.Draft);

        var response = await Api.Cases(engineer).BulkJsonRawAsync(Crew.Banking, operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"), "one implementation, two spellings");
    }

    [Test]
    public async Task Ladder_Should_Answer400OnTheField_When_SubmitForReviewCarriesAContradictingStatus()
    {
        var operation = BulkBodies.Operation("SUBMIT_FOR_REVIEW", world.InReview).With("payload", new CaseBody().With("lifecycleStatus", "APPROVED"));

        var response = await Api.Cases(engineer).BulkJsonRawAsync(Crew.Banking, operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "an APPROVED slipped in here would bypass the permission SET_STATUS would have asked: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("lifecycleStatus"));
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.InReview, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"));
    }

    [Test]
    public async Task Accounting_Should_ReportWhatWouldChangeAndWriteNothing_When_TheOperationIsADryRun()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.Previewed(BulkBodies.SetStatus("APPROVED", world.InReview)), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.DryRun, Is.True);
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }));
            Assert.That(result.AuditEventId, Is.Null);
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.InReview, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"), "a preview that writes is the whole defect this endpoint prevents");
        Assert.That(await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Accounting_Should_DefaultToAPreview_When_TheRequestLeavesDryRunOut()
    {
        var operation = BulkBodies.SetStatus("APPROVED", world.InReview).Without("dryRun");

        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);

        Assert.That(result.DryRun, Is.True, "a client that forgets the flag gets a preview");
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.InReview, "lifecycle_status", Cancellation), Is.EqualTo("IN_REVIEW"));
    }

    [Test]
    public async Task Accounting_Should_ReachTheSameVerdictsAsTheCommit_When_TheStateIsTheSame()
    {
        var previewed = await Api.Cases(lead).BulkJsonAsync(
            Crew.Banking, BulkBodies.Previewed(BulkBodies.SetStatus("APPROVED", world.Draft, world.InReview, world.Approved)), HttpStatusCode.OK, Cancellation);
        var committed = await Api.Cases(lead).BulkJsonAsync(
            Crew.Banking, BulkBodies.SetStatus("APPROVED", world.Draft, world.InReview, world.Approved), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(previewed.Changed, Is.EqualTo(new[] { "TC-2" }), "the control: a preview that reached no verdict agrees with anything");
            Assert.That(committed.Changed, Is.EqualTo(previewed.Changed));
            Assert.That(committed.Unchanged, Is.EqualTo(previewed.Unchanged));
            Assert.That(committed.Skipped.Select(skipped => skipped.Key), Is.EqualTo(previewed.Skipped.Select(skipped => skipped.Key)));
        });
    }

    [Test]
    public async Task Accounting_Should_PutEveryRequestedIdInExactlyOneBucket_When_SomeIdsResolveToNoCaseOfTheProject()
    {
        var fictional = Ids.NewId();

        var result = await Api.Cases(lead).BulkJsonAsync(
            Crew.Banking, BulkBodies.SetStatus("APPROVED", world.Draft, world.InReview, world.Approved, world.Mobile, fictional), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.EqualTo(5));
            Assert.That(result.Changed.Count + result.Unchanged.Count + result.Skipped.Count, Is.EqualTo(result.Total), "an id that is deleted, in a sibling project or fictional is SKIPPED with a reason, never dropped");
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }));
            Assert.That(result.Unchanged, Is.EqualTo(new[] { "TC-3" }));
            Assert.That(result.Skipped.Select(skipped => skipped.Key), Is.EqualTo(new[] { "TC-1", world.Mobile.ToString("D"), fictional.ToString("D") }), "the sibling's case and the fictional one are both \"no longer in this project\", told apart from an absent row would be an oracle");
        });
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Mobile, "lifecycle_status", Cancellation), Is.EqualTo("DRAFT"), "a case in a project the caller was not granted must not be edited");
    }

    [Test]
    public async Task Accounting_Should_CollapseADuplicatedIdAndReportItOnce_When_ItIsSelectedThreeTimes()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(
            Crew.Banking, BulkBodies.SetStatus("APPROVED", world.InReview, world.InReview, world.InReview), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Total, Is.EqualTo(1));
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }));
        });
    }

    [Test]
    public async Task Accounting_Should_WriteOneAuditEventNamingEveryChangedCase_When_TwoCasesMove()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("IN_REVIEW", world.Draft, world.SecondDraft), HttpStatusCode.OK, Cancellation);

        var rows = await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation);
        Assert.That(rows, Has.Count.EqualTo(1), "not one row per case");
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Action, Is.EqualTo("case.bulk.status_changed"));
            Assert.That(rows[0].TargetIds, Has.Count.EqualTo(2));
            Assert.That(result.AuditEventId, Is.EqualTo(rows[0].Id));
        });
    }

    [Test]
    public async Task Accounting_Should_GiveApprovingItsOwnAuditAction_When_ALeadApproves()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.InReview), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }));
        Assert.That(await CaseWrites.AuditActionsAsync(Crew.Acme, Cancellation), Is.EqualTo(new[] { "case.bulk.approved" }), "so \"who signed off\" is one query");
    }

    [Test]
    public async Task Accounting_Should_WriteNoAuditRow_When_TheCommitChangesNothing()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.Approved), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Unchanged, Is.EqualTo(new[] { "TC-3" }));
        Assert.That(await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation), Is.Empty, "an audit row for an operation that touched nothing records what did not happen");
    }

    [Test]
    public async Task Versions_Should_WriteNone_When_AStatusChanges()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.SetStatus("APPROVED", world.InReview), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-2" }));
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.InReview, Cancellation), Is.Empty, "the edit's content hash does not carry lifecycleStatus, so it cannot have moved");
    }

    [Test]
    public async Task Versions_Should_WriteOne_When_ACaseMovesToAnotherSuite()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.MoveToSuite(Crew.Refunds, world.Draft), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-1" }));
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Draft, Cancellation), Has.Count.EqualTo(1), "suiteId is in the content hash: skipping the version would credit the next saver with this move");
    }

    [Test]
    public async Task Versions_Should_WriteNoSecondOne_When_ASaveFollowsABulkMoveAndChangesNothing()
    {
        await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.MoveToSuite(Crew.Refunds, world.Draft), HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Draft, Cancellation), Has.Count.EqualTo(1));
        var save = new CaseBody()
            .With("title", await CaseWrites.TitleOfAsync(Crew.Acme, world.Draft, Cancellation))
            .With("suiteId", (await CaseWrites.SuiteIdOfAsync(Crew.Acme, world.Draft, Cancellation))!.Value.ToString("D"))
            .With("stepFormat", "STRUCTURED")
            .With("priority", "CRITICAL")
            .With("severity", "HIGH")
            .With("automationStatus", await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "automation_status", Cancellation))
            .With("steps", new[] { new CaseBody().With("id", world.DraftStep.ToString("D")).With("action", "Open the payments screen") });

        var saved = await Api.Cases(lead).UpdateJsonRawAsync(Crew.Banking, world.Draft, save, null, Cancellation);

        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK), saved.Content);
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Draft, Cancellation), Has.Count.EqualTo(1), "a no-op save after a bulk move adds no version: if it does, the two normalizers differ, on every case ever bulk-edited");
    }

    [Test]
    public async Task Versions_Should_WriteOneCarryingTheReason_When_TheAutomationStatusChanges()
    {
        var operation = BulkBodies.Operation("SET_AUTOMATION_STATUS", world.Draft)
            .With("payload", new CaseBody().With("automationStatus", "NOT_AUTOMATABLE").With("notAutomatableReason", "Needs a card terminal"));

        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-1" }));
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Draft, Cancellation), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Versions_Should_Answer400OnTheReason_When_NotAutomatableComesWithoutOne()
    {
        var operation = BulkBodies.Operation("SET_AUTOMATION_STATUS", world.Draft).With("payload", new CaseBody().With("automationStatus", "NOT_AUTOMATABLE"));

        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a field error, not a 500 from the constraint: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("notAutomatableReason"));
    }

    [Test]
    public async Task Argument_Should_AssignTheOwner_When_AProjectMemberIsNamed()
    {
        var operation = BulkBodies.Operation("SET_OWNER", world.Draft, world.InReview).With("payload", new CaseBody().With("ownerId", Crew.Engineer.ToString("D")));

        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-1", "TC-2" }));
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "owner_id", Cancellation), Is.EqualTo(Crew.Engineer.ToString("D")));
    }

    [Test]
    public async Task Argument_Should_ClearTheOwnerRatherThanReadItAsAbsent_When_OwnerIdIsNull()
    {
        var assign = BulkBodies.Operation("SET_OWNER", world.Draft).With("payload", new CaseBody().With("ownerId", Crew.Engineer.ToString("D")));
        await Api.Cases(lead).BulkJsonAsync(Crew.Banking, assign, HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "owner_id", Cancellation), Is.EqualTo(Crew.Engineer.ToString("D")), "the control: there is an owner to clear");
        var clear = BulkBodies.Operation("SET_OWNER", world.Draft).With("payload", new CaseBody().With("ownerId", null));

        var cleared = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, clear, Cancellation);

        Assert.That(cleared.StatusCode, Is.EqualTo(HttpStatusCode.OK), cleared.Content);
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "owner_id", Cancellation), Is.Null);
    }

    [Test]
    public async Task Argument_Should_Answer400OnOwnerId_When_TheOwnerIsNotAMemberOfThisProject()
    {
        var operation = BulkBodies.Operation("SET_OWNER", world.Draft).With("payload", new CaseBody().With("ownerId", Crew.Outsider.ToString("D")));

        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a query over direct grants alone would omit everyone staffed through a team and every Company Admin: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("ownerId"));
        Assert.That(await CaseWrites.ColumnOfAsync(Crew.Acme, world.Draft, "owner_id", Cancellation), Is.Null);
    }

    [Test]
    public async Task Argument_Should_Answer400OnSuiteId_When_TheSuiteIsInTheSiblingProject()
    {
        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, BulkBodies.MoveToSuite(Crew.LockedSuite, world.Draft), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "unchecked, this moves the case into a folder no read of either project's tree walks: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("suiteId"));
    }

    [Test]
    public async Task Argument_Should_MoveAStubWithNoStepsAndWriteItAVersion_When_ItIsMoved()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.MoveToSuite(Crew.Refunds, world.Stub), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-7" }), "not skipped as content that must be completed: that dead end is two rules that are each right on their own");
            Assert.That(result.Skipped, Is.Empty);
        });
        Assert.That(await CaseWrites.SuiteIdOfAsync(Crew.Acme, world.Stub, Cancellation), Is.EqualTo(Crew.Refunds));
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Stub, Cancellation), Has.Count.EqualTo(1), "the move is authored content, so the stub gets a version like any case");
    }

    [Test]
    public async Task Argument_Should_DropTheDeclinesTheDestinationDoesNotImpose_When_ACaseMoves()
    {
        Assert.That(await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.Declined, Cancellation), Is.EqualTo(1), "the control: the case declines its folder's rule");

        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.MoveToSuite(Crew.Refunds, world.Declined), HttpStatusCode.OK, Cancellation);

        Assert.That(result.Changed, Is.EqualTo(new[] { "TC-6" }));
        Assert.That(await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.Declined, Cancellation), Is.Zero, "after the move there is no rule to be an exception to");
    }

    [Test]
    public async Task Argument_Should_NameTheCaseInDeclinesEnded_When_TheMoveEndsADecline()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.MoveToSuite(Crew.Refunds, world.Declined, world.Draft), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-6", "TC-1" }));
            Assert.That(result.DeclinesEnded, Is.EqualTo(new[] { "TC-6" }), "a subset of `changed`, not a fourth bucket: TC-1 moved and lost nothing");
        });
    }

    [Test]
    public async Task Argument_Should_SayWhatTheMoveWouldEndAndWriteNothing_When_TheMoveIsPreviewed()
    {
        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.Previewed(BulkBodies.MoveToSuite(Crew.Refunds, world.Declined)), HttpStatusCode.OK, Cancellation);

        Assert.That(result.DeclinesEnded, Is.EqualTo(new[] { "TC-6" }), "reported on the preview it is the thing the person is consenting to; reported after the fact it is an apology");
        Assert.That(await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.Declined, Cancellation), Is.EqualTo(1), "a preview that deleted the row would be reporting its own damage");
    }

    [Test]
    public async Task Argument_Should_ClaimNoLoss_When_AnAuthoredActionIsNotAMove()
    {
        var operation = BulkBodies.Operation("SET_AUTOMATION_STATUS", world.Declined).With("payload", new CaseBody().With("automationStatus", "TO_BE_AUTOMATED"));

        var result = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-6" }), "TO_BE_AUTOMATED and not AUTOMATED: the latter needs a key, and a skipped case would pass this test for the wrong reason");
            Assert.That(result.DeclinesEnded, Is.Empty);
        });
        Assert.That(await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.Declined, Cancellation), Is.EqualTo(1));
    }

    [Test]
    public async Task Argument_Should_HashTheCaseWithoutItsEndedDeclines_When_ItMovesAwayAndBack()
    {
        await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.MoveToSuite(Crew.Refunds, world.Declined), HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Declined, Cancellation), Has.Count.EqualTo(1));

        await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.MoveToSuite(world.Quarantine, world.Declined), HttpStatusCode.OK, Cancellation);

        Assert.That(await CaseWrites.VersionsOfAsync(Crew.Acme, world.Declined, Cancellation), Has.Count.EqualTo(2), "one version for the relocation alone: the decline never reappears");
        Assert.That(await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.Declined, Cancellation), Is.Zero, "the decision does not follow the case home");
    }

    [Test]
    public async Task Argument_Should_AddTagsAsASet_When_TheSameTagsAreAddedTwice()
    {
        var operation = BulkBodies.Operation("ADD_TAGS", world.Draft, world.InReview).With("payload", new CaseBody().With("tags", new[] { "regression", "payments" }));
        await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.TagsOfAsync(Crew.Acme, world.Draft, Cancellation), Is.EqualTo(new[] { "payments", "regression" }));

        var again = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);

        Assert.That(again.Unchanged, Is.EqualTo(new[] { "TC-1", "TC-2" }));
        Assert.That(await CaseWrites.TagsOfAsync(Crew.Acme, world.Draft, Cancellation), Is.EqualTo(new[] { "payments", "regression" }), "no duplicate rows");
    }

    [Test]
    public async Task Argument_Should_AttachOnce_When_TheSameConditionIsAttachedTwice()
    {
        var operation = BulkBodies.Operation("ATTACH_CONDITIONS", world.Draft, world.InReview).With("payload", new CaseBody().With("conditionId", world.Precondition.ToString("D")));
        var first = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);
        Assert.That(first.Changed, Is.EqualTo(new[] { "TC-1", "TC-2" }));
        Assert.That(await CaseWrites.ConditionCountOfAsync(Crew.Acme, world.Draft, Cancellation), Is.EqualTo(1));

        var second = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, operation, HttpStatusCode.OK, Cancellation);

        Assert.That(second.Unchanged, Is.EqualTo(new[] { "TC-1", "TC-2" }));
        Assert.That(await CaseWrites.ConditionCountOfAsync(Crew.Acme, world.Draft, Cancellation), Is.EqualTo(1));
    }

    [Test]
    public async Task Argument_Should_DetachTheCondition_When_ACaseHasItAndLeaveTheOtherUnchanged()
    {
        var payload = new CaseBody().With("conditionId", world.Precondition.ToString("D"));
        var attach = await Api.Cases(lead).BulkJsonAsync(Crew.Banking, BulkBodies.Operation("ATTACH_CONDITIONS", world.Draft).With("payload", payload), HttpStatusCode.OK, Cancellation);
        Assert.That(attach.Changed, Is.EqualTo(new[] { "TC-1" }), "the control: there is a condition to detach");

        var result = await Api.Cases(lead).BulkJsonAsync(
            Crew.Banking, BulkBodies.Operation("DETACH_CONDITIONS", world.Draft, world.InReview).With("payload", payload), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(result.Changed, Is.EqualTo(new[] { "TC-1" }));
            Assert.That(result.Unchanged, Is.EqualTo(new[] { "TC-2" }));
        });
        Assert.That(await CaseWrites.ConditionCountOfAsync(Crew.Acme, world.Draft, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Argument_Should_Answer400OnConditionId_When_TheConditionIsInTheSiblingProject()
    {
        var operation = BulkBodies.Operation("ATTACH_CONDITIONS", world.Draft).With("payload", new CaseBody().With("conditionId", world.ForeignCondition.ToString("D")));

        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "refused, not stapled onto five hundred cases: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("conditionId"));
        Assert.That(await CaseWrites.ConditionCountOfAsync(Crew.Acme, world.Draft, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Request_Should_Answer400OnCaseIds_When_TheSelectionIsEmpty()
    {
        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, BulkBodies.Operation("SET_STATUS"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "not a 200 over nothing: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("caseIds"));
    }

    [Test]
    public async Task Request_Should_Answer400OnCaseIds_When_TheSelectionIsOverTheCap()
    {
        var operation = new CaseBody()
            .With("action", "SET_STATUS")
            .With("caseIds", Enumerable.Range(0, 501).Select(_ => Ids.NewId().ToString("D")).ToArray())
            .With("dryRun", false)
            .With("payload", new CaseBody().With("lifecycleStatus", "IN_REVIEW"));

        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "refused before anything is read: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("caseIds"));
    }

    [Test]
    public async Task Request_Should_Answer400OnLifecycleStatus_When_SetStatusCarriesNoStatus()
    {
        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, BulkBodies.Operation("SET_STATUS", world.Draft), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "the field is named rather than a default chosen: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("lifecycleStatus"));
    }

    [Test]
    public async Task Request_Should_Answer400OnSuiteId_When_MoveToSuiteCarriesNoSuite()
    {
        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, BulkBodies.Operation("MOVE_TO_SUITE", world.Draft), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("suiteId"));
    }

    [Test]
    public async Task Request_Should_Answer400OnTags_When_AddTagsCarriesOnlyBlanks()
    {
        var operation = BulkBodies.Operation("ADD_TAGS", world.Draft).With("payload", new CaseBody().With("tags", new[] { "  ", string.Empty }));

        var response = await Api.Cases(lead).BulkJsonRawAsync(Crew.Banking, operation, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "refused rather than writing empty labels: " + response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("tags"));
    }
}
