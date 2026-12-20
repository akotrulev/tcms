using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

/// <summary>
/// <c>/projects/{projectId}/cases/{caseId}/external-links</c> and <c>/issue-links</c>: a case pointing at a range of lines in a
/// repository, at a URL, or at a tracker issue. Ported from
/// <c>backend/src/test/java/com/tcms/documentation/ExternalLinkEndpointTest.java</c>, one nested fixture per Java <c>@Nested</c> class.
/// </summary>
/// <remarks>
/// What the Java class catches: a commit that is not one; a <c>javascript:</c> URL rendered as an <c>href</c>; the gate drifting from
/// the case to the documentation (one key, <c>project:contribute</c>, since 034); a second row on a double click, since two of the identifying columns are null on a whole-file
/// link; and a line range folded out of the identity. The Java minted its tokens; the port signs in. Not in the Java class:
/// <c>Anonymous</c>.
/// </remarks>
public static partial class ExternalLinkEndpointTests
{
    /// <summary><see cref="CaseLinkSeeder"/>'s world with Engineer, Reader, NoGrant and Outsider signed in.</summary>
    public abstract class CaseLinkFixture : ApiTest
    {
        protected CaseLinkWorld World { get; private set; } = null!;

        protected Guid Acme => World.Tenants.Acme;

        protected Guid Banking => World.Tenants.Banking;

        protected string Engineer { get; private set; } = string.Empty;

        protected string Reader { get; private set; } = string.Empty;

        protected string NoGrant { get; private set; } = string.Empty;

        protected string Outsider { get; private set; } = string.Empty;

        /// <summary>The audit rows the company held before the test ran, sign-ins included.</summary>
        protected IReadOnlySet<Guid> AuditMark { get; private set; } = new HashSet<Guid>();

        [SetUp]
        public async Task SeedTheCases()
        {
            World = await new CaseLinkSeeder(Seed).SeedAsync(Cancellation);
            Engineer = await SessionTokenProvider.SignInAsync(World.Tenants.Engineer, Api, Cancellation);
            Reader = await SessionTokenProvider.SignInAsync(World.Tenants.Reader, Api, Cancellation);
            NoGrant = await SessionTokenProvider.SignInAsync(World.Tenants.NoGrant, Api, Cancellation);
            Outsider = await SessionTokenProvider.SignInAsync(World.Tenants.Outsider, Api, Cancellation);
            AuditMark = await PlanRows.AuditMarkAsync(World.Tenants.Acme, Cancellation);
        }
    }

    public sealed class Gates : CaseLinkFixture
    {
        [Test]
        public async Task Should_Answer201_When_TheProjectHasNoDocumentationSpace()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(ApiClient.Deserialize<ExternalLink>(response).TargetKind, Is.EqualTo(ExternalLinkTargetKind.EXTERNAL_GIT));
        }

        [Test]
        public async Task Should_NameEditingCasesAndNoKey_When_AReaderLinks()
        {
            var response = await Api.ExternalLinks(Reader).LinkRawAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(response.Content, Does.Contain("edit test cases"));
                Assert.That(response.Content, Does.Not.Contain("case:edit"), "the act, never the key");
            });
        }

        [Test]
        public async Task Should_Answer404WithNoBody_When_TheMemberHasNoGrant()
        {
            var response = await Api.ExternalLinks(NoGrant).LinkRawAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(response.Content, Is.Null.Or.Empty);
        }

        [Test]
        public async Task Should_Answer404_When_TheCallerIsAnotherCompanys()
        {
            var response = await Api.ExternalLinks(Outsider).LinkRawAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404AndWriteNothing_When_TheCaseIsASiblingProjects()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.SiblingCase, CaseLinkBodies.RefundLines(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.DocLinksAsync(Acme, Cancellation), Is.Empty);
        }

        [Test]
        public async Task Should_Answer404_When_TheCaseIsDeleted()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.DeletedCase, CaseLinkBodies.RefundLines(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }
    }

    public sealed class TheWrite : CaseLinkFixture
    {
        [Test]
        public async Task Should_StoreTheCoordinatesAndNoBlock_When_AGitLinkIsMade()
        {
            var view = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.That(stored, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(view.ExternalRepo, Is.EqualTo("acme/checkout-service"));
                Assert.That(view.ExternalPath, Is.EqualTo("src/Refund.java"));
                Assert.That(view.ExternalLineStart, Is.EqualTo(40));
                Assert.That(view.ExternalLineEnd, Is.EqualTo(58));
                Assert.That(view.ExternalCommitSha, Is.EqualTo("4f9c2b1"));
                Assert.That(view.Relationship, Is.EqualTo(ExternalLinkRelationship.VERIFIES));
                Assert.That(stored[0].TargetKind, Is.EqualTo("EXTERNAL_GIT"));
                Assert.That(stored[0].SourceId, Is.EqualTo(World.Case));
                Assert.That(stored[0].TargetBlockId, Is.Null, "a row with a block and a repository claims two targets");
                Assert.That(stored[0].ExternalUrl, Is.Null);
            });
        }

        [Test]
        public async Task Should_StoreTheUrlAlone_When_AUrlLinkIsMade()
        {
            var view = await Api.ExternalLinks(Engineer).LinkAsync(
                Banking, World.Case, CaseLinkBodies.Url("https://specs.acme.test/refunds", "REFERENCES"), Cancellation);

            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.That(stored, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(view.Relationship, Is.EqualTo(ExternalLinkRelationship.REFERENCES));
                Assert.That(stored[0].TargetKind, Is.EqualTo("EXTERNAL_URL"));
                Assert.That(stored[0].ExternalUrl, Is.EqualTo("https://specs.acme.test/refunds"));
                Assert.That(stored[0].ExternalRepo, Is.Null);
                Assert.That(stored[0].ExternalCommitSha, Is.Null);
            });
        }

        [Test]
        public async Task Should_StoreNoLines_When_TheWholeFileIsLinked()
        {
            await Api.ExternalLinks(Engineer).LinkAsync(
                Banking, World.Case, CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", null, null, "4f9c2b1"), Cancellation);

            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.That(stored.Select(link => link.ExternalLineStart), Is.EqualTo(new int?[] { null }));
        }

        [Test]
        public async Task Should_DefaultToVerifies_When_NoRelationshipIsSent()
        {
            await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.That(stored.Select(link => link.Relationship), Is.EqualTo(new[] { "VERIFIES" }));
        }

        [Test]
        public async Task Should_NameTheTargetInTheAudit_When_ALinkIsMade()
        {
            await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var audits = await PlanRows.AuditSinceAsync(Acme, AuditMark, Cancellation);

            Assert.That(audits.Select(audit => audit.Action), Is.EqualTo(new[] { "doc_link.created" }));
            Assert.Multiple(() =>
            {
                Assert.That(audits[0].Changes, Does.Contain("EXTERNAL_GIT"));
                Assert.That(audits[0].Changes, Does.Contain("acme/checkout-service/src/Refund.java@4f9c2b1"));
                Assert.That(audits[0].Changes, Does.Contain("DCOLB-1"));
            });
        }
    }

    public sealed class Idempotency : CaseLinkFixture
    {
        [Test]
        public async Task Should_Answer200AndWriteNothing_When_TheSameTargetIsLinkedTwice()
        {
            var first = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var second = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), second.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            var audits = await PlanRows.AuditSinceAsync(Acme, AuditMark, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<ExternalLink>(second).Id, Is.EqualTo(first.Id));
                Assert.That(stored, Has.Count.EqualTo(1));
                Assert.That(audits.Select(audit => audit.Action), Is.EqualTo(new[] { "doc_link.created" }));
            });
        }

        [Test]
        public async Task Should_Answer200_When_AWholeFileLinkIsRepeated()
        {
            var wholeFile = CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", null, null, "4f9c2b1");
            await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, wholeFile, Cancellation);

            var second = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.Case, wholeFile, Cancellation);

            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"two null line columns must still match: {second.Content}");
            Assert.That(await DocRows.DocLinksAsync(Acme, Cancellation), Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer201_When_TheRangeDiffers()
        {
            await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var second = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", 90, 120, "4f9c2b1"), Cancellation);

            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Created), second.Content);
            Assert.That(await DocRows.DocLinksAsync(Acme, Cancellation), Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Should_Answer201_When_TheSameUrlIsLinkedToAnotherCase()
        {
            var url = CaseLinkBodies.Url("https://specs.acme.test/refunds");
            await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, url, Cancellation);

            var other = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.OtherCase, url, Cancellation);

            Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.Created), other.Content);
            Assert.That(await DocRows.DocLinksAsync(Acme, Cancellation), Has.Count.EqualTo(2));
        }
    }
}
