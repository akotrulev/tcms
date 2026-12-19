using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

/// <summary>
/// The <c>documentation</c> module end to end — the page tree, one page, and the writes that fill it. Ported from
/// <c>backend/src/test/java/com/tcms/documentation/DocPageEndpointTest.java</c>, one nested fixture per Java <c>@Nested</c> class.
/// </summary>
/// <remarks>
/// What the Java class caught: an edit that re-issues block ids (every link on the page cascades away, silently); a removal that takes
/// links with it; a path or slug derived from the title; a publish that writes a version; a created page with no v1; and coverage
/// served as zeros where nothing is known. Not in the Java class: <c>Anonymous</c>, the <c>401</c> of the seven page operations; and
/// <c>GatesInProcess</c>, which holds the one Java test that reached <c>DocReviewImpact</c> itself.
/// </remarks>
public static partial class DocPageEndpointTests
{
    public sealed class Space : DocPageFixture
    {
        [Test]
        public async Task Should_KeepExactlyOneSpace_When_TheProjectIsSeededAgain()
        {
            var seededOnce = await DocRows.SpaceCountAsync(World.Acme, World.Banking, Cancellation);
            await Seed.ProjectDefaultsAsync(World.Acme, World.Banking, Cancellation);
            await Seed.ProjectDefaultsAsync(World.Acme, World.Banking, Cancellation);

            await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("First"), Cancellation);

            var spaces = await DocRows.SpaceCountAsync(World.Acme, World.Banking, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(seededOnce, Is.EqualTo(1));
                Assert.That(spaces, Is.EqualTo(1), "a second space would put a project's pages in two containers with nothing choosing between them");
            });
        }

        [Test]
        public async Task Should_Answer201_When_AJustProvisionedProjectGetsItsFirstPage()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("First"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        }
    }

    public sealed class Gates : DocPageFixture
    {
        private static IEnumerable<TestCaseData> UnreachableProjects()
        {
            yield return new TestCaseData(new Func<DocPageWorld, Guid>(world => world.Locked)).SetArgDisplayNames("ungranted");
            yield return new TestCaseData(new Func<DocPageWorld, Guid>(world => world.UmbraBanking)).SetArgDisplayNames("another company's");
            yield return new TestCaseData(new Func<DocPageWorld, Guid>(_ => Ids.NewId())).SetArgDisplayNames("non-existent");
        }

        [Test]
        public async Task Should_Answer201WithThePageAndALocation_When_ATestLeadCreates()
        {
            var response = await Api.DocPages(Lead).CreateRawAsync(World.Banking, DocPageBodies.Page("Refund policy"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var page = ApiClient.Deserialize<DocPage>(response);
            Assert.Multiple(() =>
            {
                Assert.That(page.Title, Is.EqualTo("Refund policy"));
                Assert.That(ApiClient.Header(response, "Location"), Is.EqualTo($"/api/v1/projects/{World.Banking:D}/doc-pages/{page.Id:D}"));
            });
        }

        [Test]
        public async Task Should_Answer200_When_ATestEngineerRetitlesAPageTheyCreated()
        {
            var page = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Page("Engineer's"), Cancellation);

            var response = await Api.DocPages(Engineer).EditRawAsync(World.Banking, page.Id, DocPageBodies.Page("Retitled"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        }

        [Test]
        public async Task Should_Publish_When_TheCallerIsATestEngineer()
        {
            var page = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Page("Draft"), Cancellation);

            var response = await Api.DocPages(Engineer).SetStatusRawAsync(World.Banking, page.Id, "PUBLISHED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(await DocRows.StatusOfAsync(World.Acme, page.Id, Cancellation), Is.EqualTo("PUBLISHED"));
        }

        [Test]
        public async Task Should_Answer403AndStayDraft_When_AViewerPublishes()
        {
            var page = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Page("Draft"), Cancellation);

            var response = await Api.DocPages(Viewer).SetStatusRawAsync(World.Banking, page.Id, "PUBLISHED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(await DocRows.StatusOfAsync(World.Acme, page.Id, Cancellation), Is.EqualTo("DRAFT"));
        }

        [Test]
        public async Task Should_Answer200_When_TheEngineerEditsTheDraftAViewerMayNotPublish()
        {
            var page = await Api.DocPages(Engineer).CreateAsync(World.Banking, DocPageBodies.Page("Draft"), Cancellation);

            var response = await Api.DocPages(Engineer).EditRawAsync(World.Banking, page.Id, DocPageBodies.Page("Still writable"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"the refusal is the permission and not a broken route: {response.Content}");
        }

        [Test]
        public async Task Should_Publish_When_TheCallerIsATestLead()
        {
            var page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Ready"), Cancellation);

            var response = await Api.DocPages(Lead).SetStatusRawAsync(World.Banking, page.Id, "PUBLISHED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(await DocRows.StatusOfAsync(World.Acme, page.Id, Cancellation), Is.EqualTo("PUBLISHED"));
        }

        [Test]
        public async Task Should_ReadAndWriteNothing_When_TheCallerIsAViewer()
        {
            var page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Readable"), Cancellation);
            var viewers = Api.DocPages(Viewer);

            var tree = await viewers.TreeRawAsync(World.Banking, Cancellation);
            var read = await viewers.GetRawAsync(World.Banking, page.Id, Cancellation);
            var create = await viewers.CreateRawAsync(World.Banking, DocPageBodies.Page("Nope"), null, Cancellation);
            var edit = await viewers.EditRawAsync(World.Banking, page.Id, DocPageBodies.Page("Nope"), null, Cancellation);
            var publish = await viewers.SetStatusRawAsync(World.Banking, page.Id, "PUBLISHED", Cancellation);
            var delete = await viewers.DeleteRawAsync(World.Banking, page.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(tree.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the read gate every role passes — otherwise the 403s prove nothing");
                Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), read.Content);
                Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), create.Content);
                Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), edit.Content);
                Assert.That(publish.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), publish.Content);
                Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), delete.Content);
            });
        }

        [Test]
        public async Task Should_NameNoPermissionKey_When_AWriteIsRefused()
        {
            var response = await Api.DocPages(Viewer).CreateRawAsync(World.Banking, DocPageBodies.Page("Nope"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            var problem = ApiClient.Deserialize<Problem>(response);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Body(response), Does.Not.Contain("doc:edit"), "a key is not actionable by someone who cannot grant it to themselves");
                Assert.That(ApiClient.Body(response), Does.Not.Contain("doc:publish"));
                Assert.That(problem.Detail, Does.Contain("permission"));
            });
        }

        [Test]
        public async Task Should_Answer404OnEveryVerb_When_AMemberHoldsNoGrant()
        {
            var page = await Api.DocPages(Lead).CreateAsync(World.Banking, DocPageBodies.Page("Hidden"), Cancellation);
            var strangers = Api.DocPages(NoGrant);

            var tree = await strangers.TreeRawAsync(World.Banking, Cancellation);
            var read = await strangers.GetRawAsync(World.Banking, page.Id, Cancellation);
            var create = await strangers.CreateRawAsync(World.Banking, DocPageBodies.Page("Nope"), null, Cancellation);
            var edit = await strangers.EditRawAsync(World.Banking, page.Id, DocPageBodies.Page("Nope"), null, Cancellation);
            var publish = await strangers.SetStatusRawAsync(World.Banking, page.Id, "PUBLISHED", Cancellation);
            var delete = await strangers.DeleteRawAsync(World.Banking, page.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(tree.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would confirm the project id names something real");
                Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
                Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), create.Content);
                Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), edit.Content);
                Assert.That(publish.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), publish.Content);
                Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), delete.Content);
            });
        }

        [TestCaseSource(nameof(UnreachableProjects))]
        public async Task Should_Answer404WithNoBody_When_TheProjectCannotBeReached(Func<DocPageWorld, Guid> project)
        {
            var response = await Api.DocPages(Lead).TreeRawAsync(project(World), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(ApiClient.Body(response), Is.Empty);
        }
    }

    [Category("DotnetOnly")]
    public sealed class GatesInProcess : DotnetOnlyTest
    {
        [Test]
        public async Task Should_CountOnlyTheDraftPages_When_TheImpactSourceIsAsked()
        {
            var world = await new DocPageSeeder(Seed).SeedAsync(Cancellation);
            using var api = ApiClient.ForHost(App);
            var engineers = api.DocPages(await SessionTokenProvider.SignInAsync(world.Engineer, api, Cancellation));
            var leads = api.DocPages(await SessionTokenProvider.SignInAsync(world.Lead, api, Cancellation));
            await engineers.CreateAsync(world.Banking, DocPageBodies.Page("Still being written"), Cancellation);
            var published = await engineers.CreateAsync(world.Banking, DocPageBodies.Page("Ready"), Cancellation);
            await leads.SetStatusAsync(world.Banking, published.Id, "PUBLISHED", Cancellation);
            var archived = await engineers.CreateAsync(world.Banking, DocPageBodies.Page("Retired"), Cancellation);
            await leads.SetStatusAsync(world.Banking, archived.Id, "ARCHIVED", Cancellation);

            var drafts = await DocumentationBinding.DraftDocPagesAsync(App, world.Acme, world.Banking, Cancellation);
            var siblingDrafts = await DocumentationBinding.DraftDocPagesAsync(App, world.Acme, world.Locked, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(drafts, Is.EqualTo(1), "a retired page counted as a draft is work nobody intends to publish");
                Assert.That(siblingDrafts, Is.Zero, "a sibling project's drafts are not this project's work");
            });
        }
    }

    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        private const string Any = "11111111-1111-4111-8111-111111111111";

        [TestCase(Method.Get, "doc-pages")]
        [TestCase(Method.Post, "doc-pages")]
        [TestCase(Method.Get, "doc-pages/search?q=refund")]
        [TestCase(Method.Get, "doc-pages/" + Any)]
        [TestCase(Method.Patch, "doc-pages/" + Any)]
        [TestCase(Method.Delete, "doc-pages/" + Any)]
        [TestCase(Method.Put, "doc-pages/" + Any + "/status")]
        public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
        {
            var response = await Api.Operations(string.Empty).SendRawAsync(method, $"/api/v1/projects/{Any}/{path}", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
