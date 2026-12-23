using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Packs;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Acceptance.Testing;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Runbooks;

/// <summary>
/// The base of Q2's tests (plan 045): plan 044's <see cref="PackEntryTest"/>, so stack <c>Backend</c> with its open release <c>2.4.0</c>, the
/// areas <c>Checkout</c>, <c>Payments</c> and <c>Search</c>, a release cut through <c>cutRelease</c> and the sheet's operations. TD2's
/// <c>Nora</c>, a second Member, is the tester; <c>Mara</c> is <see cref="StacksWorld.Manager"/> and <c>Milo</c> is
/// <see cref="StacksWorld.Member"/>.
/// </summary>
public abstract class RunStartTest : PackEntryTest
{
    private StackActor? nora;
    private StackActor? noraAssistant;

    protected StackActor Nora => nora ?? throw new InvalidOperationException("The tester is not seeded.");

    protected StackActor NoraAssistant => noraAssistant ?? throw new InvalidOperationException("The tester is not seeded.");

    protected RunStartClient ManagerRuns => RunsAs(World.Manager);

    protected RunStartClient MemberRuns => RunsAs(World.Member);

    protected RunStartClient NoraRuns => RunsAs(Nora);

    protected RunStartClient NoraAssistantRuns => RunsAs(NoraAssistant);

    protected static MediaProbe Media => new(Suite.OwnerConnectionString);

    [SetUp]
    public async Task SeedTheTesterAsync()
    {
        var id = await Seed.TrackerMemberAsync(
            World.Company, "Nora Tester", RoleIds.Member, [World.Project, World.OtherProject], Cancellation);
        var session = await IssuedSessionAsync(id, World.Company);
        var assistant = await Api.Assistants(session).ConnectAsync(
            new AssistantInput("nora-bot", World.Project), HttpStatusCode.Created, Cancellation);
        nora = new StackActor(id, session);
        noraAssistant = new StackActor(id, assistant.Secret);
    }

    protected RunStartClient RunsAs(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new RunStartClient(Api, actor.Token);
    }

    /// <summary>A Done task of <c>Payments</c> for each title, cut by the Manager, each with the two-line sheet entry; their keys.</summary>
    protected async Task<IReadOnlyList<string>> RunStartCutAsync(params string[] titles)
    {
        var keys = await PackEntryCutAsync(titles);
        foreach (var key in keys)
        {
            await RunStartSheetAsync(key);
        }

        return keys;
    }

    /// <summary>The Manager writes the issue's two-line sheet entry.</summary>
    protected Task RunStartSheetAsync(string key) =>
        ManagerPacks.SaveAsync(Release, key, PackEntryBodies.Entry(RunStartBodies.Sheet), Cancellation);

    /// <summary>A test the Manager adds to the runbook of <paramref name="areaId"/>, <c>Payments</c>'s unless another is named.</summary>
    protected Task<RunbookTest> RunStartRunbookTestAsync(string title, CaseBody? body = null, Guid? areaId = null) =>
        ManagerRuns.AddTestAsync(
            World.Project, areaId ?? Payments, body ?? RunStartBodies.Test(title, $"{title}."), Cancellation);

    /// <summary>A run of <c>Payments</c> part <paramref name="part"/> started by <paramref name="client"/>.</summary>
    protected Task<RunbookRun> RunStartAsync(RunStartClient client, int part = 1)
    {
        ArgumentNullException.ThrowIfNull(client);
        return client.StartAsync(Release, RunStartBodies.Start(Payments, part), Cancellation);
    }

    /// <summary>The Manager marks the release in production, records a passed smoke test and closes it.</summary>
    protected async Task RunStartCloseAsync(params string[] unpassedKeys)
    {
        var steps = new StepClient(Api, World.Manager.Token);
        await steps.MarkAsync(Release, StepBodies.Step(unpassedKeys), Cancellation);
        await steps.SmokeAsync(Release, StepBodies.Smoke("PASS"), Cancellation);
        await steps.CloseAsync(Release, StepBodies.Step(unpassedKeys), Cancellation);
    }

    protected Task<IReadOnlyList<AuditRow>> RunStartAuditAsync() =>
        Access.AuditRowsAsync(World.Company, "release.run_started", Cancellation);
}
