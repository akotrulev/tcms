namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The linkage signals and the owner check. <c>unlinked</c> and <c>outdated_spec_changed</c> are read off the <c>case_doc_link</c> mirror the same recompute rewrote a
/// statement earlier, so they are the only signals whose correctness depends on where their statement sits: one test pins the order. The owner check asks only about
/// whom, so its fixtures are people — an account and a membership each, with the near neighbours (an invitee is not an ex-colleague, an active member not a deactivated
/// account) that must not fire.
/// </summary>
public sealed partial class CaseHealthRecomputeTests
{
    [Test]
    public async Task Linkage_Should_RaiseUnlinked_When_ACaseIsLinkedToNothing()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("never"), Cancellation), Does.Contain("unlinked"));
    }

    [Test]
    public async Task Linkage_Should_RaiseNeitherSignal_When_ACaseIsLinkedToAnUnmovedSpec()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("linked"), Cancellation),
            Is.EqualTo(new[] { "never_executed" }),
            "one VERIFIES link into a page last edited before the case was authored");
    }

    [Test]
    public async Task Linkage_Should_RaiseOutdatedAndNotUnlinked_When_TheLinkedSpecMoved()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("linkedToAMovedSpec"), Cancellation),
            Is.EquivalentTo(new[] { "outdated_spec_changed", "never_executed" }),
            "the two are independent: this case has a link, so it is not unlinked, and that link is stale, so it is outdated");
    }

    [Test]
    public async Task Linkage_Should_RaiseOutdated_When_OneStaleLinkAmongSeveralIsNotAVerifiesLink()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("linkedToOneMovedSpecOfTwo"), Cancellation),
            Is.EquivalentTo(new[] { "outdated_spec_changed", "never_executed" }),
            "bool_or, not the first row and not bool_and; the moved link is DERIVED_FROM, so narrowing this term to VERIFIES fails here");
    }

    [Test]
    public async Task Linkage_Should_NotRaiseUnlinked_When_TheOnlyLinkIsAReference()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("linkedByReferenceOnly"), Cancellation),
            Is.EqualTo(new[] { "never_executed" }),
            "the decision: every relationship counts as a link, because the chip renders inches from the panel listing the link it would be denying");
    }

    [Test]
    public async Task Linkage_Should_NotRaiseUnlinked_When_TheOnlyLinkIsExternal()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("linkedOnlyOutside"), Cancellation),
            Is.EqualTo(new[] { "never_executed" }),
            "an external target clears UNLINKED and can never raise the other: nothing about it can have moved that this database can see");
    }

    [Test]
    public async Task Linkage_Should_RaiseUnlinked_When_TheOnlyLinkIsIntoASoftDeletedPage()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("linkedToADeletedPage"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked" }),
            "the case has a doc_link row; the mirror drops it because the page is gone, so the panel shows nothing and the chip must agree with it");
    }

    [Test]
    public async Task Linkage_Should_RaiseUnlinked_When_TheOnlyLinkIsIntoASiblingProjectsPage()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("linkedAcrossProjects"), Cancellation), Is.EquivalentTo(new[] { "never_executed", "unlinked" }));
    }

    [Test]
    public async Task Linkage_Should_RaiseUnlinked_When_OnlyTheSuiteIsLinked()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("externallyLinkedSuite"), Cancellation),
            Is.EquivalentTo(new[] { "never_executed", "unlinked" }),
            "a suite-level link is a claim about the suite: inheriting it would silence the signal for every case under a suite somebody linked once");
    }

    [Test]
    public async Task Linkage_Should_CountALinkMadeSinceTheLastTick_When_TheNextRecomputeRuns()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var before = await health.SignalsAsync(world.Acme, world.Case("never"), Cancellation);
        await health.LinkAsync(world.Acme, world.LateLink, world.Case("never"), world.SpecBlock, Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(before, Does.Contain("unlinked"), "unlinked before the link was made");
        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("never"), Cancellation),
            Is.EqualTo(new[] { "never_executed" }),
            "one recompute, not two: SpecLinkage must run after the mirror refresh in the same unit of work, or it reads the previous tick's rows");
    }

    [Test]
    public async Task Linkage_Should_RaiseUnlinkedAgain_When_TheLastLinkIsWithdrawn()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var before = await health.SignalsAsync(world.Acme, world.Case("linked"), Cancellation);
        await health.WithdrawLinkAsync(world.Acme, world.LinkedLink, Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(before, Does.Not.Contain("unlinked"), "linked before the link was withdrawn");
        Assert.That(await health.SignalsAsync(world.Acme, world.Case("linked"), Cancellation), Does.Contain("unlinked"));
    }

    [Test]
    public async Task Linkage_Should_ClearBothFlags_When_AnEarlierTickLeftThemOnACleanCase()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        await health.SetSignalAsync(world.Acme, world.Case("linked"), "outdated_spec_changed", true, Cancellation);
        await health.SetSignalAsync(world.Acme, world.Case("linked"), "unlinked", true, Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("linked"), Cancellation),
            Is.EqualTo(new[] { "never_executed" }),
            "both columns are in the ON CONFLICT's SET list, so a false is written and not merely omitted");
    }

    [Test]
    public async Task Owner_Should_RaiseNothingOfItsOwn_When_TheOwnerIsAnActiveMemberOfAnActiveAccount()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.SignalsAsync(world.Acme, world.Case("ownedByAColleague"), Cancellation), Is.EqualTo(new[] { "never_executed", "unlinked" }));
    }

    [Test]
    public async Task Owner_Should_OrphanTheCase_When_TheOwnersAccountIsDeactivated()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ownedByADeactivatedAccount"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked", "orphaned" }),
            "the instance-wide off switch with the membership left ACTIVE: an implementation reading company_membership alone passes every other test in this group");
    }

    [Test]
    public async Task Owner_Should_OrphanTheCase_When_TheOwnerWasOffboarded()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ownedByAnOffboardedColleague"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked", "orphaned" }),
            "removal writes REMOVED and deletes nothing, precisely so authorship survives: this is what that leaves behind");
    }

    [Test]
    public async Task Owner_Should_OrphanTheCase_When_TheOwnerWasNeverAMemberOfTheCompany()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ownedByAStranger"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked", "orphaned" }),
            "the m.user_id IS NULL term: checking only status = 'REMOVED' reports a case owned by somebody the company has no record of as owned");
    }

    [Test]
    public async Task Owner_Should_NotOrphanTheCase_When_TheOwnersInvitationIsOutstanding()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ownedByAnInvitee"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "\"not ACTIVE\" is the shorter predicate and wrong: a case assigned to a colleague being onboarded would read \"owner has left\" for their whole first week");
    }

    [Test]
    public async Task Owner_Should_NotOrphanTheCase_When_ItHasNoOwner()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("unowned"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "owner_id is nullable and unowned cases are ordinary: \"nobody owns these\" is a population, and the by-owner breakdown is where a population belongs");
    }

    [Test]
    public async Task Owner_Should_JudgeTheSamePersonPerCompany_When_TheyWereRemovedFromOneAndNotTheOther()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        await flow.RecomputeAsync(world.Umbra, Cancellation);

        var removedInAcme = await health.SignalsAsync(world.Acme, world.Case("ownedByAnOffboardedColleague"), Cancellation);
        var workingInUmbra = await health.SignalsAsync(world.Umbra, world.Case("foreignOwned"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(removedInAcme, Does.Contain("orphaned"), "removed in Acme");
            Assert.That(workingInUmbra, Does.Not.Contain("orphaned"), "the same person, working in Umbra: asking \"is this person gone\" rather than \"gone from this company\"");
        });
    }

    [Test]
    public async Task Owner_Should_ClearTheFlag_When_TheOwnerIsReinvited()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var before = await health.SignalsAsync(world.Acme, world.Case("ownedByAnOffboardedColleague"), Cancellation);
        await health.SetMembershipAsync(world.Acme, world.Contractor, "ACTIVE", Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(before, Does.Contain("orphaned"), "orphaned while the membership was REMOVED");
        Assert.That(
            await health.SignalsAsync(world.Acme, world.Case("ownedByAnOffboardedColleague"), Cancellation),
            Is.EqualTo(new[] { "never_executed", "unlinked" }),
            "nothing sets this flag false by hand, so only its cause going away can clear it: a false is written, not merely not written");
    }
}
