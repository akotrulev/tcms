using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// Notification channels: the gate, the credential and the isolation of three tables — the port of the Java
/// <c>NotificationChannelTest</c>, one nested fixture per nested Java class. The service is reached through
/// <see cref="IntegrationBinding"/>, whose channel members B6 binds.
/// </summary>
public static class NotificationChannelTests
{
    [Category("DotnetOnly")]
    public abstract class NotificationChannelFixture : DotnetOnlyTest
    {
        protected IntegrationWorld World { get; private set; } = null!;

        [SetUp]
        public async Task SeedTheTwoCompanies() => World = await new IntegrationSeeder(Seed).SeedAsync(Cancellation);
    }

    /// <summary><c>integration:manage</c>, held by Test Lead and up.</summary>
    [TestFixture]
    public sealed class Gate : NotificationChannelFixture
    {
        [Test]
        public async Task Should_DifferOnTheKey_When_TheTwoPersonasCreate()
        {
            var lead = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Probe"), Cancellation);
            var engineer = await IntegrationBinding.CreateChannelAsync(App, World.AsEngineer, World.Banking, NotificationInputs.Slack("Probe two"), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(lead.Outcome, Is.EqualTo(Answered.Saved), "Test Lead holds integration:manage");
                Assert.That(engineer.Outcome, Is.EqualTo(Answered.Forbidden), "Test Engineer does not, or every gate test here passes without a gate");
            });
        }

        [Test]
        public async Task Should_Save_When_ATestLeadCreates()
        {
            var created = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            Assert.That(created.Outcome, Is.EqualTo(Answered.Saved));
        }

        [Test]
        public async Task Should_RefuseTheReadsAsWellAsTheWrite_When_ATestEngineerAsks()
        {
            var channel = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            var listed = await IntegrationBinding.ListChannelsAsync(App, World.AsEngineer, World.Banking, Cancellation);
            var found = await IntegrationBinding.FindChannelAsync(App, World.AsEngineer, World.Banking, channel.View.Id, Cancellation);
            var history = await IntegrationBinding.HistoryAsync(App, World.AsEngineer, World.Banking, channel.View.Id, Cancellation);
            var created = await IntegrationBinding.CreateChannelAsync(App, World.AsEngineer, World.Banking, NotificationInputs.Slack("Mine"), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(listed.Reading, Is.EqualTo(Reading.Denied), "403, not 404: the caller can see the project");
                Assert.That(found.Reading, Is.EqualTo(Reading.Denied));
                Assert.That(history.Reading, Is.EqualTo(Reading.Denied));
                Assert.That(created.Outcome, Is.EqualTo(Answered.Forbidden));
            });
        }

        [Test]
        public async Task Should_ReadTheChannelAndItsEmptyHistory_When_ATestLeadAsks()
        {
            var channel = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            var listed = await IntegrationBinding.ListChannelsAsync(App, World.AsLead, World.Banking, Cancellation);
            var history = await IntegrationBinding.HistoryAsync(App, World.AsLead, World.Banking, channel.View.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(listed.Value, Has.Count.EqualTo(1));
                Assert.That(history.Value, Is.Not.Null.And.Empty, "an empty history is an answer, not the null that means no such channel");
            });
        }

        [Test]
        public async Task Should_FindNothing_When_TheChannelIsASiblingProjects()
        {
            var channel = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            var found = await IntegrationBinding.FindChannelAsync(App, World.AsLead, World.Payments, channel.View.Id, Cancellation);

            Assert.That(found.Reading, Is.EqualTo(Reading.Allowed), "the Lead reaches Payments, so the refusal is about the row");
            Assert.That(found.Value, Is.Null);
        }

        [Test]
        public async Task Should_AnswerConflict_When_TheVersionNamedHasMovedOn()
        {
            var first = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);
            var once = await IntegrationBinding.UpdateChannelAsync(
                App, World.AsLead, World.Banking, first.View.Id, first.View.LockVersion, NotificationInputs.Rename("Once"), Cancellation);

            var twice = await IntegrationBinding.UpdateChannelAsync(
                App, World.AsLead, World.Banking, first.View.Id, first.View.LockVersion, NotificationInputs.Rename("Twice"), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(once.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(twice.Outcome, Is.EqualTo(Answered.Conflict), "two administrators do lose each other's words");
            });
        }

        [Test]
        public async Task Should_Save_When_NoVersionIsNamed()
        {
            var channel = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            var renamed = await IntegrationBinding.UpdateChannelAsync(
                App, World.AsLead, World.Banking, channel.View.Id, null, NotificationInputs.Rename("Renamed"), Cancellation);

            Assert.That(renamed.Outcome, Is.EqualTo(Answered.Saved), "no If-Match is the documented last-write-wins path");
        }

        [Test]
        public async Task Should_AnswerNotFound_When_TheProjectIsAnotherClients()
        {
            var outcome = await IntegrationBinding.CreateChannelAsync(
                App, World.AsOutsider, World.Banking, NotificationInputs.Slack("Theirs"), Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.NotFound), "404, not 403: no existence oracle");
        }
    }

    /// <summary>Write-only, encrypted, hinted.</summary>
    [TestFixture]
    public sealed class Credential : NotificationChannelFixture
    {
        [Test]
        public async Task Should_CarryAHintAndNothingReplayable_When_Created()
        {
            var created = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            Assert.That(created.Outcome, Is.EqualTo(Answered.Saved));
            Assert.Multiple(() =>
            {
                Assert.That(created.View.SecretHint, Is.EqualTo("…TaIl"));
                Assert.That(created.Body.Contains("hooks.slack.com", StringComparison.Ordinal), Is.False, "the served view carries the webhook's host");
                Assert.That(created.Body.Contains(NotificationInputs.WebhookTail, StringComparison.Ordinal), Is.False, "the served view carries the secret part");
            });
        }

        [Test]
        public async Task Should_StoreNoFragmentOfTheAddress_When_Created()
        {
            var created = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            await using var session = await SqlSession.AppInCompanyAsync(Connections, World.Acme, Cancellation);
            var stored = await session.SingleAsync<string>(
                "SELECT encode(secret, 'escape') FROM notification_channel WHERE id = @id", Cancellation, ("id", created.View.Id));
            var hint = await session.SingleAsync<string>(
                "SELECT secret_hint FROM notification_channel WHERE id = @id", Cancellation, ("id", created.View.Id));

            Assert.Multiple(() =>
            {
                Assert.That(stored.Contains("hooks.slack.com", StringComparison.Ordinal), Is.False, "this is what a stolen backup contains");
                Assert.That(stored.Contains(NotificationInputs.WebhookTail, StringComparison.Ordinal), Is.False);
                Assert.That(hint, Is.EqualTo("…TaIl"));
            });
        }

        [Test]
        public async Task Should_KeepTheStoredSecret_When_TheUpdateSendsNone()
        {
            var channel = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);

            var renamed = await IntegrationBinding.UpdateChannelAsync(
                App, World.AsLead, World.Banking, channel.View.Id, null, NotificationInputs.Rename("Release channel"), Cancellation);

            Assert.That(renamed.Outcome, Is.EqualTo(Answered.Saved));
            Assert.Multiple(() =>
            {
                Assert.That(renamed.View.Name, Is.EqualTo("Release channel"));
                Assert.That(renamed.View.SecretHint, Is.EqualTo("…TaIl"), "an edit form has no secret to send back");
            });
        }

        [Test]
        public async Task Should_Refuse_When_AWebhookChannelIsCreatedWithNoAddress()
        {
            var outcome = await IntegrationBinding.CreateChannelAsync(
                App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases", null), Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.Invalid));
        }

        [Test]
        public async Task Should_NeedRecipientsAndHoldNoSecret_When_TheChannelIsEmail()
        {
            var empty = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Email("Leads"), Cancellation);
            var saved = await IntegrationBinding.CreateChannelAsync(
                App, World.AsLead, World.Banking, NotificationInputs.Email("Leads", "lead@acme.test"), Cancellation);

            Assert.That(saved.Outcome, Is.EqualTo(Answered.Saved));
            Assert.Multiple(() =>
            {
                Assert.That(empty.Outcome, Is.EqualTo(Answered.Invalid));
                Assert.That(saved.View.Recipients, Is.EqualTo(new[] { "lead@acme.test" }));
                Assert.That(saved.View.SecretHint, Is.Null, "how an email channel and an unconfigured webhook are told apart");
            });
        }
    }

    /// <summary>Reconciled, never merged.</summary>
    [TestFixture]
    public sealed class Subscriptions : NotificationChannelFixture
    {
        [Test]
        public async Task Should_RemoveTheSubscription_When_AnEditLeavesItOut()
        {
            var channel = await IntegrationBinding.CreateChannelAsync(
                App,
                World.AsLead,
                World.Banking,
                NotificationInputs.Slack(
                    "Everything",
                    NotificationInputs.Webhook,
                    NotificationInputs.Subscription(NotificationEventType.Execution_run_completed, 0),
                    NotificationInputs.Subscription(NotificationEventType.Work_item_assigned, 0)),
                Cancellation);

            var narrowed = await IntegrationBinding.UpdateChannelAsync(
                App,
                World.AsLead,
                World.Banking,
                channel.View.Id,
                null,
                NotificationInputs.Slack("Runs only", null, NotificationInputs.Subscription(NotificationEventType.Execution_run_completed, 3)),
                Cancellation);

            Assert.That(narrowed.Outcome, Is.EqualTo(Answered.Saved));
            Assert.Multiple(() =>
            {
                Assert.That(
                    narrowed.View.Subscriptions.Select(subscription => subscription.EventType),
                    Is.EqualTo(new[] { NotificationEventType.Execution_run_completed }));
                Assert.That(narrowed.View.Subscriptions.Select(subscription => subscription.MinFailures), Is.EqualTo(new[] { 3 }));
            });
        }

        [Test]
        public async Task Should_Refuse_When_TheEventIsOneNothingRecords()
        {
            var outcome = await IntegrationBinding.CreateChannelWithEventTypeAsync(
                App, World.AsLead, World.Banking, NotificationInputs.Slack("Wishful", NotificationInputs.Webhook), "work.defect_created", Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.Invalid), "silence is the one outcome an administrator cannot debug");
        }
    }

    /// <summary>Row-level security on the three tables, in both spellings of "no company".</summary>
    [TestFixture]
    public sealed class Isolation : NotificationChannelFixture
    {
        [Test]
        public async Task Should_ShowEachClientItsOwnRowsOnly_When_BothHoldTheSameChannel()
        {
            var acme = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);
            var umbra = await IntegrationBinding.CreateChannelAsync(
                App, World.AsOutsider, World.UmbraBanking, NotificationInputs.Slack("Releases"), Cancellation);
            await Seed.NotificationDeliveryAsync(World.Acme, acme.View.Id, OutboxEvents.RunCompleted, Cancellation);

            await using var acmeSession = await Connections.OpenAppInCompanyAsync(World.Acme, Cancellation);
            await using var umbraSession = await Connections.OpenAppInCompanyAsync(World.Umbra, Cancellation);
            var acmeSees = new[]
            {
                await TenancyProbe.CountRowsAsync(acmeSession, "notification_channel", Cancellation),
                await TenancyProbe.CountRowsAsync(acmeSession, "notification_subscription", Cancellation),
                await TenancyProbe.CountRowsAsync(acmeSession, "notification_delivery", Cancellation),
            };
            var umbraSees = new[]
            {
                await TenancyProbe.CountRowsAsync(umbraSession, "notification_channel", Cancellation),
                await TenancyProbe.CountRowsAsync(umbraSession, "notification_subscription", Cancellation),
                await TenancyProbe.CountRowsAsync(umbraSession, "notification_delivery", Cancellation),
            };
            var exist = await Probe.CountCompanyRowsAsSuperuserAsync("notification_channel", World.Acme, Cancellation)
                + await Probe.CountCompanyRowsAsSuperuserAsync("notification_channel", World.Umbra, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(umbra.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(acmeSees, Is.EqualTo(new long[] { 1, 1, 1 }));
                Assert.That(umbraSees, Is.EqualTo(new long[] { 1, 1, 0 }));
                Assert.That(exist, Is.EqualTo(2), "ground truth: both rows exist and each client sees one");
            });
        }

        [Test]
        public async Task Should_SeeNothing_When_TheSessionHasNoCompany()
        {
            var created = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);
            await Seed.NotificationDeliveryAsync(World.Acme, created.View.Id, OutboxEvents.RunCompleted, Cancellation);

            await using var fresh = await Connections.OpenAppAsync(Cancellation);
            await using var recycled = await Connections.OpenAppRecycledAfterCompanyAsync(World.Acme, Cancellation);
            var neverSet = new[]
            {
                await TenancyProbe.CountRowsAsync(fresh, "notification_channel", Cancellation),
                await TenancyProbe.CountRowsAsync(fresh, "notification_subscription", Cancellation),
                await TenancyProbe.CountRowsAsync(fresh, "notification_delivery", Cancellation),
            };
            var reset = new[]
            {
                await TenancyProbe.CountRowsAsync(recycled, "notification_channel", Cancellation),
                await TenancyProbe.CountRowsAsync(recycled, "notification_subscription", Cancellation),
                await TenancyProbe.CountRowsAsync(recycled, "notification_delivery", Cancellation),
            };

            Assert.Multiple(() =>
            {
                Assert.That(created.Outcome, Is.EqualTo(Answered.Saved));
                Assert.That(neverSet, Is.EqualTo(new long[] { 0, 0, 0 }), "app.current_company never set");
                Assert.That(reset, Is.EqualTo(new long[] { 0, 0, 0 }), "app.current_company reset to '', as on a recycled connection");
            });
        }

        [Test]
        public async Task Should_TakeItsSubscriptionsAndHistory_When_AChannelIsDeleted()
        {
            var channel = await IntegrationBinding.CreateChannelAsync(App, World.AsLead, World.Banking, NotificationInputs.Slack("Releases"), Cancellation);
            await Seed.NotificationDeliveryAsync(World.Acme, channel.View.Id, OutboxEvents.RunCompleted, Cancellation);

            var deleted = await IntegrationBinding.DeleteChannelAsync(App, World.AsLead, World.Banking, channel.View.Id, Cancellation);

            var left = new[]
            {
                await Probe.CountCompanyRowsAsSuperuserAsync("notification_channel", World.Acme, Cancellation),
                await Probe.CountCompanyRowsAsSuperuserAsync("notification_subscription", World.Acme, Cancellation),
                await Probe.CountCompanyRowsAsSuperuserAsync("notification_delivery", World.Acme, Cancellation),
            };
            Assert.Multiple(() =>
            {
                Assert.That(deleted.Outcome, Is.EqualTo(Answered.Deleted));
                Assert.That(left, Is.EqualTo(new long[] { 0, 0, 0 }), "a history naming a credential nobody can rotate is no record");
            });
        }
    }
}
