using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Documentation;

public static partial class ExternalLinkEndpointTests
{
    /// <summary>
    /// An issue link is an annotation and not a traceability edge. The three tests that read what the health recompute derives wait for
    /// the target's own dispatcher to deliver <c>documentation.links_changed</c>, where the Java ran the recompute by hand.
    /// </summary>
    public sealed class IssueLinks : CaseLinkFixture
    {
        private const string Host = "https://acme.atlassian.net";
        private const string IssueId = "10042";

        /// <summary>Names a different key from the id.</summary>
        private const string StaleUrl = Host + "/browse/PAY-991";

        private Guid binding;

        [SetUp]
        public async Task SeedTheBinding()
        {
            binding = await Seed.TrackerBindingAsync(Acme, Banking, Host, Cancellation);
        }

        [Test]
        public async Task Should_ServeAnIdAHostAndAProvider_When_AnIssueIsLinked()
        {
            var response = await Api.IssueLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var link = ApiClient.Deserialize<Tcms.Http.Contract.IssueLink>(response);
            var names = new ServedJson(ApiClient.Body(response)).Names();
            Assert.Multiple(() =>
            {
                Assert.That(link.IssueId, Is.EqualTo(IssueId));
                Assert.That(link.Host, Is.EqualTo(Host));
                Assert.That(link.Provider, Is.EqualTo("JIRA_CLOUD"), "stated by the server from the binding");
                Assert.That(names, Does.Not.Contain("key"));
                Assert.That(names, Does.Not.Contain("title"));
                Assert.That(names, Does.Not.Contain("status"));
            });
        }

        [Test]
        public async Task Should_DeriveNoLabelFromTheUrl_When_TheUrlNamesAnotherKey()
        {
            await Api.IssueLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            var response = await Api.IssueLinks(Engineer).ListRawAsync(Banking, World.Case, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var rows = ApiClient.Deserialize<List<Tcms.Http.Contract.IssueLink>>(response);
            Assert.Multiple(() =>
            {
                Assert.That(rows.Select(row => row.IssueId), Is.EqualTo(new[] { IssueId }));
                Assert.That(
                    ApiClient.Body(response).Replace(StaleUrl, string.Empty, StringComparison.Ordinal),
                    Does.Not.Contain("PAY-991"),
                    "PAY-991 is in the href and nowhere else");
            });
        }

        [Test]
        public async Task Should_Answer409_When_TheSameIssueIsLinkedTwice()
        {
            await Api.IssueLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            var response = await Api.IssueLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        }

        [Test]
        public async Task Should_KeepTheLinkAndItsHref_When_TheBindingIsDeleted()
        {
            var linked = await Api.IssueLinks(Engineer).LinkAsync(
                Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            await Seed.DeleteTrackerBindingAsync(Acme, binding, Cancellation);

            var rows = await Api.IssueLinks(Engineer).ListAsync(Banking, World.Case, Cancellation);
            Assert.That(rows, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(linked.BindingId, Is.EqualTo(binding));
                Assert.That(rows[0].BindingId, Is.Null, "resolved at read time by (provider, host)");
                Assert.That(rows[0].Url, Is.EqualTo(StaleUrl));
                Assert.That(rows[0].IssueId, Is.EqualTo(IssueId));
            });
        }

        [Test]
        public async Task Should_LeaveTheCaseUnlinked_When_ItsOnlyLinkIsAnIssue()
        {
            await Api.IssueLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            await new OutboxDelivery(CaseWrites).AwaitSentAsync(Acme, OutboxEvents.DocLinksChanged, 1, Cancellation);

            var signals = await new CaseHealthProbe(Suite.OwnerConnectionString).SignalsAsync(Acme, World.Case, Cancellation);
            Assert.That(signals, Does.Contain("unlinked"), "the linkage count has lost its target_kind clause");
        }

        [Test]
        public async Task Should_MirrorTheProviderHostAndId_When_TheLinksAreRefreshed()
        {
            await Api.IssueLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            await new OutboxDelivery(CaseWrites).AwaitSentAsync(Acme, OutboxEvents.DocLinksChanged, 1, Cancellation);

            var mirrored = await DocRows.MirroredIssuesAsync(Acme, World.Case, Cancellation);
            Assert.That(mirrored, Is.EqualTo(new[] { new MirroredIssue("JIRA_CLOUD", Host, IssueId, false) }));
        }

        [Test]
        public async Task Should_NotServeTheIssueAsADocLink_When_TheCaseIsRead()
        {
            await Api.IssueLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            await new OutboxDelivery(CaseWrites).AwaitSentAsync(Acme, OutboxEvents.DocLinksChanged, 1, Cancellation);

            var mirrored = await new CaseHealthProbe(Suite.OwnerConnectionString).MirroredAsync(Acme, World.Case, Cancellation);
            var read = await Api.Cases(Engineer).GetAsync(Banking, World.Case, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(mirrored, Has.Count.EqualTo(1), "the mirror has the row; the read leaves it out");
                Assert.That(read.RelatedDocuments, Is.Null.Or.Empty);
            });
        }

        [Test]
        public async Task Should_Answer403_When_AViewerLinks()
        {
            var response = await Api.IssueLinks(Viewer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        }

        [Test]
        public async Task Should_Answer400OnTheBinding_When_TheProjectHasNoSuchBinding()
        {
            var response = await Api.IssueLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Issue(Ids.NewId(), IssueId, StaleUrl), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"the case resolved, so the form has a field: {response.Content}");
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "bindingId" }));
        }

        [Test]
        public async Task Should_Answer400OnTheUrl_When_TheSchemeIsJavascript()
        {
            var response = await Api.IssueLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, "javascript:alert(document.cookie)"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "url" }));
        }

        [Test]
        public async Task Should_RemoveTheAnnotation_When_TheIssueIsUnlinked()
        {
            var link = await Api.IssueLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.Issue(binding, IssueId, StaleUrl), Cancellation);

            var response = await Api.IssueLinks(Engineer).UnlinkRawAsync(Banking, World.Case, link.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(await Api.IssueLinks(Engineer).ListAsync(Banking, World.Case, Cancellation), Is.Empty);
        }
    }

    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        private const string Any = "11111111-1111-4111-8111-111111111111";

        [TestCase(Method.Post, "external-links")]
        [TestCase(Method.Patch, "external-links/" + Any)]
        [TestCase(Method.Delete, "external-links/" + Any)]
        [TestCase(Method.Get, "issue-links")]
        [TestCase(Method.Post, "issue-links")]
        [TestCase(Method.Delete, "issue-links/" + Any)]
        public async Task Should_Answer401_When_TheCallerIsAnonymous(Method method, string path)
        {
            var response = await Api.Operations(string.Empty)
                .SendRawAsync(method, $"/api/v1/projects/{Any}/cases/{Any}/{path}", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
