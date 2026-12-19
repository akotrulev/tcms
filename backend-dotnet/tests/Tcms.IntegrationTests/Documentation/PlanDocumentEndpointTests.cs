using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

/// <summary>
/// A test plan's document, and the links a block can carry. Ported from
/// <c>backend/src/test/java/com/tcms/documentation/PlanDocumentEndpointTest.java</c>, one nested fixture per Java <c>@Nested</c> class.
/// </summary>
/// <remarks>
/// What the Java class caught: a non-partial unique index on the subject (a deleted document would hold the plan's slot for ever); a
/// subject check scoped to the company and not the project; the two <c>409</c>s answering as one; adoption implemented as a copy; a
/// link write that is not idempotent; a list bullet losing its depth; and the two traceability <c>409</c>s driven through the API.
/// Not in the Java class: <c>Anonymous</c>.
/// </remarks>
public static class PlanDocumentEndpointTests
{
    /// <summary>
    /// <see cref="DocPageSeeder"/>'s world with three plans, two suites and two cases; Engineer is granted on the sibling project too,
    /// so a refusal there is about the row and never about reachability.
    /// </summary>
    [Category("BothBackends")]
    public abstract class PlanDocumentFixture : BothBackendsTest
    {
        protected DocPageWorld World { get; private set; } = null!;

        protected PlanDocumentCatalogue Catalogue { get; private set; } = null!;

        protected string Engineer { get; private set; } = string.Empty;

        protected string Viewer { get; private set; } = string.Empty;

        protected PlanDocumentFlow Documents { get; private set; } = null!;

        [SetUp]
        public async Task SeedTheCatalogue()
        {
            var seeder = new DocPageSeeder(Seed);
            World = await seeder.SeedAsync(Cancellation);
            Catalogue = await seeder.PlanDocumentAsync(World, Cancellation);
            Engineer = await SessionTokenProvider.SignInAsync(World.Engineer, Api, Cancellation);
            Viewer = await SessionTokenProvider.SignInAsync(World.Viewer, Api, Cancellation);
            Documents = new PlanDocumentFlow(Api, Engineer, Cancellation);
        }
    }

    public sealed class Adoption : PlanDocumentFixture
    {
        [Test]
        public async Task Should_Answer404_When_ThePlanHasNoDocument()
        {
            var response = await Api.Plans(Engineer).DocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_AdoptThePageAsItIs_When_APlanLinksIt()
        {
            var written = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Specification(), Cancellation);

            var response = await Api.Plans(Engineer)
                .LinkDocumentRawAsync(World.Banking, Catalogue.Plan, DocPageBodies.PlanDocument(written.Id), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"200, not 201: nothing was created: {response.Content}");
            var page = ApiClient.Deserialize<DocPage>(response);
            var document = await Api.Plans(Engineer).DocumentAsync(World.Banking, Catalogue.Plan, Cancellation);
            var live = await DocRows.LivePagesForPlanAsync(World.Acme, Catalogue.Plan, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(page.SubjectType, Is.EqualTo(DocPageSummarySubjectType.TEST_PLAN));
                Assert.That(page.SubjectId, Is.EqualTo(Catalogue.Plan));
                Assert.That(page.Id, Is.EqualTo(written.Id), "a copy into a fresh page passes the two assertions above");
                Assert.That(page.Key, Is.EqualTo("DOC-1"));
                Assert.That(page.Title, Is.EqualTo("Release 24.1 — requirements"));
                Assert.That(page.CurrentVersionNo, Is.EqualTo(1));
                Assert.That(page.Blocks.Where(block => block.BlockType == DocBlockBlockType.List).Select(block => block.Level), Is.EqualTo(new int?[] { 1, 2, 3 }));
                Assert.That(document.Id, Is.EqualTo(written.Id));
                Assert.That(live, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_Answer409NamingTheDocumentAndWriteNothing_When_ASecondPageIsLinked()
        {
            await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var second = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Specification(), Cancellation);

            var response = await Api.Plans(Engineer)
                .LinkDocumentRawAsync(World.Banking, Catalogue.Plan, DocPageBodies.PlanDocument(second.Id), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var live = await DocRows.LivePagesForPlanAsync(World.Acme, Catalogue.Plan, Cancellation);
            var subject = await DocRows.SubjectOfAsync(World.Acme, second.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(new ServedJson(ApiClient.Body(response)).Text("detail"), Does.Contain("DOC-1"));
                Assert.That(live, Is.EqualTo(1));
                Assert.That(subject, Is.Null);
            });
        }

        [Test]
        public async Task Should_Answer409NamingThePlan_When_ThePageIsAnotherPlansDocument()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);

            var response = await Api.Plans(Engineer)
                .LinkDocumentRawAsync(World.Banking, Catalogue.OtherPlan, DocPageBodies.PlanDocument(page.Id), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var subject = await DocRows.SubjectOfAsync(World.Acme, page.Id, Cancellation);
            var other = await DocRows.LivePagesForPlanAsync(World.Acme, Catalogue.OtherPlan, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(new ServedJson(ApiClient.Body(response)).Text("detail"), Does.Contain("TP-1"), "the other plan's key: the two 409s say different things");
                Assert.That(subject, Is.EqualTo(Catalogue.Plan), "a refusal after reassigning the page passes the status assertion");
                Assert.That(other, Is.Zero);
            });
        }

        [Test]
        public async Task Should_MoveThePage_When_ItIsUnlinkedThenLinked()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);

            var unlink = await Api.Plans(Engineer).UnlinkDocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);
            var link = await Api.Plans(Engineer)
                .LinkDocumentRawAsync(World.Banking, Catalogue.OtherPlan, DocPageBodies.PlanDocument(page.Id), Cancellation);

            var subject = await DocRows.SubjectOfAsync(World.Acme, page.Id, Cancellation);
            var old = await Api.Plans(Engineer).DocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(unlink.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), unlink.Content);
                Assert.That(link.StatusCode, Is.EqualTo(HttpStatusCode.OK), link.Content);
                Assert.That(subject, Is.EqualTo(Catalogue.OtherPlan));
                Assert.That(old.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), old.Content);
            });
        }

        [Test]
        public async Task Should_KeepThePage_When_ItIsUnlinkedAndAnswer404TheSecondTime()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);

            var unlink = await Api.Plans(Engineer).UnlinkDocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);
            Assert.That(unlink.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), unlink.Content);
            var read = await Api.DocPages(Engineer).GetAsync(World.Banking, page.Id, Cancellation);
            var again = await Api.Plans(Engineer).UnlinkDocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(read.Blocks, Has.Count.EqualTo(4));
                Assert.That(read.SubjectType, Is.Null);
                Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 204 would tell a caller pointed at the wrong plan that it worked");
            });
        }

        [Test]
        public async Task Should_ReleaseTheSlot_When_TheDocumentPageIsDeleted()
        {
            var first = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var delete = await Api.DocPages(Engineer).DeleteRawAsync(World.Banking, first.Id, Cancellation);
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), delete.Content);

            var second = await Documents.StartAsync(World.Banking, Catalogue.Plan);

            Assert.That(second.Id, Is.Not.EqualTo(first.Id), "the unique index is partial for this");
        }

        [Test]
        public async Task Should_Answer404_When_ThePlanIsASiblingProjects()
        {
            var page = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Specification(), Cancellation);

            var response = await Api.Plans(Engineer)
                .LinkDocumentRawAsync(World.Banking, Catalogue.SiblingPlan, DocPageBodies.PlanDocument(page.Id), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            var live = await DocRows.LivePagesForPlanAsync(World.Acme, Catalogue.SiblingPlan, Cancellation);
            var subject = await DocRows.SubjectOfAsync(World.Acme, page.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(live, Is.Zero, "row-level security scopes to the company, not the project");
                Assert.That(subject, Is.Null);
            });
        }

        [Test]
        public async Task Should_Answer404_When_ThePageIsASiblingProjects()
        {
            var foreign = await Api.DocPages(Engineer).CreateAsync(World.Locked, DocPageBodies.Specification(), Cancellation);

            var response = await Api.Plans(Engineer)
                .LinkDocumentRawAsync(World.Banking, Catalogue.Plan, DocPageBodies.PlanDocument(foreign.Id), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"never a 409 or a 400: {response.Content}");
            Assert.That(await DocRows.SubjectOfAsync(World.Acme, foreign.Id, Cancellation), Is.Null);
        }

        [Test]
        public async Task Should_Answer400_When_TheBodyNamesNoPage()
        {
            var response = await Api.Plans(Engineer).LinkDocumentRawAsync(World.Banking, Catalogue.Plan, new CaseBody(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("pageId"));
        }

        [Test]
        public async Task Should_LetAViewerReadAndNotWrite_When_TheyAskForTheDocument()
        {
            var page = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Specification(), Cancellation);
            var link = await Api.Plans(Viewer)
                .LinkDocumentRawAsync(World.Banking, Catalogue.Plan, DocPageBodies.PlanDocument(page.Id), Cancellation);
            await Documents.StartAsync(World.Banking, Catalogue.Plan);

            var read = await Api.Plans(Viewer).DocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);
            var unlink = await Api.Plans(Viewer).UnlinkDocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(link.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), link.Content);
                Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"a read gated on doc:edit passes the refusals on its own: {read.Content}");
                Assert.That(unlink.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), unlink.Content);
            });
        }

        [Test]
        public async Task Should_AuditBothWritesNamingThePlan_When_APageIsLinkedAndUnlinked()
        {
            await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var unlink = await Api.Plans(Engineer).UnlinkDocumentRawAsync(World.Banking, Catalogue.Plan, Cancellation);
            Assert.That(unlink.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), unlink.Content);

            var linked = await DocRows.AuditChangesAsync(World.Acme, "doc_page.subject_linked", Cancellation);
            var unlinked = await DocRows.AuditChangesAsync(World.Acme, "doc_page.subject_unlinked", Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(linked, Does.Contain($"{Catalogue.Plan:D}"));
                Assert.That(unlinked, Does.Contain($"{Catalogue.Plan:D}"));
            });
        }

        [Test]
        public async Task Should_ReadAsAnOrdinaryPage_When_ItIsAPlansDocument()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);

            var read = await Api.DocPages(Engineer).GetAsync(World.Banking, page.Id, Cancellation);

            Assert.That(read.SubjectId, Is.EqualTo(Catalogue.Plan), "one page, two routes");
        }
    }

    public sealed class Links : PlanDocumentFixture
    {
        [Test]
        public async Task Should_ServeTheCaseOnTheBlock_When_ItIsLinked()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var bullet = page.Blocks[1].Id;

            await Api.DocPages(Engineer).LinkAsync(World.Banking, page.Id, bullet, Catalogue.Case, Cancellation);

            var reread = await Api.Plans(Engineer).DocumentAsync(World.Banking, Catalogue.Plan, Cancellation);
            Assert.That(reread.Blocks[1].Links, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(reread.Blocks[1].Links[0].SourceKey, Is.EqualTo("DCOLB-C1"));
                Assert.That(reread.Blocks[1].Links[0].SourceTitle, Is.EqualTo("Sign in with a valid password"));
                Assert.That(reread.Blocks[1].Links[0].Relationship, Is.EqualTo(BlockLinkRelationship.VERIFIES));
            });
        }

        [Test]
        public async Task Should_Answer200AndWriteNothing_When_ACaseIsLinkedTwice()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var bullet = page.Blocks[1].Id;
            await Api.DocPages(Engineer).LinkAsync(World.Banking, page.Id, bullet, Catalogue.Case, Cancellation);

            var again = await Api.DocPages(Engineer)
                .LinkRawAsync(World.Banking, page.Id, bullet, DocPageBodies.CaseLink(Catalogue.Case), Cancellation);

            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.OK), again.Content);
            Assert.That(await DocRows.LinkCountAsync(World.Acme, bullet, Cancellation), Is.EqualTo(1), "no unique constraint is behind this");
        }

        [Test]
        public async Task Should_Answer404AndWriteNothing_When_TheCaseIsASiblingProjects()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var bullet = page.Blocks[1].Id;

            var response = await Api.DocPages(Engineer)
                .LinkRawAsync(World.Banking, page.Id, bullet, DocPageBodies.CaseLink(Catalogue.SiblingCase), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.LinkCountAsync(World.Acme, bullet, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_RemoveTheRowAndAnswer404TheSecondTime_When_ALinkIsRemoved()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var bullet = page.Blocks[1].Id;
            var link = await Api.DocPages(Engineer).LinkAsync(World.Banking, page.Id, bullet, Catalogue.Case, Cancellation);

            var first = await Api.DocPages(Engineer).UnlinkRawAsync(World.Banking, page.Id, link.Id, Cancellation);
            var left = await DocRows.LinkCountAsync(World.Acme, bullet, Cancellation);
            var second = await Api.DocPages(Engineer).UnlinkRawAsync(World.Banking, page.Id, link.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
                Assert.That(left, Is.Zero);
                Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the caller named a row and it is not there");
            });
        }

        [Test]
        public async Task Should_Answer403_When_AViewerLinks()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);

            var response = await Api.DocPages(Viewer)
                .LinkRawAsync(World.Banking, page.Id, page.Blocks[1].Id, DocPageBodies.CaseLink(Catalogue.Case), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        }

        [Test]
        public async Task Should_CorrectTheClaimInPlace_When_ALinkIsRelabelled()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var bullet = page.Blocks[1].Id;
            var link = await Api.DocPages(Engineer).LinkAsync(World.Banking, page.Id, bullet, Catalogue.Case, Cancellation);

            var response = await Api.DocPages(Engineer).RelabelRawAsync(World.Banking, page.Id, link.Id, "REFERENCES", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var corrected = ApiClient.Deserialize<BlockLink>(response);
            var rows = await DocRows.LinkCountAsync(World.Acme, bullet, Cancellation);
            var reread = await Api.Plans(Engineer).DocumentAsync(World.Banking, Catalogue.Plan, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(corrected.Id, Is.EqualTo(link.Id), "the same row, or created_by is rewritten to whoever noticed");
                Assert.That(corrected.Relationship, Is.EqualTo(BlockLinkRelationship.REFERENCES));
                Assert.That(rows, Is.EqualTo(1));
                Assert.That(reread.Blocks[1].Links.Select(served => served.Relationship), Is.EqualTo(new[] { BlockLinkRelationship.REFERENCES }));
            });
        }

        [Test]
        public async Task Should_RefuseAViewerAndAnUnknownWord_When_ALinkIsRelabelled()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            var link = await Api.DocPages(Engineer).LinkAsync(World.Banking, page.Id, page.Blocks[1].Id, Catalogue.Case, Cancellation);

            var viewer = await Api.DocPages(Viewer).RelabelRawAsync(World.Banking, page.Id, link.Id, "REFERENCES", Cancellation);
            var unknown = await Api.DocPages(Engineer).RelabelRawAsync(World.Banking, page.Id, link.Id, "SORT_OF", Cancellation);

            var reread = await Api.Plans(Engineer).DocumentAsync(World.Banking, Catalogue.Plan, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(viewer.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), viewer.Content);
                Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), unknown.Content);
                Assert.That(reread.Blocks[1].Links.Select(served => served.Relationship), Is.EqualTo(new[] { BlockLinkRelationship.VERIFIES }));
            });
        }
    }

    public sealed class Traceability : PlanDocumentFixture
    {
        [Test]
        public async Task Should_Answer409AndNotRetitle_When_AnEditRemovesTheLinkedBullet()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            await Api.DocPages(Engineer).LinkAsync(World.Banking, page.Id, page.Blocks[1].Id, Catalogue.Case, Cancellation);
            var others = DocPageBodies.WithBlocks(
                "Renamed",
                DocPageBodies.Heading(page.Blocks[0].Id, 1, page.Blocks[0].Text),
                DocPageBodies.Bullet(page.Blocks[2].Id, 2, page.Blocks[2].Text),
                DocPageBodies.Bullet(page.Blocks[3].Id, 3, page.Blocks[3].Text));

            var response = await Api.DocPages(Engineer).EditRawAsync(World.Banking, page.Id, others, null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var reread = await Api.Plans(Engineer).DocumentAsync(World.Banking, Catalogue.Plan, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("1 link points"));
                Assert.That(reread.Title, Is.EqualTo("Release 24.1 — requirements"), "the refusal happens before any write");
            });
        }

        [Test]
        public async Task Should_Answer409_When_APageACaseLinksToIsDeleted()
        {
            var page = await Documents.StartAsync(World.Banking, Catalogue.Plan);
            await Api.DocPages(Engineer).LinkAsync(World.Banking, page.Id, page.Blocks[1].Id, Catalogue.Case, Cancellation);

            var response = await Api.DocPages(Engineer).DeleteRawAsync(World.Banking, page.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("archive the page"));
        }
    }

    public sealed class Depth : PlanDocumentFixture
    {
        [Test]
        public async Task Should_KeepTheDepth_When_ABulletIsCreatedAtThree()
        {
            var created = await Api.DocPages(Engineer).CreateAsync(
                World.Banking, DocPageBodies.WithBlocks("Outline", DocPageBodies.Bullet(null, 3, "Deep")), Cancellation);

            var read = await Api.DocPages(Engineer).GetAsync(World.Banking, created.Id, Cancellation);

            Assert.That(read.Blocks[0].Level, Is.EqualTo(3));
        }

        [Test]
        public async Task Should_Answer201_When_ABulletHasNoDepth()
        {
            var response = await Api.DocPages(Engineer).CreateRawAsync(
                World.Banking, DocPageBodies.WithBlocks("Outline", DocPageBodies.Block(null, "list", "Flat")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        }

        [Test]
        public async Task Should_Answer400NamingBothTypes_When_AParagraphHasADepth()
        {
            var response = await Api.DocPages(Engineer).CreateRawAsync(
                World.Banking, DocPageBodies.WithBlocks("Outline", DocPageBodies.Paragraph(null, "No").With("level", 2)), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "blocks[0].level"), Is.EqualTo(new[] { "Only a heading or a list bullet has a depth." }));
        }

        [Test]
        public async Task Should_Answer400_When_ABulletsDepthIsOutOfRange()
        {
            var response = await Api.DocPages(Engineer).CreateRawAsync(
                World.Banking, DocPageBodies.WithBlocks("Outline", DocPageBodies.Bullet(null, 40, "Way out")), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "blocks[0].level"), Is.EqualTo(new[] { "Indent depth is between 1 and 6." }));
        }
    }

    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        private const string Any = "11111111-1111-4111-8111-111111111111";

        [TestCase(Method.Get, "plans/" + Any + "/document")]
        [TestCase(Method.Put, "plans/" + Any + "/document")]
        [TestCase(Method.Delete, "plans/" + Any + "/document")]
        [TestCase(Method.Post, "doc-pages/" + Any + "/blocks/" + Any + "/links")]
        [TestCase(Method.Patch, "doc-pages/" + Any + "/links/" + Any)]
        [TestCase(Method.Delete, "doc-pages/" + Any + "/links/" + Any)]
        public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
        {
            var response = await Api.Operations(string.Empty).SendRawAsync(method, $"/api/v1/projects/{Any}/{path}", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
