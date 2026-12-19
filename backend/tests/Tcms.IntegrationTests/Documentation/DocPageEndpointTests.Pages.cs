using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class DocPageEndpointTests
{
    /// <summary>Keys, paths and versions.</summary>
    public sealed class Identity : DocPageFixture
    {
        [Test]
        public async Task Should_AllocateDoc1ThenDoc2_When_TwoPagesAreCreated()
        {
            var first = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("One"), Cancellation);

            var second = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Two"), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(first.Key, Is.EqualTo("DOC-1"));
                Assert.That(second.Key, Is.EqualTo("DOC-2"));
            });
        }

        [Test]
        public async Task Should_BurnNoKey_When_APayloadIsRefused()
        {
            var refused = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page(string.Empty), null, Cancellation);
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("title"));

            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("First real"), Cancellation);

            Assert.That(created.Key, Is.EqualTo("DOC-1"), "the counter only moves forward, so a burned number is a permanent hole");
        }

        [Test]
        public async Task Should_KeepThePathAndSlug_When_ThePageIsRetitled()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Original title"), Cancellation);
            var before = await DocRows.PathOfAsync(World.Acme, created.Id, Cancellation);

            await Api.DocPages(Lead).EditAsync(World.Banking, created.Id, DocPageBodies.Page("Completely different"), Cancellation);

            var after = await DocRows.PathOfAsync(World.Acme, created.Id, Cancellation);
            var read = await Api.DocPages(Lead).GetAsync(World.Banking, created.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(before, Is.EqualTo("d1"));
                Assert.That(created.Slug, Is.EqualTo("original-title-1"));
                Assert.That(after, Is.EqualTo("d1"), "a title-derived path breaks subtree matching on the first rename");
                Assert.That(read.Slug, Is.EqualTo("original-title-1"));
            });
        }

        [Test]
        public async Task Should_NestThePath_When_APageHasAParent()
        {
            var parent = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Parent"), Cancellation);

            var child = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.ChildPage("Child", parent.Id), Cancellation);

            Assert.That(await DocRows.PathOfAsync(World.Acme, child.Id, Cancellation), Is.EqualTo("d1.d2"));
        }

        [Test]
        public async Task Should_Answer400OnParentId_When_TheParentIsNotInThisProject()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.ChildPage("Orphan", Ids.NewId()), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("parentId"), "accepted, the page is created and immediately invisible");
        }

        [Test]
        public async Task Should_WriteVersion1_When_APageIsCreated()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Body")), Cancellation);

            var versions = await DocRows.VersionNumbersAsync(World.Acme, created.Id, Cancellation);
            var read = await Api.DocPages(Lead).GetAsync(World.Banking, created.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(versions, Is.EqualTo(new[] { 1 }));
                Assert.That(read.CurrentVersionNo, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_WriteNoVersion_When_ASaveChangesNothing()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Body")), Cancellation);

            await Api.DocPages(Lead).EditAsync(
                World.Banking, created.Id, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(created.Blocks[0].Id, "Body")), Cancellation);

            Assert.That(await DocRows.VersionNumbersAsync(World.Acme, created.Id, Cancellation), Is.EqualTo(new[] { 1 }));
        }

        [Test]
        public async Task Should_WriteAVersion_When_OnlyTheTitleChanges()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Before"), Cancellation);

            await Api.DocPages(Lead).EditAsync(World.Banking, created.Id, DocPageBodies.Page("After"), Cancellation);

            var versions = await DocRows.VersionNumbersAsync(World.Acme, created.Id, Cancellation);
            var read = await Api.DocPages(Lead).GetAsync(World.Banking, created.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(versions, Is.EqualTo(new[] { 1, 2 }), "a page version is the page, and its title is the first line a reader sees");
                Assert.That(read.CurrentVersionNo, Is.EqualTo(2));
            });
        }

        [Test]
        public async Task Should_WriteNoVersionAndAuditTheMove_When_APageIsPublished()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Doc"), Cancellation);

            await Api.DocPages(Lead).SetStatusAsync(World.Banking, created.Id, "PUBLISHED", Cancellation);
            await Api.DocPages(Lead).SetStatusAsync(World.Banking, created.Id, "DRAFT", Cancellation);

            var versions = await DocRows.VersionNumbersAsync(World.Acme, created.Id, Cancellation);
            var actions = await CaseWrites.AuditActionsAsync(World.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(versions, Is.EqualTo(new[] { 1 }), "nobody authored anything");
                Assert.That(actions, Does.Contain("doc_page.status_changed"));
            });
        }

        [Test]
        public async Task Should_Answer200AndAuditNothing_When_TheStatusIsAlreadySet()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Doc"), Cancellation);

            var response = await Api.DocPages(Lead).SetStatusRawAsync(World.Banking, created.Id, "DRAFT", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(await CaseWrites.AuditActionsAsync(World.Acme, Cancellation), Does.Not.Contain("doc_page.status_changed"));
        }
    }

    /// <summary>What is refused, and what is left alone.</summary>
    public sealed class Payload : DocPageFixture
    {
        private static IEnumerable<TestCaseData> WrongLevels()
        {
            yield return new TestCaseData(DocPageBodies.Block(null, "heading", "No depth")).SetArgDisplayNames("a heading with no depth");
            yield return new TestCaseData(DocPageBodies.Paragraph(null, "Not a heading").With("level", 2)).SetArgDisplayNames("a paragraph with one");
        }

        [Test]
        public async Task Should_LeaveTheBlocks_When_AnEditOmitsThem()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Body")), Cancellation);

            await Api.DocPages(Lead).EditAsync(World.Banking, created.Id, DocPageBodies.Page("Retitled"), Cancellation);

            var stored = await DocRows.BlockIdsAsync(World.Acme, created.Id, Cancellation);
            Assert.That(stored, Is.EqualTo(new[] { created.Blocks[0].Id }), "collapsed with [], forgetting a field empties somebody's specification with a 200");
        }

        [Test]
        public async Task Should_EmptyThePage_When_AnEditSendsNoBlocksInTheArray()
        {
            var created = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Body")), Cancellation);

            await Api.DocPages(Lead).EditAsync(World.Banking, created.Id, DocPageBodies.WithBlocks("Doc"), Cancellation);

            Assert.That(await DocRows.BlockIdsAsync(World.Acme, created.Id, Cancellation), Is.Empty);
        }

        [TestCaseSource(nameof(WrongLevels))]
        public async Task Should_Answer400_When_TheDepthDoesNotFitTheType(CaseBody block)
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.WithBlocks("Doc", block), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].level"));
        }

        [Test]
        public async Task Should_Answer400NamingTheTypes_When_TheBlockTypeIsUnknown()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Block(null, "hedaing", "Typo")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("blocks[0].blockType"), "a field error, not a parse failure");
                Assert.That(ApiClient.FieldErrors(response, "blocks[0].blockType"), Has.Some.Contains("heading"));
            });
        }

        [Test]
        public async Task Should_Answer409AndWriteNothing_When_IfMatchIsStale()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Original"), Cancellation);

            var response = await Api.DocPages(Lead).EditRawAsync(World.Banking, created.Id, DocPageBodies.Page("Racing"), "99", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That((await Api.DocPages(Lead).GetAsync(World.Banking, created.Id, Cancellation)).Title, Is.EqualTo("Original"));
        }

        [Test]
        public async Task Should_Answer400_When_IfMatchIsNotANumber()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Doc"), Cancellation);

            var response = await Api.DocPages(Lead).EditRawAsync(World.Banking, created.Id, DocPageBodies.Page("Doc"), "not-a-number", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"a 409 would loop a client that cannot succeed: {response.Content}");
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("If-Match"));
        }

        [Test]
        public async Task Should_Save_When_IfMatchIsTheCurrentLockVersion()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Doc"), Cancellation);

            var response = await Api.DocPages(Lead).EditRawAsync(
                World.Banking, created.Id, DocPageBodies.Page("Saved"), $"{created.LockVersion}", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        }
    }

    /// <summary>The tree, the page, and the field that is deliberately absent.</summary>
    public sealed class Reads : DocPageFixture
    {
        [Test]
        public async Task Should_ServeAnEmptyTree_When_TheProjectIsFresh()
        {
            var tree = await Api.DocPages(Lead).TreeAsync(World.Banking, Cancellation);

            Assert.That(tree, Is.Empty, "nothing seeds a first page");
        }

        [Test]
        public async Task Should_ListParentsBeforeChildren_When_TheTreeIsRead()
        {
            var parent = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Parent"), Cancellation);
            var child = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.ChildPage("Child", parent.Id), Cancellation);

            var tree = await Api.DocPages(Lead).TreeAsync(World.Banking, Cancellation);

            Assert.That(tree.Select(node => node.Id), Is.EqualTo(new[] { parent.Id, child.Id }));
        }

        [Test]
        public async Task Should_KeepAnArchivedPageAndNotADeletedOne_When_TheTreeIsRead()
        {
            var archived = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Archived"), Cancellation);
            var deleted = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Deleted"), Cancellation);
            await Api.DocPages(Lead).SetStatusAsync(World.Banking, archived.Id, "ARCHIVED", Cancellation);
            var delete = await Api.DocPages(Lead).DeleteRawAsync(World.Banking, deleted.Id, Cancellation);
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), delete.Content);

            var tree = await Api.DocPages(Lead).TreeAsync(World.Banking, Cancellation);
            var read = await Api.DocPages(Lead).GetRawAsync(World.Banking, deleted.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(tree.Select(node => node.Id), Is.EqualTo(new[] { archived.Id }), "hidden, an archived page could never be un-archived");
                Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
            });
        }

        [Test]
        public async Task Should_ServeCoverageAsNullAndNotAbsent_When_ABlockIsUnverified()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(
                World.Banking, DocPageBodies.WithBlocks("Doc", DocPageBodies.Paragraph(null, "Refunds.")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var served = new ServedJson(ApiClient.Body(response));
            Assert.Multiple(() =>
            {
                Assert.That(served.NamesOfElementAt("blocks", 0), Does.Contain("coverage"));
                Assert.That(served.NullNamesOfElementAt("blocks", 0), Does.Contain("coverage"), "a zeroed marker renders as Not tested");
            });
        }

        [Test]
        public async Task Should_Answer404_When_APageIsDeletedTwice()
        {
            var created = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Doc"), Cancellation);

            var first = await Api.DocPages(Lead).DeleteRawAsync(World.Banking, created.Id, Cancellation);
            var second = await Api.DocPages(Lead).DeleteRawAsync(World.Banking, created.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
                Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), second.Content);
            });
        }

        [Test]
        public async Task Should_Answer409_When_APageWithChildrenIsDeleted()
        {
            var parent = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Parent"), Cancellation);
            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.ChildPage("Child", parent.Id), Cancellation);

            var response = await Api.DocPages(Lead).DeleteRawAsync(World.Banking, parent.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var deletedAt = await DocRows.DeletedAtOfAsync(World.Acme, parent.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("child page"));
                Assert.That(deletedAt, Is.Null);
            });
        }
    }

    /// <summary>Full-text search over titles and block text.</summary>
    public sealed class Searching : DocPageFixture
    {
        [Test]
        public async Task Should_FindThePage_When_TheWordIsOnlyInABlocksBody()
        {
            var prose = await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Payments", DocPageBodies.Paragraph(null, "A customer may request a refund within thirty days of capture.")),
                Cancellation);
            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Something else"), Cancellation);

            var hits = await Api.DocPages(Lead).SearchAsync(World.Banking, "refund", Cancellation);

            Assert.That(hits.Select(hit => hit.Id), Is.EqualTo(new[] { prose.Id }));
        }

        [Test]
        public async Task Should_MatchByStemAndNotByPrefix_When_Searching()
        {
            var page = await Api.DocPages(Lead).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Policy", DocPageBodies.Paragraph(null, "We issue refunds on request.")), Cancellation);

            var stem = await Api.DocPages(Lead).SearchAsync(World.Banking, "refund", Cancellation);
            var inflected = await Api.DocPages(Lead).SearchAsync(World.Banking, "refunded", Cancellation);
            var prefix = await Api.DocPages(Lead).SearchAsync(World.Banking, "refun", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(stem.Select(hit => hit.Id), Is.EqualTo(new[] { page.Id }));
                Assert.That(inflected.Select(hit => hit.Id), Is.EqualTo(new[] { page.Id }));
                Assert.That(prefix, Is.Empty);
            });
        }

        [Test]
        public async Task Should_RankATitleMatchFirst_When_AnotherMatchesOnlyInTheBody()
        {
            var buried = await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks("Glossary", DocPageBodies.Paragraph(null, "Chargeback is not the same as a refund.")),
                Cancellation);
            var titled = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);

            var hits = await Api.DocPages(Lead).SearchAsync(World.Banking, "refund", Cancellation);

            Assert.That(hits.Select(hit => hit.Id), Is.EqualTo(new[] { titled.Id, buried.Id }));
        }

        [Test]
        public async Task Should_ServeTheMatchingFragment_When_ThereIsABodyAndNullWhenThereIsNone()
        {
            await Api.DocPages(Lead).CreateAsync(
                World.Banking,
                DocPageBodies.WithBlocks(
                    "Payments",
                    DocPageBodies.Paragraph(
                        null, "Unrelated opening sentence about invoicing and nothing else at all. A customer may request a refund within thirty days.")),
                Cancellation);
            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);

            var hits = await Api.DocPages(Lead).SearchAsync(World.Banking, "refund", Cancellation);

            Assert.That(hits, Has.Count.EqualTo(2));
            Assert.Multiple(() =>
            {
                Assert.That(hits[0].Snippet, Is.Null, "a page with no blocks has no body to quote");
                Assert.That(hits[1].Snippet, Does.Contain("refund"));
            });
        }

        [Test]
        public async Task Should_FindArchivedAndNotDeletedPages_When_Searching()
        {
            var archived = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);
            var deleted = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund appendix"), Cancellation);
            await Api.DocPages(Lead).SetStatusAsync(World.Banking, archived.Id, "ARCHIVED", Cancellation);
            var delete = await Api.DocPages(Lead).DeleteRawAsync(World.Banking, deleted.Id, Cancellation);
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), delete.Content);

            var hits = await Api.DocPages(Lead).SearchAsync(World.Banking, "refund", Cancellation);

            Assert.That(hits.Select(hit => hit.Id), Is.EqualTo(new[] { archived.Id }));
        }

        [Test]
        public async Task Should_AnswerAnEmptyList_When_ThereIsNothingToLookFor()
        {
            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);

            var blank = await Api.DocPages(Lead).SearchAsync(World.Banking, string.Empty, Cancellation);
            var stopWords = await Api.DocPages(Lead).SearchAsync(World.Banking, "the of and", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(blank, Is.Empty);
                Assert.That(stopWords, Is.Empty);
            });
        }

        [Test]
        public async Task Should_LeaveOutASiblingProjectsPage_When_Searching()
        {
            await Seed.ProjectGrantAsync(World.Acme, RoleIds.TestLead, World.Lead.UserId, World.Locked, Cancellation);
            var mine = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);
            await Api.DocPages(Lead).CreateAsync(World.Locked, DocPageBodies.Page("Refund policy"), Cancellation);

            var hits = await Api.DocPages(Lead).SearchAsync(World.Banking, "refund", Cancellation);

            Assert.That(hits.Select(hit => hit.Id), Is.EqualTo(new[] { mine.Id }));
        }

        [Test]
        public async Task Should_StayInsideTheCompany_When_TwoCompaniesHoldTheSameTitle()
        {
            var acme = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);
            var umbra = await Api.DocPages(Outsider).CreateAsync(World.UmbraBanking, DocPageBodies.Page("Refund policy"), Cancellation);

            var acmeHits = await Api.DocPages(Lead).SearchAsync(World.Banking, "refund", Cancellation);
            var umbraHits = await Api.DocPages(Outsider).SearchAsync(World.UmbraBanking, "refund", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(acmeHits.Select(hit => hit.Id), Is.EqualTo(new[] { acme.Id }), "a native query is outside the company filter");
                Assert.That(umbraHits.Select(hit => hit.Id), Is.EqualTo(new[] { umbra.Id }));
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheSearcherHoldsNoGrant()
        {
            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);

            var noGrant = await Api.DocPages(NoGrant).SearchRawAsync(World.Banking, "refund", Cancellation);
            var outsider = await Api.DocPages(Outsider).SearchRawAsync(World.Banking, "refund", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(noGrant.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), noGrant.Content);
                Assert.That(outsider.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), outsider.Content);
            });
        }

        [Test]
        public async Task Should_FindThePage_When_TheSearcherIsAViewer()
        {
            var visible = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Refund policy"), Cancellation);

            var hits = await Api.DocPages(Viewer).SearchAsync(World.Banking, "refund", Cancellation);

            Assert.That(hits.Select(hit => hit.Id), Is.EqualTo(new[] { visible.Id }), "the gate is the project read gate, not doc:read");
        }
    }
}
