using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>POST /projects/{projectId}/cases/{caseId}/clone</c> — what comes across, what must not, and the files. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseCloneEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Gate_</c>, <c>Copying_</c>, <c>Stripping_</c>, <c>Files_</c>, <c>Replay_</c>).
/// </summary>
/// <remarks>
/// <para>
/// What the Java class caught: a clone that carries the automation key (unique per company, so a violation or two cases matching one
/// CI result) while the status must come down with it; a clone keeping the source's step ids (it would move the source's recorded
/// results onto a case never run); a clone of an approved case that is itself approved; attachments shared by reference (either delete
/// would destroy the other's bytes); a retry that clones twice; and a Viewer cloning.
/// </para>
/// <para>
/// Differences from the Java, none in what is asserted but the Arrange: the source case is written as rows (the Java built it through
/// <c>POST /cases</c> and <c>POST /conditions</c>), so these tests need no endpoint a later task ports (plan 027 D14), and the audit test
/// counts one <c>case.created</c> row, the clone's, where the Java counted two (the source's too). The Java asserted that the clone's
/// bytes exist in its in-process store; the clone's file is read back through the content endpoint instead. The orphaned-file test seeds
/// a file row over a key nothing stored, which is what the Java's <c>store.delete</c> left.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseCloneEndpointTests : BothBackendsTest
{
    private CaseCloneWorld world = null!;
    private string lead = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheSource()
    {
        world = await new CaseCloneSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
    }

    [Test]
    public async Task Gate_Should_Answer403AndCloneNothing_When_AViewerClones()
    {
        var response = await Api.Cases(viewer).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Titled("Viewer's copy"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.CasesInAsync(Crew.Acme, Crew.Banking, Cancellation), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Gate_Should_LetAViewerReadTheCase_When_TheCloneIsRefused()
    {
        var response = await Api.Cases(viewer).GetRawAsync(Crew.Banking, world.Source, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a Viewer holds case:read, so they see the case they may not copy");
    }

    [Test]
    public async Task Gate_Should_NameThePermissionAndNeverThePermissionKey_When_ACloneIsForbidden()
    {
        var response = await Api.Cases(viewer).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Titled("nope"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(response), Does.Not.Contain("case:create"));
            Assert.That(ApiClient.Body(response), Does.Contain("permission"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_AMemberWithNoGrantClones()
    {
        var response = await Api.Cases(noGrant).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Titled("nope"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "membership conveys nothing");
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseIsInAnotherProjectOfTheCompany()
    {
        var response = await Api.Cases(lead).CloneRawAsync(Crew.Banking, world.LockedCase, CloneBodies.Titled("nope"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the project gate is not the case gate");
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseBelongsToAnotherCompany()
    {
        var response = await Api.Cases(lead).CloneRawAsync(Crew.UmbraBanking, world.UmbraCase, CloneBodies.Titled("nope"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "not a 403");
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Cases(string.Empty).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Titled("nope"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Copying_Should_CopyTheAuthoredContentFieldForField_When_ACaseIsCloned()
    {
        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(copy.Title, Is.EqualTo("The copy"));
            Assert.That(copy.Objective, Is.EqualTo("Prove the saved-card path."));
            Assert.That(copy.Description, Is.EqualTo("Checks out with a stored card."));
            Assert.That(copy.ExpectedOutcome, Is.EqualTo("The payment is captured."));
            Assert.That(copy.Priority, Is.EqualTo(Priority.HIGH));
            Assert.That(copy.Severity, Is.EqualTo(Priority.CRITICAL));
            Assert.That(copy.EstimatedDurationSec, Is.EqualTo(120));
            Assert.That(copy.StepFormat, Is.EqualTo(StepFormat.STRUCTURED));
        });
    }

    [Test]
    public async Task Copying_Should_GiveTheStepsNewIds_When_ACaseIsCloned()
    {
        var source = await Api.Cases(lead).GetAsync(Crew.Banking, world.Source, HttpStatusCode.OK, Cancellation);

        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(copy.Steps.Select(step => step.Action), Is.EqualTo(new[] { "Open the basket", "Pay with the saved card" }));
            Assert.That(copy.Steps.Select(step => step.Id).Intersect(source.Steps.Select(step => step.Id)), Is.Empty, "adopting the ids would move the source's step results onto a case that has never been run");
        });
    }

    [Test]
    public async Task Copying_Should_CarryTheTagsTheClassificationAndTheConditions_When_ACaseIsCloned()
    {
        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(copy.Tags, Is.EquivalentTo(new[] { "regression", "cart" }));
            Assert.That(copy.ClassificationValueIds, Has.Count.EqualTo(1));
            Assert.That(copy.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { CaseCloneSeeder.ConditionTitle }));
        });
    }

    [Test]
    public async Task Copying_Should_FileTheCopyInTheSourcesSuiteOrTheNamedOne_When_ASuiteIsOrIsNotGiven()
    {
        var alongside = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("Alongside"), null, HttpStatusCode.Created, Cancellation);
        var elsewhere = await Api.Cases(lead).CloneAsync(
            Crew.Banking, world.Source, CloneBodies.Into("Elsewhere", Crew.Refunds), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(alongside.SuiteId, Is.EqualTo(Crew.Payments));
            Assert.That(elsewhere.SuiteId, Is.EqualTo(Crew.Refunds));
        });
    }

    [Test]
    public async Task Copying_Should_Answer400NamingTheSuite_When_TheSuiteIsInAnotherProject()
    {
        var response = await Api.Cases(lead).CloneRawAsync(
            Crew.Banking, world.Source, CloneBodies.Into("Elsewhere", Crew.LockedSuite), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Body(response), Does.Contain("suiteId"), "a field error, not a cross-project clone");
    }

    [Test]
    public async Task Copying_Should_LeaveTheSourceCompletelyAlone_When_ACaseIsCloned()
    {
        var before = await Api.Cases(lead).GetRawAsync(Crew.Banking, world.Source, Cancellation);
        await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);
        var after = await Api.Cases(lead).GetRawAsync(Crew.Banking, world.Source, Cancellation);

        Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
        Assert.That(ApiClient.Body(after), Is.EqualTo(ApiClient.Body(before)), "lockVersion and currentVersionNo included: a clone must not write a version against the source");
    }

    [Test]
    public async Task Stripping_Should_DropTheAutomationKeyAndTheStatusWithIt_When_AnAutomatedCaseIsCloned()
    {
        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(copy.AutomationKey, Is.Null, "the key is unique per company: copying it is a violation or an ingested result matching two cases");
            Assert.That(copy.AutomationStatus, Is.EqualTo(AutomationStatus.TO_BE_AUTOMATED), "AUTOMATED without a key is refused, and TO_BE_AUTOMATED is the accurate state");
        });
    }

    [Test]
    public async Task Stripping_Should_KeepTheOtherAutomationStatuses_When_ANotAutomatableCaseIsCloned()
    {
        await Seed.CaseAutomationAsync(Crew.Acme, world.Source, "NOT_AUTOMATABLE", "Needs a physical card reader.", Cancellation);

        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(copy.AutomationStatus, Is.EqualTo(AutomationStatus.NOT_AUTOMATABLE), "only AUTOMATED is special, and only because of the key");
            Assert.That(copy.NotAutomatableReason, Is.EqualTo("Needs a physical card reader."));
        });
    }

    [Test]
    public async Task Stripping_Should_MakeTheCloneADraft_When_TheSourceIsApproved()
    {
        await Seed.CaseApprovedAsync(Crew.Acme, world.Source, Cancellation);
        var source = await Api.Cases(lead).GetAsync(Crew.Banking, world.Source, HttpStatusCode.OK, Cancellation);

        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(source.LifecycleStatus, Is.EqualTo(LifecycleStatus.APPROVED));
            Assert.That(copy.LifecycleStatus, Is.EqualTo(LifecycleStatus.DRAFT), "approval attaches to content a named person read: a laundered sign-off is what an audit exists to catch");
        });
    }

    [Test]
    public async Task Stripping_Should_GiveTheCloneItsOwnKeyAndItsOwnVersionOne_When_ACaseIsCloned()
    {
        var source = await Api.Cases(lead).GetAsync(Crew.Banking, world.Source, HttpStatusCode.OK, Cancellation);

        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(copy.Key, Is.Not.EqualTo(source.Key));
            Assert.That(copy.CurrentVersionNo, Is.EqualTo(1));
            Assert.That((await CaseWrites.VersionsOfAsync(Crew.Acme, copy.Id, Cancellation)).Count, Is.EqualTo(1), "its own history, starting now, not a copy of the source's");
        });
    }

    [Test]
    public async Task Stripping_Should_Answer400NamingTheTitle_When_TheTitleIsBlank()
    {
        var response = await Api.Cases(lead).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Titled("  "), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(response), Does.Contain("title"));
            Assert.That(await CaseWrites.CasesInAsync(Crew.Acme, Crew.Banking, Cancellation), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Stripping_Should_Answer400_When_TheTitleIsOmittedAndTheServerInventsNoCopyOf()
    {
        var response = await Api.Cases(lead).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Empty(), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a default ships two rows a reader cannot tell apart; the dialog is where the suggestion belongs: " + response.Content);
    }

    [Test]
    public async Task Files_Should_GiveTheCloneItsOwnFileUnderAnotherKey_When_TheSourceHasOne()
    {
        await Api.Cases(lead).AttachAsync(Crew.Banking, world.Source, "spec.pdf", "the spec", Cancellation);
        var sourceFile = (await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.Source, Cancellation)).Single();

        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);
        var cloneFiles = await CaseWrites.AttachmentsOfAsync(Crew.Acme, copy.Id, Cancellation);
        var content = await Api.Cases(lead).AttachmentContentRawAsync(Crew.Banking, copy.Id, cloneFiles.Single().Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(cloneFiles, Has.Count.EqualTo(1));
            Assert.That(cloneFiles.Single().StorageKey, Is.Not.EqualTo(sourceFile.StorageKey));
            Assert.That(cloneFiles.Single().Checksum, Is.EqualTo(sourceFile.Checksum), "carried, not recomputed: recomputing would bless whatever the bytes are today");
            Assert.That(content.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(Encoding.UTF8.GetString(content.RawBytes!), Is.EqualTo("the spec"));
        });
    }

    [Test]
    public async Task Files_Should_LeaveTheSourcesFileReadable_When_TheClonesFileIsDeleted()
    {
        var sourceFile = await Api.Cases(lead).AttachAsync(Crew.Banking, world.Source, "spec.pdf", "the spec", Cancellation);
        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);
        var cloneFile = (await CaseWrites.AttachmentsOfAsync(Crew.Acme, copy.Id, Cancellation)).Single();

        var removed = await Api.Cases(lead).RemoveAttachmentRawAsync(Crew.Banking, copy.Id, cloneFile.Id, Cancellation);
        var survivor = await Api.Cases(lead).AttachmentContentRawAsync(Crew.Banking, world.Source, sourceFile, Cancellation);

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
        Assert.Multiple(() =>
        {
            Assert.That(survivor.StatusCode, Is.EqualTo(HttpStatusCode.OK), "two rows over one key mean either delete destroys the other's bytes, and the survivor renders as a file that 404s");
            Assert.That(Encoding.UTF8.GetString(survivor.RawBytes!), Is.EqualTo("the spec"));
        });
    }

    [Test]
    public async Task Files_Should_SkipAFileWhoseBytesAreGone_When_TheSourceHasAnOrphan()
    {
        await Seed.OrphanAttachmentAsync(Crew.Acme, world.Source, "lost.pdf", $"{Crew.Acme:N}/orphan-{Ids.NewId():N}/lost.pdf", Cancellation);

        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, copy.Id, Cancellation), Is.Empty, "one operator incident; cloning it would make it two, the second untraceable to it");
            Assert.That(copy.Attachments, Is.Empty);
        });
    }

    [Test]
    public async Task Replay_Should_CloneOnceAndCopyNothingTwice_When_AnIntentIsRetried()
    {
        await Api.Cases(lead).AttachAsync(Crew.Banking, world.Source, "spec.pdf", "the spec", Cancellation);

        var first = await Api.Cases(lead).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), "intent-1", Cancellation);
        var second = await Api.Cases(lead).CloneRawAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), "intent-1", Cancellation);

        var cloneId = ApiClient.Deserialize<TestCase>(first).Id;
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), "200, so a client can tell 'I made this' from 'I already had this'");
            Assert.That(ApiClient.Deserialize<TestCase>(second).Id, Is.EqualTo(cloneId));
            Assert.That(await CaseWrites.CasesInAsync(Crew.Acme, Crew.Banking, Cancellation), Has.Count.EqualTo(2));
            Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, cloneId, Cancellation), Has.Count.EqualTo(1), "a replay that re-ran the copy would attach a second identical file to a case that has one");
        });
    }

    [Test]
    public async Task Replay_Should_AuditOneRowNamingBothKeys_When_ACaseIsCloned()
    {
        var copy = await Api.Cases(lead).CloneAsync(Crew.Banking, world.Source, CloneBodies.Titled("The copy"), null, HttpStatusCode.Created, Cancellation);
        var source = await Api.Cases(lead).GetAsync(Crew.Banking, world.Source, HttpStatusCode.OK, Cancellation);

        var audit = await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(audit.Single(row => row.Action == "case.cloned").Changes, Does.Contain(source.Key).And.Contain(copy.Key), "the key is what an audit reader recognises a case by");
            Assert.That(audit.Count(row => row.Action == "case.created"), Is.EqualTo(1), "the created row is still written: this is a second row beside it, not a rename");
        });
    }
}
