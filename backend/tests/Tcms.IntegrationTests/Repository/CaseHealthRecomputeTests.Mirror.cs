using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The documentation links: the mirror <c>TestCase.relatedDocuments</c> is served from, <c>case_doc_link</c>. Each fixture is one link crossed with the one thing
/// that decides whether it is copied, and the mirror is rewritten delete-then-insert so a withdrawn link disappears — an upsert passes every other test here and leaves it
/// standing for ever.
/// </summary>
public sealed partial class CaseHealthRecomputeTests
{
    [Test]
    public async Task Mirror_Should_CarryThePageTheBlockAndTheRelationship_When_ACaseIsLinked()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var links = await health.MirroredAsync(world.Acme, world.Case("linked"), Cancellation);

        Assert.That(links, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(links[0].Id, Is.EqualTo(world.LinkedLink), "the doc_link id, not a minted one");
            Assert.That(links[0].TargetKind, Is.EqualTo("DOC_BLOCK"));
            Assert.That(links[0].Relationship, Is.EqualTo("VERIFIES"));
            Assert.That(links[0].PageKey, Is.EqualTo("DOC-1"));
            Assert.That(links[0].PageTitle, Is.EqualTo("Checkout spec"));
            Assert.That(links[0].BlockId, Is.EqualTo(world.SpecBlock));
            Assert.That(links[0].BlockExcerpt, Is.EqualTo("A refund may be issued within 180 days."));
            Assert.That(links[0].Stale, Is.False, "the page has not been edited since the case was authored");
        });
    }

    [Test]
    public async Task Mirror_Should_CopyEveryLink_When_ACaseHasTwo()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var links = await health.MirroredAsync(world.Acme, world.Case("linkedTwice"), Cancellation);

        Assert.That(links.Select(link => link.Relationship), Is.EquivalentTo(new[] { "DERIVED_FROM", "REFERENCES" }));
    }

    [Test]
    public async Task Mirror_Should_CutAMarkAndFlattenTheExcerpt_When_TheStatementIsLong()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var excerpt = (await health.MirroredAsync(world.Acme, world.Case("linkedTwice"), Cancellation))
            .Single(link => link.BlockId == world.LongBlock)
            .BlockExcerpt;

        Assert.That(excerpt, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(excerpt!, Has.Length.LessThanOrEqualTo(160), "the cut is trimmed before the ellipsis, so a space at the 160th character comes back one shorter");
            Assert.That(excerpt, Does.EndWith("…"));
            Assert.That(excerpt.Length, Is.LessThan(CaseHealthSeeder.LongStatement.Length), "it must actually have been cut, or this asserts nothing");
            Assert.That(excerpt, Does.Not.Contain("\n"), "the newline in the block must not reach a panel as a newline");
            Assert.That(excerpt, Does.StartWith("The system shall decline a refund"));
        });
    }

    [Test]
    public async Task Mirror_Should_HaveNoExcerpt_When_TheBlockHasNoWords()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var excerpt = (await health.MirroredAsync(world.Acme, world.Case("linkedTwice"), Cancellation))
            .Single(link => link.BlockId == world.EmptyBlock)
            .BlockExcerpt;

        Assert.That(excerpt, Is.Null, "null and not \"\": two spellings of nothing on the wire is what eventually gets rendered differently");
    }

    [Test]
    public async Task Mirror_Should_MarkTheLinkStale_When_TheSpecWasEditedAfterTheCaseWasAuthored()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var links = await health.MirroredAsync(world.Acme, world.Case("linkedToAMovedSpec"), Cancellation);

        Assert.That(links.Select(link => link.Stale), Is.EqualTo(new[] { true }));
    }

    [Test]
    public async Task Mirror_Should_FallBackToTheCaseCreationTime_When_TheCaseHasNoVersionAtAll()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var links = await health.MirroredAsync(world.Acme, world.Case("linkedWithoutAVersion"), Cancellation);

        Assert.That(
            links.Select(link => link.Stale),
            Is.EqualTo(new[] { false }),
            "created now, linked to a page last edited 120 days ago; without the coalesce the comparison is NULL and the whole refresh aborts");
    }

    [Test]
    public async Task Mirror_Should_DropAWithdrawnLink_When_ItWasMirroredByAnEarlierTick()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var before = await health.MirroredAsync(world.Acme, world.Case("linked"), Cancellation);
        await health.WithdrawLinkAsync(world.Acme, world.LinkedLink, Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(before, Has.Count.EqualTo(1), "the first recompute mirrored the link");
        Assert.That(
            await health.MirroredAsync(world.Acme, world.Case("linked"), Cancellation),
            Is.Empty,
            "an ON CONFLICT upsert leaves the row standing: a case that goes on claiming coverage somebody withdrew");
    }

    [Test]
    public async Task Mirror_Should_CarryTheRepositoryPathRangeAndCommit_When_TheLinkIsAnExternalGitLink()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var git = (await health.MirroredAsync(world.Acme, world.Case("linkedOutside"), Cancellation)).Single(link => link.TargetKind == "EXTERNAL_GIT");

        Assert.Multiple(() =>
        {
            Assert.That(git.Id, Is.EqualTo(world.GitLink));
            Assert.That(git.ExternalRepo, Is.EqualTo("acme/checkout"));
            Assert.That(git.ExternalPath, Is.EqualTo("src/Refund.java"));
            Assert.That(git.ExternalLineStart, Is.EqualTo(40));
            Assert.That(git.ExternalLineEnd, Is.EqualTo(58));
            Assert.That(git.ExternalCommitSha, Is.EqualTo("4f9c2b1"));
            Assert.That(git.ExternalUrl, Is.Null);
            Assert.That(git.PageId, Is.Null, "there is no page");
            Assert.That(git.PageKey, Is.Null);
            Assert.That(git.PageTitle, Is.Null);
            Assert.That(git.BlockId, Is.Null);
            Assert.That(git.BlockExcerpt, Is.Null);
        });
    }

    [Test]
    public async Task Mirror_Should_CarryTheUrlAndNothingElse_When_TheLinkIsAnExternalUrlLink()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var url = (await health.MirroredAsync(world.Acme, world.Case("linkedOutside"), Cancellation)).Single(link => link.TargetKind == "EXTERNAL_URL");

        Assert.Multiple(() =>
        {
            Assert.That(url.Id, Is.EqualTo(world.UrlLink));
            Assert.That(url.ExternalUrl, Is.EqualTo("https://specs.acme.test/refunds"));
            Assert.That(url.Relationship, Is.EqualTo("REFERENCES"));
            Assert.That(url.ExternalRepo, Is.Null);
            Assert.That(url.ExternalPath, Is.Null);
            Assert.That(url.ExternalCommitSha, Is.Null);
        });
    }

    [Test]
    public async Task Mirror_Should_RunBothArms_When_ACaseCarriesABlockLinkAndTwoExternalOnes()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var links = await health.MirroredAsync(world.Acme, world.Case("linkedOutside"), Cancellation);

        Assert.That(
            links.Select(link => link.TargetKind),
            Is.EqualTo(new[] { "DOC_BLOCK", "EXTERNAL_GIT", "EXTERNAL_URL" }),
            "a case carrying only external links could not tell \"both arms ran\" from \"the first arm matched nothing\"");
    }

    [Test]
    public async Task Mirror_Should_NeverMarkAnExternalLinkStale_When_TheCaseIsOld()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var external = (await health.MirroredAsync(world.Acme, world.Case("linkedOutside"), Cancellation)).Where(link => link.TargetKind != "DOC_BLOCK").ToList();

        Assert.That(external, Is.Not.Empty);
        Assert.That(
            external.Select(link => link.Stale),
            Is.All.False,
            "the sha pins the lines, so nothing about the target can have changed; the URL link has no version on either side, and NULL into a NOT NULL boolean aborts the refresh");
    }

    [Test]
    public async Task Mirror_Should_MirrorOntoNoCase_When_ASuitesExternalLinkIsTheOnlyOne()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        var ofTheCase = await health.MirroredAsync(world.Acme, world.Case("externallyLinkedSuite"), Cancellation);
        var ofTheSuite = await health.MirroredAsync(world.Acme, world.AcmeSuite, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ofTheCase, Is.Empty, "source_type = 'TEST_CASE' is on both arms: the case beside the linked suite has nothing");
            Assert.That(ofTheSuite, Is.Empty, "a suite id as a case id would be a foreign key violation, and the refresh would abort rather than mis-render");
        });
    }

    [Test]
    public async Task Mirror_Should_KeepNoExternalLinks_When_TheCaseIsSoftDeleted()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.MirroredAsync(world.Acme, world.Case("linkedOutsideAndRemoved"), Cancellation), Is.Empty);
    }

    [Test]
    public async Task Mirror_Should_KeepNoLinks_When_TheCaseIsSoftDeleted()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(await health.MirroredAsync(world.Acme, world.Case("linkedAndRemoved"), Cancellation), Is.Empty);
    }

    [Test]
    public async Task Mirror_Should_ShowNoLink_When_ThePageIsSoftDeleted()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.MirroredAsync(world.Acme, world.Case("linkedToADeletedPage"), Cancellation),
            Is.Empty,
            "a row with a title and no destination reads as a broken product rather than a withdrawn document");
    }

    [Test]
    public async Task Mirror_Should_ShowNoLink_When_ThePageBelongsToASiblingProject()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.MirroredAsync(world.Acme, world.Case("linkedAcrossProjects"), Cancellation),
            Is.Empty,
            "row-level security returns it, since a sibling project is the same company: only the statement's own project predicate refuses it");
    }

    [Test]
    public async Task Mirror_Should_LeaveAnotherCompanysMirrorAlone_When_OneCompanyIsRefreshed()
    {
        await flow.RecomputeAsync(world.Umbra, Cancellation);
        var umbraBefore = await health.MirroredAsync(world.Umbra, world.Case("foreignLinked"), Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        var umbraAfter = await health.MirroredAsync(world.Umbra, world.Case("foreignLinked"), Cancellation);
        var acmeAfter = await health.MirroredAsync(world.Acme, world.Case("linked"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(umbraBefore, Has.Count.EqualTo(1), "Umbra's own recompute mirrored its link");
            Assert.That(
                umbraAfter,
                Has.Count.EqualTo(1),
                "the refresh is a DELETE with no WHERE clause and relies on row-level security alone: Acme's must not reach Umbra's rows");
            Assert.That(acmeAfter, Has.Count.EqualTo(1), "and it must still have written its own");
        });
    }

    [Test]
    public async Task Mirror_Should_ChangeNothing_When_ItIsRefreshedASecondTime()
    {
        await flow.RecomputeAsync(world.Acme, Cancellation);
        var first = await health.MirroredAsync(world.Acme, world.Case("linkedTwice"), Cancellation);

        await flow.RecomputeAsync(world.Acme, Cancellation);

        Assert.That(
            await health.MirroredAsync(world.Acme, world.Case("linkedTwice"), Cancellation),
            Is.EqualTo(first),
            "the ids are doc_link's, so replacing the table must not renumber anything");
    }
}
