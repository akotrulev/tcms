using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class DocPageEndpointTests
{
    /// <summary>An edited block keeps its id: the decision the module is built around.</summary>
    public sealed class BlockIdentity : DocPageFixture
    {
        [Test]
        public async Task Should_KeepTheBlockIds_When_ATypoInAHeadingIsFixed()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks(
                    "Refunds",
                    DocPageBodies.Heading(null, 1, "Full refudns"),
                    DocPageBodies.Paragraph(null, "A refund is issued within 5 days.")),
                Cancellation);
            var heading = created.Blocks[0].Id;
            var paragraph = created.Blocks[1].Id;

            var edited = await Api.DocPages(Lead).EditAsync(
                World.Banking,
                created.Id,
                DocPageBodies.WithBlocks(
                    "Refunds",
                    DocPageBodies.Heading(heading, 1, "Full refunds"),
                    DocPageBodies.Paragraph(paragraph, "A refund is issued within 5 days.")),
                Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(edited.Blocks.Select(block => block.Id), Is.EqualTo(new[] { heading, paragraph }), "delete-and-recreate passes every other check here");
                Assert.That(edited.Blocks[0].Text, Is.EqualTo("Full refunds"));
            });
        }

        [Test]
        public async Task Should_KeepTheId_When_AParagraphBecomesAHeading()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Refunds")), Cancellation);
            var blockId = created.Blocks[0].Id;

            var edited = await Api.DocPages(Lead).EditAsync(
                World.Banking, created.Id, DocPageBodies.WithBlocks("Doc", DocPageBodies.Heading(blockId, 2, "Refunds")), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(edited.Blocks[0].Id, Is.EqualTo(blockId), "a formatting change forced through delete-and-recreate drops every link");
                Assert.That(edited.Blocks[0].BlockType, Is.EqualTo(DocBlockBlockType.Heading));
                Assert.That(edited.Blocks[0].Level, Is.EqualTo(2));
            });
        }

        [Test]
        public async Task Should_RenumberPositionsAndNothingElse_When_ABlockIsInsertedInTheMiddle()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "First"), DocPageBodies.Paragraph(null, "Third")),
                Cancellation);
            var first = created.Blocks[0].Id;
            var third = created.Blocks[1].Id;

            var edited = await Api.DocPages(Lead).EditAsync(
                World.Banking,
                created.Id,
                DocPageBodies.WithBlocks(
                    "Doc",
                    DocPageBodies.Paragraph(first, "First"),
                    DocPageBodies.Paragraph(null, "Second"),
                    DocPageBodies.Paragraph(third, "Third")),
                Cancellation);

            Assert.That(edited.Blocks, Has.Count.EqualTo(3));
            Assert.Multiple(() =>
            {
                Assert.That(edited.Blocks[0].Id, Is.EqualTo(first));
                Assert.That(edited.Blocks[2].Id, Is.EqualTo(third));
                Assert.That(edited.Blocks.Select(block => block.Position), Is.EqualTo(new[] { 0, 1, 2 }), "position is assigned from array order, never sent");
                Assert.That(edited.Blocks.Select(block => block.Id), Is.Unique);
            });
        }

        [Test]
        public async Task Should_Answer400AndCreateNothing_When_AnIdIsNotOnThisPage()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Only")), Cancellation);
            var stranger = Ids.NewId();

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, created.Id, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(stranger, "Only")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var stored = await DocRows.BlockIdsAsync(World.Acme, created.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].id"));
                Assert.That(stored, Does.Not.Contain(stranger), "created under the submitted id, a client that believes it edited one block has made another");
            });
        }

        [Test]
        public async Task Should_Answer400_When_OneIdIsSentTwice()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Only")), Cancellation);
            var blockId = created.Blocks[0].Id;

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking,
                created.Id,
                DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(blockId, "One"), DocPageBodies.Paragraph(blockId, "Two")),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[1].id"));
        }

        [Test]
        public async Task Should_Answer400_When_ACreateSendsABlockId()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(Ids.NewId(), "Mine")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].id"));
        }
    }

    /// <summary>A <c>table</c> block's cells and the shape rules that keep them honest.</summary>
    public sealed class TableBlocks : DocPageFixture
    {
        private static IEnumerable<TestCaseData> WrongRows()
        {
            yield return new TestCaseData(DocPageBodies.Table(null, "Not a table", ["a"]).With("blockType", "paragraph")).SetArgDisplayNames("rows on a paragraph");
            yield return new TestCaseData(DocPageBodies.Table(null, "Empty")).SetArgDisplayNames("a table with none");
        }

        [Test]
        public async Task Should_KeepTheCellsAndTheCaption_When_ATableIsCreated()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Limits", DocPageBodies.Table(null, "Transfer limits by tier", ["Tier", "Daily limit"], ["Basic", "1000"])),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var created = ApiClient.Deserialize<DocPage>(response);
            var reread = await Api.DocPages(Lead).GetAsync(World.Banking, created.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(created.Blocks[0].BlockType, Is.EqualTo(DocBlockBlockType.Table));
                Assert.That(created.Blocks[0].Text, Is.EqualTo("Transfer limits by tier"));
                Assert.That(created.Blocks[0].Rows![0][1], Is.EqualTo("Daily limit"));
                Assert.That(created.Blocks[0].Rows![1][0], Is.EqualTo("Basic"));
                Assert.That(reread.Blocks[0].Rows![1][1], Is.EqualTo("1000"), "a field the create echoes and never persists is gone on the next load");
            });
        }

        [TestCaseSource(nameof(WrongRows))]
        public async Task Should_Answer400_When_RowsAreOnTheWrongBlockOrMissing(CaseBody block)
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.WithBlocks("Doc", block), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].rows"));
        }

        [Test]
        public async Task Should_Answer400NamingTheRow_When_ARowIsShort()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Doc", DocPageBodies.Table(null, "Limits", ["Tier", "Daily limit", "Monthly limit"], ["Basic", "1000"])),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].rows[1]"), "padding would make an invented cell look like a typed empty one");
        }

        [Test]
        public async Task Should_Answer400SayingWhy_When_ACellIsOverTheCap()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Doc", DocPageBodies.Table(null, "Limits", ["Tier", "Note"], ["Basic", new string('x', 501)])),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].rows[1][1]"));
                Assert.That(ApiClient.FieldErrors(response, "blocks[0].rows[1][1]"), Has.Some.Contains("cannot link to a cell"));
            });
        }

        [Test]
        public async Task Should_Answer400_When_ARowIsWiderThanTheHeader()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Doc", DocPageBodies.Table(null, "Limits", ["Tier", "Daily limit"], ["Basic", "1000", "and a stray cell"])),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].rows[1]"), "the header decides the width, not the widest row");
        }

        [Test]
        public async Task Should_WriteAVersion_When_OneCellIsEdited()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Limits", DocPageBodies.Table(null, "Transfer limits", ["Tier", "Daily limit"], ["Basic", "1000"])),
                Cancellation);

            await Api.DocPages(Lead).EditAsync(
                World.Banking,
                created.Id,
                DocPageBodies.WithBlocks(
                    "Limits", DocPageBodies.Table(created.Blocks[0].Id, "Transfer limits", ["Tier", "Daily limit"], ["Basic", "2500"])),
                Cancellation);

            var versions = await DocRows.VersionNumbersAsync(World.Acme, created.Id, Cancellation);
            Assert.That(versions, Is.EqualTo(new[] { 1, 2 }), "a content field the snapshot does not carry can be rewritten while the history says nothing happened");
        }

        [Test]
        public async Task Should_StoreNoRowsKey_When_AParagraphIsSnapshotted()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Body")), Cancellation);

            var snapshot = await DocRows.LatestSnapshotAsync(World.Acme, created.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(snapshot, Does.Contain("\"text\": \"Body\""));
                Assert.That(snapshot, Does.Not.Contain("rows"), "a null member written into the snapshot moves every stored hash");
                Assert.That(snapshot, Does.Not.Contain("attachmentId"));
            });
        }
    }

    /// <summary>An <c>image</c> block names a file the page already holds.</summary>
    public sealed class ImageBlocks : DocPageFixture
    {
        private static readonly byte[] Pixel = [1, 2, 3];

        [Test]
        public async Task Should_RoundTripTheFileIdAndKeepTheList_When_AnImageNamesOneOfThePagesFiles()
        {
            var page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Checkout"), Cancellation);
            var attached = await Api.DocPageAttachments(Lead)
                .AttachRawAsync(World.Banking, page.Id, "wireframe.png", "image/png", Pixel, Cancellation);
            Assert.That(attached.StatusCode, Is.EqualTo(HttpStatusCode.Created), attached.Content);
            var file = ApiClient.Deserialize<Attachment>(attached).Id;

            var edited = await Api.DocPages(Lead).EditAsync(
                World.Banking,
                page.Id,
                DocPageBodies.WithBlocks("Checkout", DocPageBodies.Image(null, "The checkout screen, with the totals panel on the right", file)),
                Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(edited.Blocks[0].BlockType, Is.EqualTo(DocBlockBlockType.Image));
                Assert.That(edited.Blocks[0].AttachmentId, Is.EqualTo(file));
                Assert.That(edited.Blocks[0].Text, Is.EqualTo("The checkout screen, with the totals panel on the right"));
                Assert.That(edited.Attachments, Has.Count.EqualTo(1), "a save that appears to delete every file on the page");
            });
        }

        [Test]
        public async Task Should_Answer400SayingWhatToDo_When_ACreateCarriesAnImage()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking, DocPageBodies.WithBlocks("Checkout", DocPageBodies.Image(null, "A wireframe", Ids.NewId())), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].attachmentId"));
                Assert.That(ApiClient.FieldErrors(response, "blocks[0].attachmentId"), Has.Some.Contains("Create the page"));
            });
        }

        [Test]
        public async Task Should_Answer400_When_AnImageNamesAnotherPagesFile()
        {
            var mine = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Mine"), Cancellation);
            var theirs = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Theirs"), Cancellation);
            var theirFile = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, theirs.Id, "diagram.png", Cancellation);

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, mine.Id, DocPageBodies.WithBlocks("Mine", DocPageBodies.Image(null, "Their diagram", theirFile.Id)), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].attachmentId"));
        }

        [Test]
        public async Task Should_Answer400ForBlankAltTextOnly_When_AnEmptyParagraphIsStillLegal()
        {
            var page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Checkout"), Cancellation);
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, page.Id, "wireframe.png", Cancellation);

            var image = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, page.Id, DocPageBodies.WithBlocks("Checkout", DocPageBodies.Image(null, "   ", file.Id)), null, Cancellation);
            var paragraph = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, page.Id, DocPageBodies.WithBlocks("Checkout", DocPageBodies.Paragraph(null, string.Empty)), null, Cancellation);

            Assert.That(image.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), image.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(image), Does.Contain("blocks[0].text"), "an image in a specification is never decorative");
                Assert.That(paragraph.StatusCode, Is.EqualTo(HttpStatusCode.OK), paragraph.Content);
            });
        }

        [Test]
        public async Task Should_Answer400_When_AParagraphNamesAFile()
        {
            var page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Checkout"), Cancellation);
            var file = await Api.DocPageAttachments(Lead).AttachAsync(World.Banking, page.Id, "wireframe.png", Cancellation);
            var block = DocPageBodies.Image(null, "Body", file.Id).With("blockType", "paragraph");

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, page.Id, DocPageBodies.WithBlocks("Checkout", block), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].attachmentId"));
        }

        [Test]
        public async Task Should_Answer400_When_AnImageNamesNoFile()
        {
            var page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Checkout"), Cancellation);

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, page.Id, DocPageBodies.WithBlocks("Checkout", DocPageBodies.Image(null, "A wireframe", null)), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].attachmentId"));
        }
    }
}
