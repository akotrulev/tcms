using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// Issue documentation links: documentation writes them, the tracker mirrors them. Ports the Java <c>tracker.IssueDocLinkTest</c>
/// (plan 030 Q1): <see cref="Endpoints"/> holds what HTTP alone shows and runs on both backends;
/// <see cref="Projection"/> refreshes the mirror through <c>IDocLinkProjection</c>, which only the .NET host has; <see cref="Anonymous"/> is the one case added.
/// </summary>
public static class IssueDocLinkTests
{
    /// <summary>Over 200 characters, so the excerpt has something to cut.</summary>
    private const string LongStatement =
        "A payment made with a card that expired between authorisation and capture is declined, "
        + "and the customer is told which card it was and that it has expired, rather "
        + "than being shown a generic failure they cannot act on from the checkout page.";

    /// <summary>The linking write and its refusal.</summary>
    [TestFixture]
    [Category("BothBackends")]
    public sealed class Endpoints : BothBackendsTest
    {
        private Guid company;
        private Guid project;
        private Guid sibling;
        private string lead = string.Empty;
        private string epic = string.Empty;
        private Guid epicId;

        [SetUp]
        public async Task SeedTheProjects()
        {
            company = await Seed.TrackerCompanyAsync(Cancellation);
            project = await Seed.TrackerProjectAsync(company, "DLNK", "Doc Link Project", Cancellation);
            sibling = await Seed.TrackerProjectAsync(company, "DLNS", "Sibling Project", Cancellation);
            var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.TestLead, [project, sibling], Cancellation);
            lead = await IssuedSessionAsync(leadId, company);
            var epicType = await TrackerRows.TypeIdAsync(company, project, "Epic", Cancellation);
            epic = (await Api.Issues(lead).CreateAsync(IssueBodies.New(project, epicType, "Checkout hardening"), Cancellation)).Key;
            epicId = await TrackerRows.IssueIdAsync(company, epic, Cancellation);
        }

        [Test]
        public async Task Should_WriteAnIssueSourcedDocLink_When_AnEpicIsLinkedToABlock()
        {
            var page = await Api.DocPages(lead).CreateAsync(project, "Expired cards", [LongStatement], Cancellation);

            var response = await Api.DocPages(lead).LinkRawAsync(
                project, page.Id, page.Blocks[0].Id, new CaseBody().With("sourceType", "ISSUE").With("sourceId", epicId), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var sourceTypes = await TrackerRows.DocLinkSourceTypesAsync(company, Cancellation);
            Assert.That(sourceTypes, Is.EqualTo(new[] { "ISSUE" }));
        }

        [Test]
        public async Task Should_RefuseRatherThanMirror_When_TheBlockIsOnASiblingProjectsPage()
        {
            var elsewhere = await Api.DocPages(lead).CreateAsync(sibling, "Somebody else's spec", [LongStatement], Cancellation);

            var response = await Api.DocPages(lead).LinkRawAsync(
                project, elsewhere.Id, elsewhere.Blocks[0].Id, new CaseBody().With("sourceType", "ISSUE").With("sourceId", epicId),
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            var links = await Api.Issues(lead).DocLinksAsync(epic, Cancellation);
            Assert.That(links, Is.Empty);
        }
    }

    /// <summary>A fixture of its own, so the case does not wait on the other fixtures' seeding.</summary>
    [TestFixture]
    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        [Test]
        public async Task Should_Answer401_When_TheCallerIsAnonymous()
        {
            var response = await Api.Operations(string.Empty).SendRawAsync(Method.Get, "/api/v1/issues/DLNK-1/doc-links", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    /// <summary>
    /// The mirror. The shared host's clock is frozen and its worker does not run these events for the test, so each test refreshes
    /// for itself (plan 029 D17).
    /// </summary>
    [TestFixture]
    [Category("DotnetOnly")]
    public sealed class Projection : DotnetOnlyTest
    {
        private Guid company;
        private Guid project;
        private ApiClient api = null!;
        private string lead = string.Empty;
        private string epic = string.Empty;
        private DocPage page = null!;

        [SetUp]
        public async Task SeedALinkedEpic()
        {
            company = await Seed.TrackerCompanyAsync(Cancellation);
            project = await Seed.TrackerProjectAsync(company, "DLNK", "Doc Link Project", Cancellation);
            var leadId = await Seed.TrackerMemberAsync(company, "Leonora Lead", RoleIds.TestLead, [project], Cancellation);
            lead = await HostSession.ForAsync(Postgres.OwnerConnectionString, leadId, company, Cancellation);
            api = ApiClient.ForHost(App);
            var rows = new TrackerProbe(Postgres.OwnerConnectionString);
            var epicType = await rows.TypeIdAsync(company, project, "Epic", Cancellation);
            epic = (await api.Issues(lead).CreateAsync(IssueBodies.New(project, epicType, "Checkout hardening"), Cancellation)).Key;
            var epicId = await rows.IssueIdAsync(company, epic, Cancellation);
            page = await api.DocPages(lead).CreateAsync(project, "Expired cards", [LongStatement], Cancellation);
            var linked = await api.DocPages(lead).LinkRawAsync(
                project, page.Id, page.Blocks[0].Id, new CaseBody().With("sourceType", "ISSUE").With("sourceId", epicId), Cancellation);
            Assert.That(linked.StatusCode, Is.EqualTo(HttpStatusCode.Created), linked.Content);
        }

        [TearDown]
        public void DisposeTheClient() => api.Dispose();

        private TrackerProjections Projections => new(App);

        [Test]
        public async Task Should_MirrorTheLinkedBlock_When_TheMirrorIsRefreshed()
        {
            await Projections.RefreshDocLinksAsync(company, Cancellation);

            var links = await api.Issues(lead).DocLinksAsync(epic, Cancellation);

            Assert.That(
                links.Select(link => (link.TargetKind, link.Relationship, link.PageTitle, link.BlockId)),
                Is.EqualTo(new[]
                {
                    (IssueDocLinkTargetKind.DOC_BLOCK, IssueDocLinkRelationship.VERIFIES, (string?)"Expired cards", (Guid?)page.Blocks[0].Id),
                }));
        }

        [Test]
        public async Task Should_CutTheExcerptWithAnEllipsis_When_TheStatementIsLong()
        {
            await Projections.RefreshDocLinksAsync(company, Cancellation);

            var excerpt = (await api.Issues(lead).DocLinksAsync(epic, Cancellation)).Single().BlockExcerpt;

            Assert.Multiple(() =>
            {
                Assert.That(excerpt, Has.Length.EqualTo(200));
                Assert.That(excerpt, Does.StartWith("A payment made with a card"));
                Assert.That(excerpt, Does.EndWith("…"));
            });
        }

        [Test]
        public async Task Should_LeaveTheMirror_When_TheBlockIsUnlinked()
        {
            await Projections.RefreshDocLinksAsync(company, Cancellation);
            var before = await api.Issues(lead).DocLinksAsync(epic, Cancellation);
            await Seed.DeleteDocLinksAsync(company, Cancellation);

            await Projections.RefreshDocLinksAsync(company, Cancellation);

            var after = await api.Issues(lead).DocLinksAsync(epic, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(before, Has.Count.EqualTo(1));
                Assert.That(after, Is.Empty);
            });
        }

        [Test]
        public async Task Should_GoStale_When_ThePageIsEditedAfterTheIssue()
        {
            await Projections.RefreshDocLinksAsync(company, Cancellation);
            var before = (await api.Issues(lead).DocLinksAsync(epic, Cancellation)).Single().Stale;
            await Seed.TouchDocPageVersionAsync(company, page.Id, Cancellation);

            await Projections.RefreshDocLinksAsync(company, Cancellation);

            var after = (await api.Issues(lead).DocLinksAsync(epic, Cancellation)).Single().Stale;
            Assert.Multiple(() =>
            {
                Assert.That(before, Is.False);
                Assert.That(after, Is.True);
            });
        }

        [Test]
        public async Task Should_LeaveTheMirror_When_TheIssueIsDeleted()
        {
            await Projections.RefreshDocLinksAsync(company, Cancellation);
            var deleted = await api.Issues(lead).DeleteRawAsync(epic, Cancellation);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);

            await Projections.RefreshDocLinksAsync(company, Cancellation);

            var mirrored = await new TrackerProbe(Postgres.OwnerConnectionString).MirroredDocLinkCountAsync(company, Cancellation);
            Assert.That(mirrored, Is.Zero);
        }
    }
}
