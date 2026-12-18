using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// What the gate, validation, lifecycle and cross-company fixtures of <see cref="RunScheduleEndpointTests"/> stand on:
/// <see cref="ScheduleSeeder"/>'s two fresh companies and a session per persona.
/// </summary>
[Category("BothBackends")]
public abstract class RunScheduleFixture : BothBackendsTest
{
    protected ScheduleWorld World { get; private set; } = null!;

    protected string Lead { get; private set; } = string.Empty;

    protected string Engineer { get; private set; } = string.Empty;

    protected string Viewer { get; private set; } = string.Empty;

    protected string Outsider { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheSchedules()
    {
        World = await new ScheduleSeeder(Seed).SeedAsync(Api, IssuedSessionAsync, Cancellation);
        Lead = await IssuedSessionAsync(World.Lead, World.Acme);
        Engineer = await IssuedSessionAsync(World.Engineer, World.Acme);
        Viewer = await IssuedSessionAsync(World.Viewer, World.Acme);
        Outsider = await IssuedSessionAsync(World.Outsider, World.Umbra);
    }

    /// <summary>The lead's schedule on <c>Banking</c>, which must answer <c>201</c>.</summary>
    protected Task<RunSchedule> CreatedAsync(CaseBody body) =>
        Api.RunSchedules(Lead).CreateAsync(World.Banking, body, Cancellation);
}

/// <summary>
/// <c>/projects/{projectId}/run-schedules</c> — the CRUD surface. Ported from
/// <c>backend/src/test/java/com/tcms/execution/RunScheduleEndpointTest.java</c>, one nested fixture per Java nested class (its
/// <c>Tenancy</c> is <see cref="CrossCompany"/>).
/// </summary>
/// <remarks>
/// <para>What the Java class caught: an expression the poller cannot read being stored; a schedule with no scope; an assignee of
/// another company accepted; a schedule id of another company answering <c>403</c>; and a delete taking the runs with it.</para>
/// <para>Differs from the Java class: each test seeds two fresh companies; a test that needs Umbra's schedule creates it, where the
/// Java set-up did; and an anonymous <c>401</c> per operation is added.</para>
/// </remarks>
public static class RunScheduleEndpointTests
{
    /// <summary><c>run:create</c>, held by every role except Viewer.</summary>
    public sealed class Gate : RunScheduleFixture
    {
        [Test]
        public async Task Should_Answer201WithAFutureNextFire_When_ALeadCreatesASchedule()
        {
            var response = await Api.RunSchedules(Lead)
                .CreateRawAsync(World.Banking, ScheduleBodies.Weekdays("Nightly smoke", World.SmokeSuite), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var created = ApiClient.Deserialize<RunSchedule>(response);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Header(response, "Location"), Does.Contain("/run-schedules/"), "Location");
                Assert.That(created.Name, Is.EqualTo("Nightly smoke"), "name");
                Assert.That(created.Enabled, Is.True, "enabled");
                Assert.That(created.CreatedBy, Is.EqualTo(World.Lead), "createdBy");
                Assert.That(created.CreatedByName, Is.EqualTo("L. Lead of Acme"), "createdByName");
                Assert.That(
                    new ServedJson(ApiClient.Body(response)).NullNames(),
                    Is.SupersetOf(new[] { "lastFiredAt", "lastFireError" }),
                    "served as null");
                Assert.That(created.NextFireAt, Is.GreaterThan(TargetNow), "nextFireAt is ahead, not already due");
            });
        }

        [Test]
        public async Task Should_Answer201_When_ATestEngineerCreatesASchedule()
        {
            var response = await Api.RunSchedules(Engineer)
                .CreateRawAsync(World.Banking, ScheduleBodies.Weekdays("Engineer's", World.SmokeSuite), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        }

        [Test]
        public async Task Should_Answer403NamingNoKeyAndStoreNothing_When_AViewerCreates()
        {
            var refused = await Api.RunSchedules(Viewer)
                .CreateRawAsync(World.Banking, ScheduleBodies.Weekdays("Viewer's", World.SmokeSuite), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.Body(refused), Does.Not.Contain("run:create"), "the refusal names no permission key");
                Assert.That(await ScheduleRows.ScheduleCountAsync(World.Acme, World.Banking, Cancellation), Is.Zero, "schedules");
            });
        }

        [Test]
        public async Task Should_ServeTheList_When_AViewerReadsIt()
        {
            await CreatedAsync(ScheduleBodies.Weekdays("Nightly smoke", World.SmokeSuite));

            var listed = await Api.RunSchedules(Viewer).ListAsync(World.Banking, Cancellation);

            Assert.That(listed, Has.Count.EqualTo(1));
        }
    }

    /// <summary>Every refusal keyed to the field the caller can act on.</summary>
    public sealed class Validation : RunScheduleFixture
    {
        [TestCase("every monday please", TestName = "Should_Answer400OnCronExpressionAndStoreNothing_When_ItCannotBeParsed")]
        [TestCase("0 7 * * MON-FRI", TestName = "Should_Answer400OnCronExpressionAndStoreNothing_When_ItHasFiveFields")]
        public async Task Should_Answer400OnCronExpressionAndStoreNothing(string cronExpression)
        {
            var body = ScheduleBodies.Schedule("Nightly", cronExpression, ScheduleBodies.Sofia, ScheduleBodies.Suites(World.SmokeSuite));

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.ErrorFields(refused), Does.Contain("cronExpression"));
                Assert.That(await ScheduleRows.ScheduleCountAsync(World.Acme, World.Banking, Cancellation), Is.Zero, "schedules");
            });
        }

        [Test]
        public async Task Should_Answer400OnZoneIdAlone_When_TheZoneIsUnknown()
        {
            var body = ScheduleBodies.Schedule(
                "Nightly", ScheduleBodies.WeekdayMorning, "Europe/Sofiaa", ScheduleBodies.Suites(World.SmokeSuite));

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "zoneId" }));
        }

        [Test]
        public async Task Should_Answer400OnScopeAndStoreNothing_When_EveryArmIsEmpty()
        {
            var body = ScheduleBodies.Schedule("Nightly", ScheduleBodies.WeekdayMorning, ScheduleBodies.Sofia, ScheduleBodies.Suites());

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.ErrorFields(refused), Does.Contain("scope"));
                Assert.That(await ScheduleRows.ScheduleCountAsync(World.Acme, World.Banking, Cancellation), Is.Zero, "schedules");
            });
        }

        [Test]
        public async Task Should_Answer400OnScope_When_TheOnlyArmIsABlankTag()
        {
            var body = ScheduleBodies.Schedule("Nightly", ScheduleBodies.WeekdayMorning, ScheduleBodies.Sofia, ScheduleBodies.Tags("   "));

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("scope"));
        }

        [Test]
        public async Task Should_Answer400OnAssigneeAndStoreNothing_When_TheAssigneeIsOfAnotherCompany()
        {
            var body = ScheduleBodies.Weekdays("Nightly", World.SmokeSuite).With("assigneeId", World.Outsider);

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.ErrorFields(refused), Does.Contain("assigneeId"));
                Assert.That(await ScheduleRows.ScheduleCountAsync(World.Acme, World.Banking, Cancellation), Is.Zero, "schedules");
            });
        }

        [Test]
        public async Task Should_Answer400OnConfigurationId_When_TheConfigurationIsNotTheProjects()
        {
            var body = ScheduleBodies.Weekdays("Nightly", World.SmokeSuite).With("configurationId", Ids.NewId());

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("configurationId"));
        }

        /// <summary>A schedule is evaluated over months: a suite deleted since is a night's fire error, not a refused edit.</summary>
        [Test]
        public async Task Should_AcceptTheSchedule_When_ASuiteIdNamesNothingLive()
        {
            var absent = Ids.NewId();

            var created = await CreatedAsync(ScheduleBodies.Weekdays("Nightly", absent));

            Assert.That(created.Scope.SuiteIds, Is.EqualTo(new[] { absent }));
        }

        [Test]
        public async Task Should_Answer400OnName_When_TheNameIsOverTheCap()
        {
            var body = ScheduleBodies.Weekdays(new string('N', 201), World.SmokeSuite);

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
        }

        [Test]
        public async Task Should_CollectEveryFault_When_SeveralFieldsAreWrong()
        {
            var body = ScheduleBodies.Schedule("  ", "nonsense", "Nowhere/AtAll", ScheduleBodies.Suites());

            var refused = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Is.EquivalentTo(new[] { "name", "cronExpression", "zoneId", "scope" }));
        }
    }

    /// <summary>Reading, replacing and deleting.</summary>
    public sealed class Lifecycle : RunScheduleFixture
    {
        [Test]
        public async Task Should_RoundTripAllFourScopeArms_When_TheScheduleIsRead()
        {
            var scope = ScheduleBodies.Scope([World.SmokeCase], [World.SmokeSuite], ["smoke", "regression"]);
            var created = await CreatedAsync(
                ScheduleBodies.Schedule("Everything", ScheduleBodies.WeekdayMorning, ScheduleBodies.Sofia, scope));

            var read = await Api.RunSchedules(Lead).GetAsync(World.Banking, created.Id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(read.Scope.PlanId, Is.Null, "planId");
                Assert.That(read.Scope.CaseIds, Is.EqualTo(new[] { World.SmokeCase }), "caseIds");
                Assert.That(read.Scope.SuiteIds, Is.EqualTo(new[] { World.SmokeSuite }), "suiteIds");
                Assert.That(read.Scope.Tags, Is.EqualTo(new[] { "smoke", "regression" }), "tags");
            });
        }

        [Test]
        public async Task Should_ClearTheAssignee_When_AReplacementOmitsIt()
        {
            var schedules = Api.RunSchedules(Lead);
            var created = await CreatedAsync(
                ScheduleBodies.Weekdays("Nightly", World.SmokeSuite).With("assigneeId", World.Engineer));
            Assert.That(created.AssigneeId, Is.EqualTo(World.Engineer), "the arrangement assigns it");

            var replaced = await schedules.ReplaceAsync(
                World.Banking, created.Id, ScheduleBodies.Weekdays("Nightly", World.SmokeSuite), Cancellation);

            Assert.That(replaced.AssigneeId, Is.Null, "the body states the whole schedule");
        }

        [Test]
        public async Task Should_RecomputeNextFire_When_TheExpressionChanges()
        {
            var smoke = ScheduleBodies.Suites(World.SmokeSuite);
            var created = await CreatedAsync(ScheduleBodies.Schedule("Nightly", "0 0 3 1 1 *", "UTC", smoke));

            var replaced = await Api.RunSchedules(Lead).ReplaceAsync(
                World.Banking, created.Id, ScheduleBodies.Schedule("Nightly", "0 * * * * *", "UTC", smoke), Cancellation);

            Assert.That(replaced.NextFireAt, Is.LessThan(created.NextFireAt!.Value), "the new cadence takes effect now");
        }

        [Test]
        public async Task Should_KeepTheNextFireTime_When_TheScheduleIsDisabled()
        {
            var created = await CreatedAsync(ScheduleBodies.Weekdays("Nightly", World.SmokeSuite));

            var replaced = await Api.RunSchedules(Lead).ReplaceAsync(
                World.Banking, created.Id, ScheduleBodies.Weekdays("Nightly", World.SmokeSuite).With("enabled", false), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(replaced.Enabled, Is.False, "enabled");
                Assert.That(replaced.NextFireAt, Is.Not.Null, "pausing is not deleting");
            });
        }

        /// <summary>The 30th of February: a six-field cron has no year, so an impossible day is the only cadence with nothing left.</summary>
        [Test]
        public async Task Should_Answer201WithANullNextFire_When_TheExpressionNeverFires()
        {
            var body = ScheduleBodies.Schedule("Never again", "0 0 3 30 2 *", "UTC", ScheduleBodies.Suites(World.SmokeSuite));

            var response = await Api.RunSchedules(Lead).CreateRawAsync(World.Banking, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(new ServedJson(ApiClient.Body(response)).NullNames(), Does.Contain("nextFireAt"), "served as null");
        }

        [Test]
        public async Task Should_OrderTheListByName_When_SchedulesWereCreatedOutOfOrder()
        {
            await CreatedAsync(ScheduleBodies.Weekdays("Zulu", World.SmokeSuite));
            await CreatedAsync(ScheduleBodies.Weekdays("Alpha", World.SmokeSuite));

            var listed = await Api.RunSchedules(Lead).ListAsync(World.Banking, Cancellation);

            Assert.That(listed.Select(schedule => schedule.Name), Is.EqualTo(new[] { "Alpha", "Zulu" }));
        }

        [Test]
        public async Task Should_LeaveTheRunAlive_When_ItsScheduleIsDeleted()
        {
            var created = await CreatedAsync(ScheduleBodies.Weekdays("Nightly", World.SmokeSuite));
            var runId = await ScheduleSeeder.HandMadeRunAsync(Api, Lead, World.Banking, World.SmokeCase, Cancellation);
            await Seed.ScheduleLastRunAsync(World.Acme, created.Id, runId, Cancellation);

            var deleted = await Api.RunSchedules(Lead).DeleteRawAsync(World.Banking, created.Id, Cancellation);

            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
            var runs = await ScheduleRows.LiveRunsAsync(World.Acme, Cancellation);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.ScheduleCountAsync(World.Acme, World.Banking, Cancellation), Is.Zero, "schedules");
                Assert.That(runs.Select(run => run.Id), Is.EqualTo(new[] { runId }), "the run outlives the schedule");
            });
        }

        [Test]
        public async Task Should_AuditTheCreateAndTheDelete_When_AScheduleIsDeleted()
        {
            var created = await CreatedAsync(ScheduleBodies.Weekdays("Nightly", World.SmokeSuite));

            var deleted = await Api.RunSchedules(Lead).DeleteRawAsync(World.Banking, created.Id, Cancellation);

            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(
                    await Access.AuditRowsAsync(World.Acme, "run_schedule.created", Cancellation), Has.Count.EqualTo(1), "created");
                Assert.That(
                    await Access.AuditRowsAsync(World.Acme, "run_schedule.deleted", Cancellation), Has.Count.EqualTo(1), "deleted");
            });
        }
    }

    /// <summary>An id is never an existence oracle.</summary>
    public sealed class CrossCompany : RunScheduleFixture
    {
        private Guid umbraSchedule;

        [SetUp]
        public async Task CreateUmbrasSchedule()
        {
            var created = await Api.RunSchedules(Outsider).CreateAsync(
                World.UmbraBanking, ScheduleBodies.Weekdays("Umbra nightly", World.UmbraSuite), Cancellation);
            umbraSchedule = created.Id;
        }

        [Test]
        public async Task Should_Answer404WithNoBody_When_AnotherCompanysScheduleIsRead()
        {
            var refused = await Api.RunSchedules(Lead).GetRawAsync(World.Banking, umbraSchedule, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "403 would confirm the id names something");
                Assert.That(ApiClient.Body(refused), Is.Empty, "bodiless");
            });
        }

        [Test]
        public async Task Should_Answer404_When_AnOutsiderListsTheProject()
        {
            var refused = await Api.RunSchedules(Outsider).ListRawAsync(World.Banking, Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_ListOnlyTheCompanysSchedules_When_BothCompaniesHaveOne()
        {
            await CreatedAsync(ScheduleBodies.Weekdays("Nightly smoke", World.SmokeSuite));

            var listed = await Api.RunSchedules(Lead).ListAsync(World.Banking, Cancellation);

            Assert.That(listed.Select(schedule => schedule.Name), Is.EqualTo(new[] { "Nightly smoke" }));
        }

        [Test]
        public async Task Should_Answer404_When_AnotherCompanysScheduleIsReplaced()
        {
            var refused = await Api.RunSchedules(Lead).ReplaceRawAsync(
                World.Banking, umbraSchedule, ScheduleBodies.Weekdays("Stolen", World.SmokeSuite), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }
    }

    /// <summary>No token, no answer: nothing is seeded, so nothing but the refusal is reached.</summary>
    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        [Test]
        public async Task Should_Answer401_When_TheSchedulesAreListedAnonymously()
        {
            var response = await Api.RunSchedules(string.Empty).ListRawAsync(Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AScheduleIsReadAnonymously()
        {
            var response = await Api.RunSchedules(string.Empty).GetRawAsync(Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AScheduleIsCreatedAnonymously()
        {
            var response = await Api.RunSchedules(string.Empty)
                .CreateRawAsync(Ids.NewId(), ScheduleBodies.Weekdays("Nightly", Ids.NewId()), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AScheduleIsReplacedAnonymously()
        {
            var response = await Api.RunSchedules(string.Empty)
                .ReplaceRawAsync(Ids.NewId(), Ids.NewId(), ScheduleBodies.Weekdays("Nightly", Ids.NewId()), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AScheduleIsDeletedAnonymously()
        {
            var response = await Api.RunSchedules(string.Empty).DeleteRawAsync(Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
