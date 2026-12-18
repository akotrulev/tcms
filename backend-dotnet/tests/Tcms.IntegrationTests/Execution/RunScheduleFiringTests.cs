using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// What the fixtures of <see cref="RunScheduleFiringTests"/> stand on: <see cref="ScheduleSeeder"/>'s firing world, the owner and
/// auditor sessions, and a schedule made through the real endpoint.
/// </summary>
public abstract class RunScheduleFiringFixture : BothBackendsTest
{
    protected FiringWorld World { get; private set; } = null!;

    protected string Owner { get; private set; } = string.Empty;

    protected string Auditor { get; private set; } = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        World = await new ScheduleSeeder(Seed).SeedFiringAsync(Api, IssuedSessionAsync, Cancellation);
        Owner = await IssuedSessionAsync(World.Owner, World.Company);
        Auditor = await IssuedSessionAsync(World.Auditor, World.Company);
    }

    /// <summary>The one <c>run.created</c> event of the project, as the audit trail serves it.</summary>
    protected async Task<IReadOnlyList<AuditEvent>> RunCreatedTrailAsync() =>
        (await Api.AuditEvents(Auditor).ProjectTrailAsync(World.Banking, new AuditTrailQuery(Action: "run.created"), Cancellation)).Items;

    /// <summary>A UTC schedule every night at 03:00, scoped by one tag, through <c>POST /run-schedules</c>.</summary>
    protected async Task<Guid> ScheduleAsync(string name, string tag)
    {
        var body = ScheduleBodies.Schedule(name, ScheduleBodies.Nightly, "UTC", ScheduleBodies.Tags(tag));
        return (await Api.RunSchedules(Owner).CreateAsync(World.Banking, body, Cancellation)).Id;
    }

    /// <summary>Backdates the slot by <paramref name="ago"/>, to the millisecond, and returns it.</summary>
    protected async Task<DateTimeOffset> DueSinceAsync(Guid schedule, TimeSpan ago)
    {
        var slot = DateTimeOffset.FromUnixTimeMilliseconds((TargetNow - ago).ToUnixTimeMilliseconds());
        await Seed.ScheduleNextFireAtAsync(World.Company, schedule, slot, Cancellation);
        return slot;
    }

    protected Task<StoredSchedule> StoredAsync(Guid schedule) => ScheduleRows.ScheduleAsync(World.Company, schedule, Cancellation);

    protected Task<long> ExecutionCountAsync() => RunRows.ExecutionCountAsync(World.Company, Cancellation);
}

/// <summary>
/// What happens when a schedule fires. Ported from
/// <c>backend/src/test/java/com/tcms/execution/RunScheduleFiringTest.java</c>. The firing is driven directly, as the Java drove its
/// service, through <see cref="Tcms.Execution.IRunScheduleFiring"/>; the hand-made run is HTTP and runs on both backends.
/// </summary>
/// <remarks>
/// <para>What the Java class caught: a scheduled run attributed to a person; a fire into an archived project; two checklists for one
/// slot; a failed fire that never advances; and a missed slot caught up on restart.</para>
/// <para>Differs from the Java class: each test seeds a fresh company, and the due read "with no company" is the .NET instance
/// scope (a scope with no company at all throws before any read).</para>
/// </remarks>
public static class RunScheduleFiringTests
{
    /// <summary>The contrast that makes "a scheduled row names nobody" a claim about scheduled runs.</summary>
    [Category("BothBackends")]
    public sealed class HandMadeRuns : RunScheduleFiringFixture
    {
        [Test]
        public async Task Should_NameTheCreator_When_ARunIsMadeByHand()
        {
            await ScheduleSeeder.HandMadeRunAsync(Api, Owner, World.Banking, World.SmokeCase, Cancellation);

            var rows = await Access.AuditRowsAsync(World.Company, "run.created", Cancellation);
            var trail = await RunCreatedTrailAsync();
            Assert.That(rows, Has.Count.EqualTo(1), "run.created rows");
            Assert.That(trail, Has.Count.EqualTo(1), "served rows");
            Assert.Multiple(() =>
            {
                Assert.That(rows[0].ActorUserId, Is.EqualTo(World.Owner), "actor_user_id");
                Assert.That(trail[0].ActorUserName, Is.EqualTo("O. Owner"), "actorUserName");
            });
        }
    }

    /// <summary>The fire itself: no actor, no catch-up, no second checklist, and every refusal recorded.</summary>
    [Category("DotnetOnly")]
    public sealed class Firing : RunScheduleFiringFixture
    {
        private ScheduleFiringFlow firing = null!;

        [OneTimeSetUp]
        public void BindToTheDotnetTarget()
        {
            if (!Suite.Target.IsDotnet)
            {
                Assert.Ignore("DotnetOnly: drives IRunScheduleFiring in the .NET host (plan 028 D4).");
            }

            firing = new ScheduleFiringFlow(Suite.App!);
        }

        [Test]
        public async Task Should_CreateAScheduledRunWithNoCreator_When_ADueScheduleFires()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            var runs = await ScheduleRows.LiveRunsAsync(World.Company, Cancellation);
            Assert.That(runs, Has.Count.EqualTo(1), "runs");
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(runs[0].Source, Is.EqualTo("SCHEDULED"), "source");
                Assert.That(runs[0].CreatedBy, Is.Null, "the owner is the authority, not the actor");
                Assert.That(runs[0].Name, Does.StartWith("Nightly smoke — "), "name");
                Assert.That(await ExecutionCountAsync(), Is.EqualTo(1), "executions");
            });
        }

        [Test]
        public async Task Should_NameNobodyOnTheAuditRow_When_ADueScheduleFires()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            var rows = await Access.AuditRowsAsync(World.Company, "run.created", Cancellation);
            var trail = await RunCreatedTrailAsync();
            Assert.That(rows, Has.Count.EqualTo(1), "run.created rows");
            Assert.That(trail, Has.Count.EqualTo(1), "served rows");
            Assert.Multiple(() =>
            {
                Assert.That(rows[0].ActorUserId, Is.Null, "actor_user_id");
                Assert.That(rows[0].ActorTokenId, Is.Null, "actor_token_id");
                Assert.That(trail[0].ActorUserId, Is.Null, "actorUserId");
                Assert.That(trail[0].ActorUserName, Is.Null, "actorUserName");
                Assert.That(trail[0].ActorTokenId, Is.Null, "actorTokenId");
                Assert.That(trail[0].ActorTokenName, Is.Null, "actorTokenName");
            });
        }

        [Test]
        public async Task Should_ResolveTheScopeAgain_When_TheScheduleFiresForALaterSlot()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(10));
            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);
            Assert.That(await ExecutionCountAsync(), Is.EqualTo(1), "the first run's checklist");
            var second = await new PlanFlow(Api, Cancellation)
                .CaseAsync(Owner, World.Banking, World.SmokeSuite, "Sign in with an expired card");
            await Seed.CaseTagAsync(World.Company, second, "smoke", Cancellation);
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Has.Count.EqualTo(2), "runs");
                Assert.That(await ExecutionCountAsync(), Is.EqualTo(3), "one, then two");
            });
        }

        [Test]
        public async Task Should_MakeNoSecondChecklist_When_OneSlotFiresTwice()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            var slot = await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));
            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);
            await Seed.ScheduleNextFireAtAsync(World.Company, schedule, slot, Cancellation);

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Has.Count.EqualTo(1), "runs");
                Assert.That(await ExecutionCountAsync(), Is.EqualTo(1), "executions");
                Assert.That((await StoredAsync(schedule)).LastFireError, Is.Null, "a replay is not an error");
            });
        }

        [Test]
        public async Task Should_FireOnceAndMoveAhead_When_AWeekOfSlotsWasMissed()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromDays(7));
            var now = TargetNow;

            await firing.FireAsync(World.Company, schedule, now, Cancellation);

            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Has.Count.EqualTo(1), "runs");
                Assert.That((await StoredAsync(schedule)).NextFireAt, Is.GreaterThan(now), "from the moment of firing");
            });
        }

        [Test]
        public async Task Should_NotBeDue_When_TheScheduleIsDisabled()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));
            await Seed.ScheduleDisabledAsync(World.Company, schedule, Cancellation);

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Is.Empty, "runs");
                Assert.That(await firing.DueAsync(World.Company, TargetNow, Cancellation), Is.Empty, "due");
            });
        }

        [Test]
        public async Task Should_RecordTheReasonAndAdvance_When_TheProjectIsArchived()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));
            await Seed.ProjectArchivedAsync(World.Company, World.Banking, true, Cancellation);
            var now = TargetNow;

            await firing.FireAsync(World.Company, schedule, now, Cancellation);

            var stored = await StoredAsync(schedule);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Is.Empty, "runs");
                Assert.That(stored.LastFireError, Does.Contain("archived"), "lastFireError");
                Assert.That(stored.NextFireAt, Is.GreaterThan(now), "nextFireAt");
            });
        }

        /// <summary>Demoted rather than removed: a Viewer still sees the project, so the refusal is about the grant.</summary>
        [Test]
        public async Task Should_RecordTheLostGrant_When_TheOwnerBecameAViewer()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));
            await Seed.ProjectRoleChangedAsync(World.Company, World.Owner, World.Banking, RoleIds.Viewer, Cancellation);

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Is.Empty, "runs");
                Assert.That((await StoredAsync(schedule)).LastFireError, Does.Contain("permission to create runs"), "lastFireError");
            });
        }

        [Test]
        public async Task Should_AdvanceEveryTime_When_TheFireKeepsFailing()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await Seed.ProjectArchivedAsync(World.Company, World.Banking, true, Cancellation);
            var firstSlot = await DueSinceAsync(schedule, TimeSpan.FromMinutes(10));
            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);
            var afterFirst = (await StoredAsync(schedule)).NextFireAt;
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));
            var now = TargetNow;

            await firing.FireAsync(World.Company, schedule, now, Cancellation);

            var afterSecond = (await StoredAsync(schedule)).NextFireAt;
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(afterFirst, Is.GreaterThan(firstSlot), "after the first failure");
                Assert.That(afterSecond, Is.GreaterThan(now), "after the second");
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Is.Empty, "runs");
            });
        }

        [Test]
        public async Task Should_RecordAFireError_When_TheScopeResolvesToNothing()
        {
            var schedule = await ScheduleAsync("Nightly nothing", "no-such-tag");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));
            var now = TargetNow;

            await firing.FireAsync(World.Company, schedule, now, Cancellation);

            var stored = await StoredAsync(schedule);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await ScheduleRows.LiveRunsAsync(World.Company, Cancellation), Is.Empty, "no empty run");
                Assert.That(stored.LastFireError, Is.Not.Null, "lastFireError");
                Assert.That(stored.NextFireAt, Is.GreaterThan(now), "nextFireAt");
            });
        }

        [Test]
        public async Task Should_ClearTheError_When_ALaterFireSucceeds()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await Seed.ProjectArchivedAsync(World.Company, World.Banking, true, Cancellation);
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(10));
            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);
            Assert.That((await StoredAsync(schedule)).LastFireError, Is.Not.Null, "the arrangement fails once");
            await Seed.ProjectArchivedAsync(World.Company, World.Banking, false, Cancellation);
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            var stored = await StoredAsync(schedule);
            Assert.Multiple(() =>
            {
                Assert.That(stored.LastFireError, Is.Null, "lastFireError");
                Assert.That(stored.LastRunId, Is.Not.Null, "lastRunId");
                Assert.That(stored.LastFiredAt, Is.Not.Null, "lastFiredAt");
            });
        }

        [Test]
        public async Task Should_LeaveLastFiredAtUnset_When_TheFireFails()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await Seed.ProjectArchivedAsync(World.Company, World.Banking, true, Cancellation);
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            var stored = await StoredAsync(schedule);
            Assert.Multiple(() =>
            {
                Assert.That(stored.LastFireError, Is.Not.Null, "the fire did fail");
                Assert.That(stored.LastFiredAt, Is.Null, "no run happened");
            });
        }

        [Test]
        public async Task Should_RecordTheSchedulesOwnScopeOnTheRun_When_ItFires()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));

            await firing.FireAsync(World.Company, schedule, TargetNow, Cancellation);

            var runs = await ScheduleRows.LiveRunsAsync(World.Company, Cancellation);
            Assert.That(runs, Has.Count.EqualTo(1), "runs");
            Assert.That(runs[0].ScopeRequest, Is.EqualTo((await StoredAsync(schedule)).ScopeRequest));
        }

        [Test]
        public async Task Should_FindTheDueScheduleOnlyInItsCompany_When_TheDueReadRuns()
        {
            var schedule = await ScheduleAsync("Nightly smoke", "smoke");
            await DueSinceAsync(schedule, TimeSpan.FromMinutes(1));

            var inTheCompany = await firing.DueAsync(World.Company, TargetNow, Cancellation);
            var withNoCompany = await firing.DueInTheInstanceScopeAsync(TargetNow, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(inTheCompany, Is.EqualTo(new[] { schedule }), "with the company set");
                Assert.That(withNoCompany, Is.Empty, "with none, it fails closed");
            });
        }
    }
}
