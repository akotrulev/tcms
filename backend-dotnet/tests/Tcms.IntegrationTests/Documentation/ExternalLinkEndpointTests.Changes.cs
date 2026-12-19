using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class ExternalLinkEndpointTests
{
    public sealed class Validation : CaseLinkFixture
    {
        [Test]
        public async Task Should_SayWhyACommitIsNeeded_When_AGitLinkHasNone()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", 40, 58, null), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.FieldErrors(response, "commitSha"), Has.Some.Contains("next push"));
                Assert.That(stored, Is.Empty);
            });
        }

        [Test]
        public async Task Should_Answer400OnTheCommit_When_ABranchNameIsSent()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", 40, 58, "release/2026-08"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "commitSha"), Has.Some.Contains("moves"));
        }

        [Test]
        public async Task Should_Answer400OnTheRepository_When_AGitLinkNamesNone()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Git(null, "src/Refund.java", 40, 58, "4f9c2b1"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("repo"));
        }

        [Test]
        public async Task Should_Answer400OnTheStart_When_OnlyAnEndLineIsSent()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", null, 58, "4f9c2b1"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("lineStart"));
        }

        [Test]
        public async Task Should_Answer400OnTheEnd_When_TheRangeIsInverted()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", 90, 40, "4f9c2b1"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("lineEnd"));
        }

        [Test]
        public async Task Should_Answer400OnTheUrl_When_TheSchemeIsJavascript()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Url("javascript:alert(document.cookie)"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.FieldErrors(response, "url"), Has.Some.Contains("http"));
                Assert.That(stored, Is.Empty);
            });
        }

        [Test]
        public async Task Should_Answer400_When_TheSchemeIsData()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Url("data:text/html,<script>1</script>"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("url"));
        }

        [Test]
        public async Task Should_Answer400_When_TheAddressNamesNoSite()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Url("https:///refunds"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("url"));
        }

        [Test]
        public async Task Should_ReportTheKindAlone_When_NoKindIsSent()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.Case, new CaseBody(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "targetKind" }));
        }

        [Test]
        public async Task Should_Answer400_When_TheKindIsUnknown()
        {
            var body = new CaseBody().With("targetKind", "EXTERNAL_JIRA").With("url", "https://x.test");

            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.Case, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("targetKind"));
        }

        [Test]
        public async Task Should_RefuseGitCoordinates_When_TheLinkIsAUrl()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Url("https://specs.acme.test/x").With("repo", "acme/checkout-service"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("repo"));
        }

        [Test]
        public async Task Should_RefuseAUrl_When_TheLinkIsGit()
        {
            var body = CaseLinkBodies.Git("acme/checkout-service", "src/Refund.java", null, null, "4f9c2b1")
                .With("url", "https://specs.acme.test/x");

            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(Banking, World.Case, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("url"));
        }

        [Test]
        public async Task Should_Answer400OnTheRelationship_When_ItIsUnknown()
        {
            var response = await Api.ExternalLinks(Engineer).LinkRawAsync(
                Banking, World.Case, CaseLinkBodies.Url("https://specs.acme.test/x", "COVERS"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("relationship"));
        }
    }

    public sealed class Removal : CaseLinkFixture
    {
        [Test]
        public async Task Should_DeleteTheRowOutright_When_ALinkIsRemoved()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var response = await Api.ExternalLinks(Engineer).UnlinkRawAsync(Banking, World.Case, link.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            var audits = await PlanRows.AuditSinceAsync(Acme, AuditMark, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(stored, Is.Empty);
                Assert.That(audits.Select(audit => audit.Action), Is.EqualTo(new[] { "doc_link.created", "doc_link.deleted" }));
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheLinkIsAnotherCases()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var response = await Api.ExternalLinks(Engineer).UnlinkRawAsync(Banking, World.OtherCase, link.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.DocLinksAsync(Acme, Cancellation), Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer404_When_TheLinkDoesNotExist()
        {
            var response = await Api.ExternalLinks(Engineer).UnlinkRawAsync(Banking, World.Case, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer403AndKeepTheLink_When_AViewerRemoves()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var response = await Api.ExternalLinks(Viewer).UnlinkRawAsync(Banking, World.Case, link.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(await DocRows.DocLinksAsync(Acme, Cancellation), Has.Count.EqualTo(1));
        }
    }

    public sealed class Relabelling : CaseLinkFixture
    {
        [Test]
        public async Task Should_MoveTheClaimAndStampWhoDid_When_ARelationshipIsCorrected()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);
            var before = await DocRows.DocLinksAsync(Acme, Cancellation);

            var response = await Api.ExternalLinks(Engineer).RelabelRawAsync(
                Banking, World.Case, link.Id, DocPageBodies.Relationship("REFERENCES"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            var audits = await PlanRows.AuditSinceAsync(Acme, AuditMark, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(before.Select(row => row.UpdatedAt), Is.EqualTo(new DateTimeOffset?[] { null }));
                Assert.That(ApiClient.Deserialize<ExternalLink>(response).Relationship, Is.EqualTo(ExternalLinkRelationship.REFERENCES));
                Assert.That(stored.Select(row => row.Relationship), Is.EqualTo(new[] { "REFERENCES" }));
                Assert.That(stored.Select(row => row.UpdatedAt), Has.None.Null);
                Assert.That(stored.Select(row => row.UpdatedBy), Is.EqualTo(new Guid?[] { World.Tenants.Engineer.UserId }));
                Assert.That(audits.Select(audit => audit.Action), Is.EqualTo(new[] { "doc_link.created", "doc_link.relabelled" }));
            });
        }

        [Test]
        public async Task Should_LeaveTheTargetAlone_When_ARelationshipIsCorrected()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var response = await Api.ExternalLinks(Engineer).RelabelRawAsync(
                Banking, World.Case, link.Id, DocPageBodies.Relationship("DERIVED_FROM"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.That(stored, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(stored[0].ExternalRepo, Is.EqualTo("acme/checkout-service"));
                Assert.That(stored[0].ExternalPath, Is.EqualTo("src/Refund.java"));
                Assert.That(stored[0].ExternalLineStart, Is.EqualTo(40));
                Assert.That(stored[0].ExternalCommitSha, Is.EqualTo("4f9c2b1"));
                Assert.That(stored[0].TargetKind, Is.EqualTo("EXTERNAL_GIT"));
            });
        }

        [Test]
        public async Task Should_WriteNothing_When_TheSameClaimIsRestated()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(
                Banking, World.Case, CaseLinkBodies.Url("https://s.test/a", "REFERENCES"), Cancellation);

            var response = await Api.ExternalLinks(Engineer).RelabelRawAsync(
                Banking, World.Case, link.Id, DocPageBodies.Relationship("REFERENCES"), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            var audits = await PlanRows.AuditSinceAsync(Acme, AuditMark, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(stored.Select(row => row.UpdatedBy), Is.EqualTo(new Guid?[] { null }));
                Assert.That(stored.Select(row => row.UpdatedAt), Is.EqualTo(new DateTimeOffset?[] { null }));
                Assert.That(audits.Select(audit => audit.Action), Is.EqualTo(new[] { "doc_link.created" }));
            });
        }

        [Test]
        public async Task Should_Answer400AndChangeNothing_When_TheRelationshipIsAbsentOrUnknown()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var absent = await Api.ExternalLinks(Engineer).RelabelRawAsync(Banking, World.Case, link.Id, new CaseBody(), Cancellation);
            var unknown = await Api.ExternalLinks(Engineer).RelabelRawAsync(
                Banking, World.Case, link.Id, DocPageBodies.Relationship("SORT_OF"), Cancellation);

            Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), absent.Content);
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), unknown.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(absent), Does.Contain("relationship"), "a correction has no default");
                Assert.That(ApiClient.ErrorFields(unknown), Does.Contain("relationship"));
                Assert.That(stored.Select(row => row.Relationship), Is.EqualTo(new[] { "VERIFIES" }));
                Assert.That(stored.Select(row => row.UpdatedAt), Is.EqualTo(new DateTimeOffset?[] { null }));
            });
        }

        [Test]
        public async Task Should_RefuseAViewerAndAnotherCase_When_ARelationshipIsCorrected()
        {
            var link = await Api.ExternalLinks(Engineer).LinkAsync(Banking, World.Case, CaseLinkBodies.RefundLines(), Cancellation);

            var viewer = await Api.ExternalLinks(Viewer).RelabelRawAsync(
                Banking, World.Case, link.Id, DocPageBodies.Relationship("REFERENCES"), Cancellation);
            var otherCase = await Api.ExternalLinks(Engineer).RelabelRawAsync(
                Banking, World.OtherCase, link.Id, DocPageBodies.Relationship("REFERENCES"), Cancellation);

            Assert.That(viewer.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), viewer.Content);
            Assert.That(otherCase.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), otherCase.Content);
            var stored = await DocRows.DocLinksAsync(Acme, Cancellation);
            Assert.That(stored.Select(row => row.Relationship), Is.EqualTo(new[] { "VERIFIES" }));
        }
    }
}
