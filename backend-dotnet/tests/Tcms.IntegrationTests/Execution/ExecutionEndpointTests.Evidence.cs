using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

public static partial class ExecutionEndpointTests
{
    /// <summary>Attaching the proof as multipart, reading it back, and removing it.</summary>
    public sealed class EvidenceAttachment : ExecutionEndpointFixture
    {
        [Test]
        public async Task Should_ServeTheFileOnTheExecution_When_ATesterAttachesAScreenshot()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var upload = EvidenceUpload.Text("shot.png", "PNG-ish bytes") with { ContentType = "image/png", Caption = "Balance read 45.00" };

            var response = await Api.Runs(Engineer)
                .AttachEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, upload, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var attached = ApiClient.Deserialize<Evidence>(response);
            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(attached.Filename, Is.EqualTo("shot.png"));
                Assert.That(attached.ContentType, Is.EqualTo("image/png"));
                Assert.That(attached.SizeBytes, Is.EqualTo(13));
                Assert.That(attached.Caption, Is.EqualTo("Balance read 45.00"));
                Assert.That(attached.CreatedBy?.Id, Is.EqualTo(People.Engineer));
                Assert.That(new ServedJson(ApiClient.Body(response)).NullNames(), Does.Contain("thumbnailUrl"));
                Assert.That(execution.Evidence.Select(file => file.Id), Is.EqualTo(new[] { attached.Id }));
            });
        }

        [Test]
        public async Task Should_ServeTheBytesInline_When_TheAdvertisedUrlIsFetched()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var upload = EvidenceUpload.Text("log.txt", "the actual screenshot");
            var attached = await Api.Runs(Lead).AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecB, upload, Cancellation);

            var download = await Api.Runs(Lead).EvidenceContentRawAsync(attached.Url, Cancellation);

            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.OK), download.Content);
            Assert.Multiple(() =>
            {
                Assert.That(download.RawBytes, Is.EqualTo(upload.Content));
                Assert.That(download.ContentType, Does.StartWith("text/plain"));
                Assert.That(
                    ApiClient.Header(download, "Content-Disposition"), Does.Contain("inline").And.Contain("log.txt"));
            });
        }

        [Test]
        public async Task Should_Answer403AndStoreNothing_When_AViewerAttaches()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Viewer).AttachEvidenceRawAsync(
                People.Banking, sheet.Run, sheet.ExecB, EvidenceUpload.Image("shot.png"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecB, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Evidence, Is.Empty);
        }

        [Test]
        public async Task Should_Answer404_When_AMemberWithNoGrantAttaches()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(NoGrant).AttachEvidenceRawAsync(
                People.Banking, sheet.Run, sheet.ExecB, EvidenceUpload.Image("shot.png"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_KeepOnlyTheLastSegment_When_TheFilenameIsATraversal()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var upload = EvidenceUpload.Text("../../../etc/passwd", "x");

            var attached = await Api.Runs(Lead).AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecB, upload, Cancellation);

            var download = await Api.Runs(Lead).EvidenceContentRawAsync(attached.Url, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(attached.Filename, Is.EqualTo("passwd"));
                Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.OK), download.Content);
            });
        }

        [Test]
        public async Task Should_Answer204AndRemoveIt_When_ATesterDeletesTheirOwn()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var attached = await Api.Runs(Engineer)
                .AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("mine.png"), Cancellation);

            var removed = await Api.Runs(Engineer)
                .DeleteEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, attached.Id, Cancellation);

            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Evidence, Is.Empty);
        }

        [Test]
        public async Task Should_Answer204AndRemoveIt_When_AnEngineerDeletesAColleagues()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var attached = await Api.Runs(Lead)
                .AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("the-leads.png"), Cancellation);

            var removed = await Api.Runs(Engineer)
                .DeleteEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, attached.Id, Cancellation);

            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Evidence, Is.Empty);
        }

        [Test]
        public async Task Should_Answer204_When_ALeadDeletesAnEngineers()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var attached = await Api.Runs(Engineer)
                .AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("the-engineers.png"), Cancellation);

            var removed = await Api.Runs(Lead)
                .DeleteEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, attached.Id, Cancellation);

            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
        }

        [Test]
        public async Task Should_Answer204_When_TheEvidenceHasNoRecordedAuthor()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var attached = await Api.Runs(Engineer)
                .AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("orphan.png"), Cancellation);
            await Seed.EvidenceUnattributedAsync(People.Acme, attached.Id, Cancellation);

            var removed = await Api.Runs(Engineer)
                .DeleteEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, attached.Id, Cancellation);

            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
        }

        [Test]
        public async Task Should_AnswerThePlainRefusal_When_AViewerDeletes()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var attached = await Api.Runs(Engineer)
                .AttachEvidenceAsync(People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("mine.png"), Cancellation);

            var refused = await Api.Runs(Viewer)
                .DeleteEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, attached.Id, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            Assert.That(
                ApiClient.Deserialize<Problem>(refused).Detail,
                Does.Contain("do not have permission").And.Not.Contain("only remove evidence you attached"));
        }

        [Test]
        public async Task Should_TakeTheBytesToo_When_EvidenceIsDeleted()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var attached = await Api.Runs(Engineer).AttachEvidenceAsync(
                People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Text("gone.txt", "gone"), Cancellation);
            var before = await Api.Runs(Engineer).EvidenceContentRawAsync(attached.Url, Cancellation);

            var removed = await Api.Runs(Engineer)
                .DeleteEvidenceRawAsync(People.Banking, sheet.Run, sheet.ExecA, attached.Id, Cancellation);

            var after = await Api.Runs(Engineer).EvidenceContentRawAsync(attached.Url, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(before.StatusCode, Is.EqualTo(HttpStatusCode.OK), before.Content);
                Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
                Assert.That(after.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), after.Content);
            });
        }

        [Test]
        public async Task Should_ServeItOnTheStepAndNotTheExecution_When_EvidenceNamesAStep()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var steps = await new ExecutionFlow(Api, Cancellation).StepIdsAsync(Lead, People.Banking, sheet.Run, sheet.ExecA);
            var body = ResultBodies.WithSteps(sheet.Failed, ResultBodies.Step(steps[0], sheet.Failed));
            await Api.Runs(Engineer).RecordAsync(People.Banking, sheet.Run, sheet.ExecA, body, "0", HttpStatusCode.OK, Cancellation);

            var attached = await Api.Runs(Engineer).AttachEvidenceAsync(
                People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("step.png") with { StepId = steps[0] }, Cancellation);

            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(attached.Filename, Is.EqualTo("step.png"));
                Assert.That(execution.Evidence, Is.Empty, "step evidence must not also count as execution evidence");
                Assert.That(execution.Steps[0].Evidence.Select(file => file.Id), Is.EqualTo(new[] { attached.Id }));
                Assert.That(execution.Steps[1].Evidence, Is.Empty);
            });
        }

        [Test]
        public async Task Should_Answer400OnStepId_When_TheStepHasNoRecordedResult()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var steps = await new ExecutionFlow(Api, Cancellation).StepIdsAsync(Lead, People.Banking, sheet.Run, sheet.ExecA);

            var refused = await Api.Runs(Engineer).AttachEvidenceRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("early.png") with { StepId = steps[0] }, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.FieldErrors(refused, "stepId"), Has.Some.Contains("Record a result for this step"));
        }

        [Test]
        public async Task Should_Answer400AndStoreNothing_When_TheStepBelongsToAnotherCase()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var others = await new ExecutionFlow(Api, Cancellation).StepIdsAsync(Lead, People.Banking, sheet.Run, sheet.ExecB);

            var refused = await Api.Runs(Engineer).AttachEvidenceRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, EvidenceUpload.Image("foreign.png") with { StepId = others[0] }, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Evidence, Is.Empty);
        }

        [Test]
        public async Task Should_Answer401_When_AnUploadCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty).AttachEvidenceRawAsync(
                People.Banking, Ids.NewId(), Ids.NewId(), EvidenceUpload.Image("anonymous.png"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_ADownloadCarriesNoToken()
        {
            var path = $"/api/v1/projects/{People.Banking:D}/runs/{Ids.NewId():D}/executions/{Ids.NewId():D}/evidence/{Ids.NewId():D}/content";

            var refused = await Api.Runs(string.Empty).EvidenceContentRawAsync(path, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_ADeleteCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty)
                .DeleteEvidenceRawAsync(People.Banking, Ids.NewId(), Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
