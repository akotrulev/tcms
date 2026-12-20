using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class ArtifactEndpointTests
{
    public sealed class Supersession : ArtifactFixture
    {
        [Test]
        public async Task Should_FlipTheOldRowAndNameTheNew_When_AReplacementIsRegistered()
        {
            var replaced = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v1"), Cancellation);

            var replacement = await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.Url("Sign-off v2").With("supersedes", replaced.Id), Cancellation);

            var old = await Api.Artifacts(Lead).RowAsync(Banking, replaced.Id, Cancellation);
            var current = await Api.Artifacts(Lead).RowAsync(Banking, replacement.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(old.Status, Is.EqualTo(ArtifactStatus.SUPERSEDED));
                Assert.That(old.SupersededById, Is.EqualTo(replacement.Id));
                Assert.That(current.Status, Is.EqualTo(ArtifactStatus.ACTIVE));
            });
        }

        [Test]
        public async Task Should_KeepTheReplacedRow_When_TheRegisterIsRead()
        {
            var replaced = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v1"), Cancellation);
            await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v2").With("supersedes", replaced.Id), Cancellation);

            var rows = await Api.Artifacts(Lead).ListAsync(Banking, Cancellation);

            Assert.That(rows.Select(row => row.Title), Is.EquivalentTo(new[] { "Sign-off v1", "Sign-off v2" }));
        }

        [Test]
        public async Task Should_Answer400AndLeaveTheRow_When_APlanArtifactReplacesAProjectOne()
        {
            var strategy = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Test strategy"), Cancellation);

            var response = await Api.Artifacts(Engineer).CreateRawAsync(
                Banking, ArtifactBodies.Cycle(World.Plan, "Cycle note").With("supersedes", strategy.Id), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, strategy.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("supersedes"));
                Assert.That(row.Status, Is.EqualTo(ArtifactStatus.ACTIVE));
            });
        }

        [Test]
        public async Task Should_Answer400_When_TheReplacementIsInAnotherPlan()
        {
            var first = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Cycle(World.Plan, "Release 1 snapshot"), Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking,
                ArtifactBodies.PlanLink(World.SecondPlan, "Cycle", "Release 2 snapshot", "https://docs.example.test/r2").With("supersedes", first.Id),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("supersedes"));
        }

        [Test]
        public async Task Should_Answer400_When_TheArtifactIsAlreadyReplaced()
        {
            var first = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v1"), Cancellation);
            await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v2").With("supersedes", first.Id), Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.Url("Sign-off v3").With("supersedes", first.Id), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "supersedes"), Has.Some.Contains("already been replaced"));
        }

        [Test]
        public async Task Should_AskForARestore_When_AnArchivedArtifactIsReplaced()
        {
            var retired = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Old guide"), Cancellation);
            var archived = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, retired.Id, "ARCHIVED", Cancellation);
            Assert.That(archived.StatusCode, Is.EqualTo(HttpStatusCode.OK), archived.Content);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.Url("New guide").With("supersedes", retired.Id), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "supersedes"), Has.Some.Contains("Restore it"));
        }

        [Test]
        public async Task Should_AnswerAsForAnAbsentOne_When_TheReplacedArtifactIsAnotherProjects()
        {
            var elsewhere = await Seed.ArtifactAsync(Tenants.Acme, Tenants.Locked, "Locked project's strategy", Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.Url("Replacement").With("supersedes", elsewhere), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "supersedes"), Is.EqualTo(new[] { "That artifact is not in this project." }));
        }

        [Test]
        public async Task Should_Supersede_When_TheKindsDiffer()
        {
            var link = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Strategy on Confluence"), Cancellation);
            var page = await Api.DocPages(Lead).CreateAsync(Banking, DocPageBodies.Page("Test strategy"), Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.DocPageRef("Test strategy", page.Id).With("supersedes", link.Id), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That((await Api.Artifacts(Lead).RowAsync(Banking, link.Id, Cancellation)).Status, Is.EqualTo(ArtifactStatus.SUPERSEDED));
        }

        [Test]
        public async Task Should_AuditTheEdgeNamingBoth_When_AnArtifactIsSuperseded()
        {
            var replaced = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("January sign-off"), Cancellation);
            await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.Url("January sign-off corrected").With("supersedes", replaced.Id), Cancellation);

            var audits = await CaseWrites.AuditRowsAsync(Tenants.Acme, Cancellation);

            var superseded = audits.Where(audit => audit.Action == "ARTIFACT_SUPERSEDED").ToList();
            Assert.That(superseded, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(superseded[0].Changes, Does.Contain("\"January sign-off\""));
                Assert.That(superseded[0].Changes, Does.Contain("\"January sign-off corrected\""));
            });
        }
    }

    public sealed class Circulation : ArtifactFixture
    {
        [Test]
        public async Task Should_ArchiveAndRestore_When_ALeadAsks()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Old environment guide"), Cancellation);

            var archived = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, guide.Id, "ARCHIVED", Cancellation);
            var restored = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, guide.Id, "ACTIVE", Cancellation);

            Assert.That(archived.StatusCode, Is.EqualTo(HttpStatusCode.OK), archived.Content);
            Assert.That(restored.StatusCode, Is.EqualTo(HttpStatusCode.OK), restored.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Artifact>(archived).Status, Is.EqualTo(ArtifactStatus.ARCHIVED));
                Assert.That(ApiClient.Deserialize<Artifact>(restored).Status, Is.EqualTo(ArtifactStatus.ACTIVE));
            });
        }

        [Test]
        public async Task Should_ArchiveAtEitherScope_When_AnEngineerAsks()
        {
            var cycle = await Api.Artifacts(Engineer).CreateAsync(Banking, ArtifactBodies.Cycle(World.Plan, "Cycle snapshot"), Cancellation);
            var strategy = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Test strategy"), Cancellation);

            var own = await Api.Artifacts(Engineer).SetStatusRawAsync(Banking, cycle.Id, "ARCHIVED", Cancellation);
            var shared = await Api.Artifacts(Engineer).SetStatusRawAsync(Banking, strategy.Id, "ARCHIVED", Cancellation);

            Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), own.Content);
            Assert.That(shared.StatusCode, Is.EqualTo(HttpStatusCode.OK), shared.Content);
            Assert.That((await Api.Artifacts(Lead).RowAsync(Banking, strategy.Id, Cancellation)).Status, Is.EqualTo(ArtifactStatus.ARCHIVED));
        }

        [Test]
        public async Task Should_AuditOnce_When_TheSameStatusIsSetTwice()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Guide"), Cancellation);
            await Api.Artifacts(Lead).SetStatusRawAsync(Banking, guide.Id, "ARCHIVED", Cancellation);

            var again = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, guide.Id, "ARCHIVED", Cancellation);

            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.OK), again.Content);
            var audits = await CaseWrites.AuditRowsAsync(Tenants.Acme, Cancellation);
            Assert.That(audits.Count(audit => audit.Action == "ARTIFACT_STATUS_CHANGED"), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer400OnTheStatus_When_SupersededIsSent()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Guide"), Cancellation);

            var response = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, guide.Id, "SUPERSEDED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, guide.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("status"));
                Assert.That(row.Status, Is.EqualTo(ArtifactStatus.ACTIVE));
            });
        }

        [Test]
        public async Task Should_Answer409_When_ASupersededArtifactIsArchived()
        {
            var replaced = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v1"), Cancellation);
            await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Sign-off v2").With("supersedes", replaced.Id), Cancellation);

            var response = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, replaced.Id, "ARCHIVED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), $"the state refuses, not the caller: {response.Content}");
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("replaced this one"));
        }

        [Test]
        public async Task Should_Answer403WithNoBody_When_AReaderArchives()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Guide"), Cancellation);

            var response = await Api.Artifacts(Reader).SetStatusRawAsync(Banking, guide.Id, "ARCHIVED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(response.Content, Is.Null.Or.Empty);
        }

        [Test]
        public async Task Should_Answer404_When_AnotherProjectsArtifactIsArchived()
        {
            var elsewhere = await Seed.ArtifactAsync(Tenants.Acme, Tenants.Locked, "Locked project's guide", Cancellation);

            var response = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, elsewhere, "ARCHIVED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_AuditTheStateItLeft_When_AnArtifactIsArchived()
        {
            var guide = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Guide"), Cancellation);

            var response = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, guide.Id, "ARCHIVED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var audits = await CaseWrites.AuditRowsAsync(Tenants.Acme, Cancellation);
            var moves = audits.Where(audit => audit.Action == "ARTIFACT_STATUS_CHANGED").ToList();
            Assert.That(moves, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(moves[0].ChangeString("from"), Is.EqualTo("ACTIVE"));
                Assert.That(moves[0].ChangeString("to"), Is.EqualTo("ARCHIVED"));
            });
        }
    }

    public sealed class Deletion : ArtifactFixture
    {
        [Test]
        public async Task Should_Answer204AndRemoveTheRow_When_ALeadDeletes()
        {
            var wrong = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Wrong link"), Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(Banking, wrong.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            var rows = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            var listed = await Api.Artifacts(Lead).ListAsync(Banking, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(response.Content, Is.Null.Or.Empty);
                Assert.That(rows, Is.Zero, "a hard delete: the register has no deleted_at");
                Assert.That(listed, Is.Empty);
            });
        }

        [Test]
        public async Task Should_Answer204_When_AnEngineerDeletesWhatTheyRegistered()
        {
            var own = await Api.Artifacts(Engineer).CreateAsync(Banking, ArtifactBodies.Cycle(World.Plan, "Engineer's own row"), Cancellation);

            var response = await Api.Artifacts(Engineer).DeleteRawAsync(Banking, own.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_Answer403WithNoBody_When_AReaderDeletes()
        {
            var row = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Anything"), Cancellation);

            var response = await Api.Artifacts(Reader).DeleteRawAsync(Banking, row.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(response.Content, Is.Null.Or.Empty);
        }

        [Test]
        public async Task Should_Answer409AndKeepTheRow_When_ASignOffIsDeleted()
        {
            var signed = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.SignOff("Release 1 sign-off"), Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(Banking, signed.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            var rows = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("Supersede"), "a 409 that names the way forward");
                Assert.That(rows, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_Answer409ForTheReplacementOnly_When_ASupersedingPairIsDeleted()
        {
            var replaced = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Old sign-off"), Cancellation);
            var replacement = await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.Url("Corrected sign-off").With("supersedes", replaced.Id), Cancellation);

            var refused = await Api.Artifacts(Lead).DeleteRawAsync(Banking, replacement.Id, Cancellation);
            var removed = await Api.Artifacts(Lead).DeleteRawAsync(Banking, replaced.Id, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("pointing at nothing"));
                Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), $"the other end of the edge is deletable: {removed.Content}");
            });
        }

        [Test]
        public async Task Should_AuditTheContent_When_AnArtifactIsDeleted()
        {
            var evidence = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Compliance evidence"), Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(Banking, evidence.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            var audits = await CaseWrites.AuditRowsAsync(Tenants.Acme, Cancellation);
            var removals = audits.Where(audit => audit.Action == "ARTIFACT_REMOVED").ToList();
            Assert.That(removals, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(removals[0].Changes, Does.Contain("Compliance evidence"));
                Assert.That(removals[0].Changes, Does.Contain("https://"));
            });
        }

        [Test]
        public async Task Should_Answer404AndKeepTheRow_When_AnotherProjectsArtifactIsDeleted()
        {
            var locked = await Seed.ArtifactAsync(Tenants.Acme, Tenants.Locked, "Internal doc", Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(Banking, locked, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer404_When_TheArtifactNeverExisted()
        {
            var response = await Api.Artifacts(Lead).DeleteRawAsync(Banking, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404AndKeepTheRow_When_TheArtifactIsAnotherCompanys()
        {
            var theirs = await Api.Artifacts(Outsider).CreateAsync(Tenants.UmbraBanking, ArtifactBodies.Url("Umbra's doc"), Cancellation);

            var response = await Api.Artifacts(Lead).DeleteRawAsync(Tenants.UmbraBanking, theirs.Id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Umbra, Cancellation), Is.EqualTo(1));
        }
    }
}
