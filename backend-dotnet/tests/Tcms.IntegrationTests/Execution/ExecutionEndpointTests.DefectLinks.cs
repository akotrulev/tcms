using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

public static partial class ExecutionEndpointTests
{
    /// <summary>
    /// <c>defect_link</c>'s writers: the two operations and the outbox backstop. A test that names a binding in its request
    /// reaches <c>integration</c>'s tracker directory (plan 029); the backstop reads only its payload, so it awaits nothing.
    /// </summary>
    public sealed class DefectLinks : ExecutionEndpointFixture
    {
        private const string Key = "PAY-991";

        private const string Url = "https://tracker.acme.test/browse/PAY-991";

        [Test]
        public async Task Should_Answer201AndServeItOnTheExecution_When_ATesterLinksADefect()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var link = await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, Url), HttpStatusCode.Created, Cancellation);

            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(link.ExternalKey, Is.EqualTo(Key));
                Assert.That(link.Url, Is.EqualTo(Url));
                Assert.That(execution.Defects.Select(defect => defect.Id), Is.EqualTo(new[] { link.Id }));
            });
        }

        [Test]
        public async Task Should_NameTheProviderExternal_When_NoBindingIsSent()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var link = await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, Url), HttpStatusCode.Created, Cancellation);

            Assert.That(link.Provider, Is.EqualTo("EXTERNAL"));
        }

        [Test]
        public async Task Should_ServeNoStatus_When_NoTrackerWasAsked()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var response = await Api.Runs(Engineer)
                .LinkDefectRawAsync(People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, Url), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(new ServedJson(ApiClient.Body(response)).NullNames(), Does.Contain("statusCache"));
        }

        [Test]
        public async Task Should_IgnoreProviderAndStatus_When_TheCallerSendsThem()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var body = DefectBodies.Link(Key, Url)
                .With("provider", "JIRA")
                .With("statusCache", "Closed");

            var link = await Api.Runs(Engineer)
                .LinkDefectAsync(People.Banking, sheet.Run, sheet.ExecA, body, HttpStatusCode.Created, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(link.Provider, Is.EqualTo("EXTERNAL"));
                Assert.That(link.StatusCache, Is.Null);
            });
        }

        [Test]
        public async Task Should_Answer200WithTheSameRow_When_TheSameDefectIsLinkedTwice()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var body = DefectBodies.Link(Key, Url);
            var first = await Api.Runs(Engineer)
                .LinkDefectAsync(People.Banking, sheet.Run, sheet.ExecA, body, HttpStatusCode.Created, Cancellation);

            var again = await Api.Runs(Engineer)
                .LinkDefectAsync(People.Banking, sheet.Run, sheet.ExecA, body, HttpStatusCode.OK, Cancellation);

            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(again.Id, Is.EqualTo(first.Id));
                Assert.That(execution.Defects, Has.Count.EqualTo(1));
            });
        }

        [Test]
        [Category("Awaits-029")]
        public async Task Should_NameTheResolvedTracker_When_ABindingIsSent()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var binding = await Seed.TrackerBindingAsync(People.Acme, People.Banking, Cancellation);

            var link = await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking,
                sheet.Run,
                sheet.ExecA,
                DefectBodies.Link(Key, Url).With("bindingId", binding),
                HttpStatusCode.Created,
                Cancellation);

            Assert.That(link.Provider, Is.EqualTo("JIRA_CLOUD"));
        }

        [Test]
        [Category("Awaits-029")]
        public async Task Should_FallBackToExternal_When_TheProjectHasNoSuchBinding()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var link = await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking,
                sheet.Run,
                sheet.ExecA,
                DefectBodies.Link(Key, Url).With("bindingId", Ids.NewId()),
                HttpStatusCode.Created,
                Cancellation);

            Assert.That(link.Provider, Is.EqualTo("EXTERNAL"));
        }

        [Test]
        [Category("Awaits-029")]
        public async Task Should_HoldOneRow_When_TheBackstopFollowsALinkThatNamedTheBinding()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var binding = await Seed.TrackerBindingAsync(People.Acme, People.Banking, Cancellation);
            await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking,
                sheet.Run,
                sheet.ExecA,
                DefectBodies.Link(Key, Url).With("bindingId", binding),
                HttpStatusCode.Created,
                Cancellation);
            var issue = new FiledIssue(
                Ids.NewId(), People.Acme, People.Banking, sheet.ExecA, binding, "JIRA_CLOUD", Key, Url, People.Engineer);

            var delivered = await new TrackerEventDelivery(Seed, RunRows)
                .DeliverAsync(People.Acme, [TrackerIssueEvents.Created(issue)], TargetNow, Cancellation);

            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(delivered, Is.EqualTo(new[] { "SENT" }));
                Assert.That(execution.Defects, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_HoldTwoRows_When_TheBackstopFollowsALinkThatOmittedTheBinding()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var binding = await Seed.TrackerBindingAsync(People.Acme, People.Banking, Cancellation);
            await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, Url), HttpStatusCode.Created, Cancellation);
            var issue = new FiledIssue(
                Ids.NewId(), People.Acme, People.Banking, sheet.ExecA, binding, "JIRA_CLOUD", Key, Url, People.Engineer);

            var delivered = await new TrackerEventDelivery(Seed, RunRows)
                .DeliverAsync(People.Acme, [TrackerIssueEvents.Created(issue)], TargetNow, Cancellation);

            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(delivered, Is.EqualTo(new[] { "SENT" }));
                Assert.That(execution.Defects.Select(defect => defect.Provider), Is.EquivalentTo(new[] { "EXTERNAL", "JIRA_CLOUD" }));
            });
        }

        [Test]
        public async Task Should_WriteOneRow_When_TheEventIsRedelivered()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var binding = await Seed.TrackerBindingAsync(People.Acme, People.Banking, Cancellation);
            var issue = new FiledIssue(
                Ids.NewId(), People.Acme, People.Banking, sheet.ExecA, binding, "JIRA_CLOUD", Key, Url, People.Engineer);
            var payload = TrackerIssueEvents.Created(issue);

            var delivered = await new TrackerEventDelivery(Seed, RunRows)
                .DeliverAsync(People.Acme, [payload, payload], TargetNow, Cancellation);

            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(delivered, Is.EqualTo(new[] { "SENT", "SENT" }));
                Assert.That(execution.Defects, Has.Count.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_Answer400OnUrlAndStoreNothing_When_TheUrlExecutes()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Engineer).LinkDefectRawAsync(
                People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, "javascript:alert(document.cookie)"), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("url"));
            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Defects, Is.Empty);
        }

        [Test]
        public async Task Should_Answer400OnExternalKey_When_TheKeyIsBlank()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Engineer)
                .LinkDefectRawAsync(People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link("  ", Url), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("externalKey"));
        }

        [Test]
        public async Task Should_Answer403AndWriteNothing_When_AViewerLinks()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(Viewer)
                .LinkDefectRawAsync(People.Banking, sheet.Run, sheet.ExecB, DefectBodies.Link(Key, Url), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecB, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Defects, Is.Empty);
        }

        [Test]
        public async Task Should_Answer404_When_AMemberWithNoGrantLinks()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);

            var refused = await Api.Runs(NoGrant)
                .LinkDefectRawAsync(People.Banking, sheet.Run, sheet.ExecB, DefectBodies.Link(Key, Url), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_Answer204AndRemoveIt_When_ATesterUnlinks()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var link = await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, Url), HttpStatusCode.Created, Cancellation);

            var removed = await Api.Runs(Engineer)
                .UnlinkDefectRawAsync(People.Banking, sheet.Run, sheet.ExecA, link.Id, Cancellation);

            Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
            var execution = await Api.Runs(Engineer)
                .ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Defects, Is.Empty);
        }

        [Test]
        public async Task Should_Answer403AndKeepTheRow_When_AViewerUnlinks()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var link = await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, Url), HttpStatusCode.Created, Cancellation);

            var refused = await Api.Runs(Viewer)
                .UnlinkDefectRawAsync(People.Banking, sheet.Run, sheet.ExecA, link.Id, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Defects, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer404_When_TheLinkBelongsToAnotherExecution()
        {
            var sheet = await Sheets.SheetAsync(World, Cases, Cancellation);
            var link = await Api.Runs(Engineer).LinkDefectAsync(
                People.Banking, sheet.Run, sheet.ExecA, DefectBodies.Link(Key, Url), HttpStatusCode.Created, Cancellation);

            var refused = await Api.Runs(Engineer)
                .UnlinkDefectRawAsync(People.Banking, sheet.Run, sheet.ExecB, link.Id, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
            var execution = await Api.Runs(Lead).ExecutionAsync(People.Banking, sheet.Run, sheet.ExecA, HttpStatusCode.OK, Cancellation);
            Assert.That(execution.Defects, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer401_When_ALinkCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty)
                .LinkDefectRawAsync(People.Banking, Ids.NewId(), Ids.NewId(), DefectBodies.Link(Key, Url), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AnUnlinkCarriesNoToken()
        {
            var refused = await Api.Runs(string.Empty)
                .UnlinkDefectRawAsync(People.Banking, Ids.NewId(), Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
