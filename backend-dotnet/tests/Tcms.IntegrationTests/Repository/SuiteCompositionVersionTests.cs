using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>suite_version</c> advancing — a suite's composition, recorded when the resolved membership changes and only then,
/// over HTTP end to end. Ported from <c>backend/src/test/java/com/tcms/repository/SuiteCompositionVersionTest.java</c>.
/// </summary>
/// <remarks>
/// <para>
/// The regression these catch is a number that stops moving, so they assert which acts advance <c>current_version_no</c> and
/// which must not: a suite that <em>loses</em> a case (unfindable after the write; only a two-phase read reconciles it), a
/// version per save (the membership writer is set-semantic), the suite's definition read in place of its resolved
/// membership, the tagged arm (no write to the suite at all), and an approval minting the very version its review pins.
/// </para>
/// <para>
/// The arrangement drives <c>POST /cases</c>, <c>PATCH /cases/{id}</c>, <c>DELETE /cases/{id}</c> and
/// <c>POST /cases/bulk</c>, which plan 027 B4 and B6 port: until then these tests are red on <c>501</c> at their first case
/// call, the right reason. Each test has its own company, so a tag unique to its test is tidiness here, not the isolation it
/// was in Java, where cases accumulated in one project.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class SuiteCompositionVersionTests : BothBackendsTest
{
    private Guid acme;
    private Guid banking;
    private string lead = string.Empty;
    private string approver = string.Empty;

    private CompositionFlow Banking => new(Api, banking, lead, Cancellation);

    [SetUp]
    public async Task SeedAcme()
    {
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        banking = await Seed.NamedProjectAsync(acme, "SCOMP", "Online Banking", Cancellation);
        await Seed.CompanyDefaultsAsync(acme, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, banking, Cancellation);
        var leadId = await Seed.ActiveMemberAsync(acme, "cv-lead", "L. Lead of Acme", Cancellation);
        var approverId = await Seed.ActiveMemberAsync(acme, "cv-approver", "A. Approver", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, banking, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, approverId, banking, Cancellation);
        await Seed.SuiteReviewOnAsync(acme, banking, Cancellation);
        lead = await IssuedSessionAsync(leadId, acme);
        approver = await IssuedSessionAsync(approverId, acme);
    }

    [Test]
    public async Task Creation_Should_RecordVersionOneOfNothing_When_ASuiteIsCreatedEmpty()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation), Is.EqualTo(new[] { 1 }));
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, suite, 1, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Creation_Should_RecordTheMembersItWasBornWith_When_ASuiteIsCreatedCarryingCases()
    {
        var first = await Banking.CreateCaseAsync("Capture a payment", null);
        var second = await Banking.CreateCaseAsync("Void an authorization", null);

        var suite = await Banking.CreateSuiteAsync("Payments", first, second);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation), Is.EqualTo(new[] { 1 }), "the members arrive with the folder: no second composition");
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, suite, 1, Cancellation), Is.EquivalentTo(new[] { first, second }));
        });
    }

    [Test]
    public async Task Advancing_Should_WriteAVersion_When_ACaseIsFiledIntoTheSuite()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");

        var filed = await Banking.CreateCaseAsync("Capture a payment", suite);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(await SuiteRows.CurrentVersionNoAsync(acme, suite, Cancellation), Is.EqualTo(2), "the counter and the row move together");
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, suite, 2, Cancellation), Is.EqualTo(new[] { filed }));
        });
    }

    [Test]
    public async Task Advancing_Should_WriteAVersion_When_ACaseIsAddedThroughTheSuitesOwnEdit()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        var unfiled = await Banking.CreateCaseAsync("Capture a payment", null);

        await Banking.ClaimAsync(suite, unfiled);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, suite, 2, Cancellation), Is.EqualTo(new[] { unfiled }));
        });
    }

    [Test]
    public async Task Advancing_Should_WriteAVersion_When_ACaseIsTaggedIntoARulesReach()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        await Banking.TagRuleAsync(suite, "cv-tagged-arm");
        var beforeTagging = await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation);
        var untagged = await Banking.CreateCaseAsync("Capture a payment", null);

        await Banking.RetagAsync(untagged, "cv-tagged-arm");

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(beforeTagging, Is.EqualTo(new[] { 1 }), "a rule matching nothing changes no membership and writes no version");
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, suite, 2, Cancellation), Is.EqualTo(new[] { untagged }));
        });
    }

    [Test]
    public async Task Advancing_Should_WriteAVersionOnTheSuiteTheCaseLeft_When_ACaseIsRefiledElsewhere()
    {
        var from = await Banking.CreateSuiteAsync("Payments");
        var to = await Banking.CreateSuiteAsync("Refunds");
        var moved = await Banking.CreateCaseAsync("Capture a payment", from);

        await Banking.RefileAsync(moved, to);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, from, Cancellation), Is.EqualTo(new[] { 1, 2, 3 }), "the losing suite is unfindable a line after the write");
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, from, 3, Cancellation), Is.Empty);
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, to, Cancellation), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, to, 2, Cancellation), Is.EqualTo(new[] { moved }));
        });
    }

    [Test]
    public async Task Advancing_Should_WriteAVersionOnEverySuiteThatHeldIt_When_ACaseIsDeleted()
    {
        var filed = await Banking.CreateSuiteAsync("Payments");
        var claimed = await Banking.CreateSuiteAsync("Regression");
        var doomed = await Banking.CreateCaseAsync("Capture a payment", filed);
        await Banking.ClaimAsync(claimed, doomed);

        await Banking.DeleteCaseAsync(doomed);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, filed, Cancellation), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, filed, 3, Cancellation), Is.Empty);
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, claimed, Cancellation), Is.EqualTo(new[] { 1, 2, 3 }), "a soft-deleted case leaves all three arms");
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, claimed, 3, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Unchanged_Should_WriteNothing_When_TheSuiteDialogIsSavedWithoutChangingMembership()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        var unfiled = await Banking.CreateCaseAsync("Capture a payment", null);
        await Banking.ClaimAsync(suite, unfiled);

        await Banking.ClaimAsync(suite, unfiled);
        await Banking.ClaimAsync(suite, unfiled);

        Assert.That(
            await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation),
            Is.EqualTo(new[] { 1, 2 }),
            "the writer is set-semantic: an unconditional bump would mint a version on every Save");
    }

    [Test]
    public async Task Unchanged_Should_WriteNothing_When_ASuiteIsRenamed()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        await Banking.CreateCaseAsync("Capture a payment", suite);

        await Banking.RenameAsync(suite, "Payments and refunds");

        Assert.That(await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation), Is.EqualTo(new[] { 1, 2 }), "a name is content");
    }

    [Test]
    public async Task Unchanged_Should_WriteNothingOnTheSuitesHoldingIt_When_ACasesTitleIsEdited()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        var edited = await Banking.CreateCaseAsync("Capture a payment", suite);

        await Banking.RetitleAsync(edited, "Capture a payment in full");

        Assert.That(
            await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation),
            Is.EqualTo(new[] { 1, 2 }),
            "the commonest write in the product must take decide()'s false branch");
    }

    [Test]
    public async Task Unchanged_Should_WriteNothing_When_ACaseIsFiledIntoASuiteThatAlreadyClaimedItByTag()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        await Banking.TagRuleAsync(suite, "cv-already-tagged");
        var tagged = await Banking.CreateCaseAsync("Capture a payment", null);
        await Banking.RetagAsync(tagged, "cv-already-tagged");
        var beforeFiling = await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation);

        await Banking.RefileAsync(tagged, suite);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(beforeFiling, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(
                await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation),
                Is.EqualTo(new[] { 1, 2 }),
                "already a member through the tag arm: what the folder holds is unchanged");
        });
    }

    [Test]
    public async Task ThePin_Should_NameTheCompositionStandingAtSubmission_When_ASuiteIsApproved()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        await Banking.CreateCaseAsync("Capture a payment", suite);
        await Banking.CreateCaseAsync("Void an authorization", suite);

        await Banking.MoveSuiteAsync(lead, suite, LifecycleStatus.IN_REVIEW);
        await Banking.MoveSuiteAsync(approver, suite, LifecycleStatus.APPROVED);

        Assert.That(
            await SuiteRows.PinnedVersionNoAsync(acme, suite, "APPROVED", Cancellation),
            Is.EqualTo(3),
            "two cases filed after the create: the composition in force is v3, not the constant 1");
    }

    [Test]
    public async Task ThePin_Should_NotMintItsOwnVersion_When_ASuiteIsApproved()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        await Banking.CreateCaseAsync("Capture a payment", suite);

        await Banking.MoveSuiteAsync(lead, suite, LifecycleStatus.IN_REVIEW);
        await Banking.MoveSuiteAsync(approver, suite, LifecycleStatus.APPROVED);

        Assert.That(
            await SuiteRows.VersionNumbersAsync(acme, suite, Cancellation),
            Is.EqualTo(new[] { 1, 2 }),
            "approving does not change what is in the folder, and the pin must name what was approved");
    }

    [Test]
    public async Task ThePin_Should_StayWhereItWas_When_TheCompositionChangesAfterTheApproval()
    {
        var suite = await Banking.CreateSuiteAsync("Payments");
        await Banking.CreateCaseAsync("Capture a payment", suite);
        await Banking.MoveSuiteAsync(lead, suite, LifecycleStatus.IN_REVIEW);
        await Banking.MoveSuiteAsync(approver, suite, LifecycleStatus.APPROVED);

        await Banking.CreateCaseAsync("Void an authorization", suite);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.CurrentVersionNoAsync(acme, suite, Cancellation), Is.EqualTo(3));
            Assert.That(await SuiteRows.PinnedVersionNoAsync(acme, suite, "APPROVED", Cancellation), Is.EqualTo(2), "a past claim stays true");
        });
    }

    [Test]
    public async Task Bulk_Should_WriteOneVersionPerSuite_When_ThreeCasesMoveBetweenTwoSuites()
    {
        var from = await Banking.CreateSuiteAsync("Payments");
        var to = await Banking.CreateSuiteAsync("Refunds");
        var capture = await Banking.CreateCaseAsync("Capture a payment", from);
        var voided = await Banking.CreateCaseAsync("Void an authorization", from);
        var settle = await Banking.CreateCaseAsync("Settle a batch", from);
        var before = await SuiteRows.VersionNumbersAsync(acme, from, Cancellation);

        await Banking.MoveCasesToSuiteAsync(to, false, capture, voided, settle);

        var after = await SuiteRows.VersionNumbersAsync(acme, from, Cancellation);
        var arrived = await SuiteRows.VersionNumbersAsync(acme, to, Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(after, Has.Count.EqualTo(before.Count + 1), "one row for the whole operation, not one per case");
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, from, after[^1], Cancellation), Is.Empty);
            Assert.That(await SuiteRows.SnapshotCaseIdsAsync(acme, to, arrived[^1], Cancellation), Is.EquivalentTo(new[] { capture, voided, settle }));
        });
    }

    [Test]
    public async Task Bulk_Should_WriteNothingAtAll_When_TheMoveIsADryRun()
    {
        var from = await Banking.CreateSuiteAsync("Payments");
        var to = await Banking.CreateSuiteAsync("Refunds");
        var previewed = await Banking.CreateCaseAsync("Capture a payment", from);
        var fromBefore = await SuiteRows.VersionNumbersAsync(acme, from, Cancellation);
        var toBefore = await SuiteRows.VersionNumbersAsync(acme, to, Cancellation);

        await Banking.MoveCasesToSuiteAsync(to, true, previewed);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, from, Cancellation), Is.EqualTo(fromBefore));
            Assert.That(await SuiteRows.VersionNumbersAsync(acme, to, Cancellation), Is.EqualTo(toBefore), "a preview that wrote a composition would mutate behind the flag that promises it does not");
        });
    }
}
