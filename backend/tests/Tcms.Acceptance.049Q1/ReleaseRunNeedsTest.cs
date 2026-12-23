using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Runbooks;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary>
/// Plan 045's <see cref="RunStartTest"/> as needs you reads it: its <c>Nora</c>, <c>Mara</c> (<see cref="StacksWorld.Manager"/>) and
/// <c>Milo</c> (<see cref="StacksWorld.Member"/>). TD2's <c>Accounts</c> part is the area <c>Checkout</c>.
/// </summary>
public abstract class ReleaseRunNeedsTest : RunStartTest
{
    protected Task<NeedsYou> ReleaseReadAsync(StackActor actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return new ReleaseNeedsClient(Api, actor.Token).GetAsync(null, Cancellation);
    }

    /// <summary>The first part of <paramref name="areaId"/> in <c>2.4.0</c> is owned by <paramref name="ownerId"/>, or by nobody.</summary>
    protected Task ReleaseOwnAsync(Guid areaId, Guid? ownerId) =>
        new AreaClient(Api, World.Manager.Token).SetAreaAsync(Release, AreaBodies.Area(areaId, 1, ownerId, null), Cancellation);

    /// <summary>
    /// One Done task of <paramref name="areaId"/> for each title, cut into <c>2.4.0</c>, each with its sheet entry and one runbook test
    /// carrying it.
    /// </summary>
    protected async Task<IReadOnlyList<ReleaseCarried>> ReleaseCutCarriedAsync(params (string Title, Guid Area)[] cards)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var keys = new List<(string Key, string Title, Guid Area)>();
        foreach (var (title, area) in cards)
        {
            keys.Add((await VerdictDoneAsync(title, area), title, area));
        }

        await CutAsync(Release);
        var carried = new List<ReleaseCarried>();
        foreach (var (key, title, area) in keys)
        {
            await RunStartSheetAsync(key);
            var test = await RunStartRunbookTestAsync(title, RunFinBodies.RunbookTest(title, [RunFinBodies.CarryIssue(key)]), area);
            carried.Add(new ReleaseCarried(key, test.Id));
        }

        return carried;
    }

    /// <summary>A run of part 1 of <paramref name="areaId"/> that <paramref name="tester"/> starts, reports on and finishes.</summary>
    protected async Task<RunbookRun> ReleaseRunAsync(
        StackActor tester, Guid areaId, IReadOnlyList<(Guid TestId, CaseBody Result)> results, IReadOnlyList<CaseBody>? assumptions = null)
    {
        ArgumentNullException.ThrowIfNull(tester);
        ArgumentNullException.ThrowIfNull(results);
        var runs = RunsAs(tester);
        var run = await runs.StartAsync(Release, RunStartBodies.Start(areaId, 1), Cancellation);
        foreach (var (testId, result) in results)
        {
            await runs.ResultAsync(Release, run.Id, testId, result, Cancellation);
        }

        return await new RunFinClient(Api, tester.Token).FinishAsync(
            Release, run.Id, RunFinBodies.Finish(assumptions: assumptions), Cancellation);
    }

    /// <summary>An assumption a finishing run records with no answer, so nobody has confirmed it.</summary>
    protected static CaseBody ReleaseAssumption(string question) =>
        RunFinBodies.Assumption(null, question, "The staging bank answers as the real one does.", null);

    protected Task ReleaseConfirmAsync(RunbookRun run, int index)
    {
        ArgumentNullException.ThrowIfNull(run);
        return new RunFinClient(Api, World.Manager.Token).ConfirmAsync(
            Release, run.Id, run.Assumptions[index].Id, RunFinBodies.Confirmation(), Cancellation);
    }

    /// <summary>The runs began an hour before they finished, so a list that dates a run by its start reads an hour early.</summary>
    protected Task ReleaseStartedEarlierAsync() => SqlAsync("UPDATE runbook_run SET started_at = started_at - interval '1 hour'");

    /// <summary>A minute passes for every run so far (test plan 045 §8): what happens next is later than what has finished.</summary>
    protected Task ReleaseRunsAgeAsync() =>
        SqlAsync(
            "UPDATE runbook_run SET started_at = started_at - interval '1 minute', finished_at = finished_at - interval '1 minute'");

    protected Task<ReleaseIssue> ReleaseJudgeAsync(string key, CaseBody verdict) =>
        MemberVerdicts.RecordAsync(Release, key, verdict, Cancellation);
}

/// <summary>A counted issue of the cut release and the runbook test that carries it.</summary>
public sealed record ReleaseCarried(string Key, Guid TestId);
