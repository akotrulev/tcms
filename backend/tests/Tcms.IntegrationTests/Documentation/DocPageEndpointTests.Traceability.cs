using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class DocPageEndpointTests
{
    /// <summary>A linked block is not collateral. The links are written past the API, as the Java wrote them.</summary>
    public sealed class Traceability : DocPageFixture
    {
        [Test]
        public async Task Should_Answer409AndChangeNothing_When_AnEditRemovesALinkedBlock()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks(
                    "Refunds",
                    DocPageBodies.Paragraph(null, "Refunds are issued within 5 days."),
                    DocPageBodies.Paragraph(null, "Partial refunds are pro-rated.")),
                Cancellation);
            var linked = created.Blocks[0].Id;
            var other = created.Blocks[1].Id;
            await Seed.DocLinkAsync(World.Acme, linked, "TEST_CASE", Ids.NewId(), "VERIFIES", Cancellation);

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, created.Id, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(other, "Rewritten.")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var blocks = await DocRows.BlockIdsAsync(World.Acme, created.Id, Cancellation);
            var text = await DocRows.BlockTextAsync(World.Acme, other, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("link"));
                Assert.That(blocks, Is.EqualTo(new[] { linked, other }));
                Assert.That(text, Is.EqualTo("Partial refunds are pro-rated."), "the rewrite that shared the request did not happen either");
            });
        }

        [Test]
        public async Task Should_Save_When_ALinkedBlockIsEditedInPlace()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds in 5 days.")), Cancellation);
            var linked = created.Blocks[0].Id;
            await Seed.DocLinkAsync(World.Acme, linked, "TEST_CASE", Ids.NewId(), "VERIFIES", Cancellation);

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, created.Id, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(linked, "Refunds in 3 days.")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"the refusal is about removal, not about touching a linked block: {response.Content}");
            Assert.That(await DocRows.BlockTextAsync(World.Acme, linked, Cancellation), Is.EqualTo("Refunds in 3 days."));
        }

        [Test]
        public async Task Should_Answer409AndKeepThePage_When_APageWithALinkedBlockIsDeleted()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, created.Blocks[0].Id, "TEST_CASE", Ids.NewId(), "VERIFIES", Cancellation);

            var response = await Api.DocPages(Lead).DeleteRawAsync(World.Banking, created.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var deletedAt = await DocRows.DeletedAtOfAsync(World.Acme, created.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("archive"), "the message must offer the action that does work");
                Assert.That(deletedAt, Is.Null);
            });
        }

        [Test]
        public async Task Should_RemoveTheBlock_When_NothingLinksToIt()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Keep"), DocPageBodies.Paragraph(null, "Drop")),
                Cancellation);
            var keep = created.Blocks[0].Id;

            await Api.DocPages(Lead).EditAsync(
                World.Banking, created.Id, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(keep, "Keep")), Cancellation);

            Assert.That(await DocRows.BlockIdsAsync(World.Acme, created.Id, Cancellation), Is.EqualTo(new[] { keep }));
        }
    }

    /// <summary>
    /// The coverage marker a verified block carries. The cases, their mirrored results and the links are written past the API: the
    /// marker reads <c>case_health</c>, which is <c>repository</c>'s to maintain.
    /// </summary>
    public sealed class Coverage : DocPageFixture
    {
        private CoverageCases cases = null!;

        [SetUp]
        public async Task SeedTheCases()
        {
            cases = await new DocPageSeeder(Seed).CoverageAsync(World, Cancellation);
        }

        [Test]
        public async Task Should_CarryTheCountsAndKeys_When_TwoCasesVerifyTheBlock()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds in 5 days.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Passing, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Failing, "VERIFIES", Cancellation);

            var marker = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0].Coverage;

            Assert.That(marker, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(marker!.LinkedCases, Is.EqualTo(2));
                Assert.That(marker.Passed, Is.EqualTo(1));
                Assert.That(marker.Failed, Is.EqualTo(1));
                Assert.That(marker.NotRun, Is.Zero);
                Assert.That(marker.CaseKeys, Is.EquivalentTo(new[] { "DCTC-1", "DCTC-2" }));
            });
        }

        [Test]
        public async Task Should_SumToLinkedCases_When_TheResultKindsAreMixed()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Passing, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Failing, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Blocked, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Unexecuted, "VERIFIES", Cancellation);

            var marker = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0].Coverage;

            Assert.That(marker, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(marker!.LinkedCases, Is.EqualTo(4));
                Assert.That(marker.Passed, Is.EqualTo(1));
                Assert.That(marker.Failed, Is.EqualTo(1));
                Assert.That(marker.NotRun, Is.EqualTo(2));
            });
        }

        [Test]
        public async Task Should_CountABlockedCaseAsNotRun_When_ItIsNotAVerdict()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Blocked, "VERIFIES", Cancellation);

            var marker = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0].Coverage;

            Assert.That(marker, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(marker!.NotRun, Is.EqualTo(1));
                Assert.That(marker.Passed, Is.Zero);
                Assert.That(marker.Failed, Is.Zero, "counting it as failed would report a failure nobody observed");
            });
        }

        [Test]
        public async Task Should_StillCountTheCase_When_ItHasNeverBeenExecuted()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Unexecuted, "VERIFIES", Cancellation);

            var marker = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0].Coverage;

            Assert.That(marker, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(marker!.LinkedCases, Is.EqualTo(1));
                Assert.That(marker.NotRun, Is.EqualTo(1));
                Assert.That(marker.CaseKeys, Is.EqualTo(new[] { "DCTC-4" }));
            });
        }

        [Test]
        public async Task Should_ServeTheLinkAndNoMarker_When_TheOnlyLinkIsAReference()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Passing, "REFERENCES", Cancellation);

            var block = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0];

            Assert.Multiple(() =>
            {
                Assert.That(block.Links, Has.Count.EqualTo(1));
                Assert.That(block.Coverage, Is.Null, "the coverage matrix counts only VERIFIES");
            });
        }

        [Test]
        public async Task Should_CountTheCaseOnce_When_ItIsLinkedTwice()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Passing, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Passing, "VERIFIES", Cancellation);

            var block = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0];

            Assert.That(block.Coverage, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(block.Links, Has.Count.EqualTo(2), "a concurrent double submit can leave two rows");
                Assert.That(block.Coverage!.LinkedCases, Is.EqualTo(1));
                Assert.That(block.Coverage.CaseKeys, Is.EqualTo(new[] { "DCTC-1" }));
            });
        }

        [Test]
        public async Task Should_LeaveADeletedCaseOutOfBoth_When_BulletsAndMarkerAreRendered()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Passing, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Deleted, "VERIFIES", Cancellation);

            var block = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0];

            Assert.That(block.Coverage, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(block.Links, Has.Count.EqualTo(1));
                Assert.That(block.Coverage!.LinkedCases, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_ServeNeitherLinkNorMarker_When_TheCaseIsASiblingProjects()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.SiblingProjects, "VERIFIES", Cancellation);

            var block = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0];

            Assert.Multiple(() =>
            {
                Assert.That(block.Links, Is.Empty, "row-level security allows the company's case; only the project predicate keeps its key off the page");
                Assert.That(block.Coverage, Is.Null);
            });
        }

        [Test]
        public async Task Should_ListTheCaseKeysInTheBulletsOrder_When_SeveralVerify()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Passing, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Failing, "VERIFIES", Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "TEST_CASE", cases.Blocked, "VERIFIES", Cancellation);

            var block = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0];

            Assert.That(block.Coverage, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(block.Links, Has.Count.EqualTo(3));
                Assert.That(block.Coverage!.CaseKeys, Is.EqualTo(block.Links.Select(link => link.SourceKey)));
            });
        }

        [Test]
        public async Task Should_ServeTheMarker_When_ThePageIsSaved()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds in 5 days.")), Cancellation);
            var block = created.Blocks[0].Id;
            await Seed.DocLinkAsync(World.Acme, block, "TEST_CASE", cases.Passing, "VERIFIES", Cancellation);

            var edited = await Api.DocPages(Lead).EditAsync(
                World.Banking, created.Id, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(block, "Refunds in 3 days.")), Cancellation);

            Assert.That(edited.Blocks[0].Coverage, Is.Not.Null, "a write path that drops the marker makes every edit look like it un-verified the statement");
            Assert.That(edited.Blocks[0].Coverage!.Passed, Is.EqualTo(1));
        }

        [Test]
        public async Task Should_ServeABulletAndNoMarker_When_TheLinkIsASuite()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Refunds", DocPageBodies.Paragraph(null, "Refunds.")), Cancellation);
            await Seed.DocLinkAsync(World.Acme, page.Blocks[0].Id, "SUITE", cases.Suite, "VERIFIES", Cancellation);

            var block = (await Api.DocPages(Lead).GetAsync(World.Banking, page.Id, Cancellation)).Blocks[0];

            Assert.Multiple(() =>
            {
                Assert.That(block.Links, Has.Count.EqualTo(1));
                Assert.That(block.Coverage, Is.Null);
            });
        }
    }
}
