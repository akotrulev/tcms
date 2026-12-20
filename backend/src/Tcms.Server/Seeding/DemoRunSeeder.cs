using System.Text;
using Tcms.Execution.Attachments;
using Tcms.Execution.Defects;
using Tcms.Execution.Executions;
using Tcms.Execution.Runs;
using Tcms.Storage;

namespace Tcms.Server.Seeding;

/// <summary>
/// One run and the verdicts in it, with the evidence and the defect a failure leaves behind (the Java
/// <c>DemoExecutionSeeder</c>'s <c>seedRun</c> and <c>recordVerdicts</c>).
/// </summary>
/// <remarks>
/// Results are recorded one at a time through the door a tester uses, which is what announces them to the rollups and the
/// reports. A result written around it would leave a run whose checklist and whose figures disagree.
/// </remarks>
public sealed partial class DemoRunSeeder(
    IDemoStore store,
    IRunCreateService runCreate,
    IRunService runs,
    IExecutionService executions,
    IEvidenceService evidence,
    IDefectLinkService defects,
    ILogger<DemoRunSeeder> logger)
{
    private const string Passed = "Passed";
    private const string Failed = "Failed";

    /// <summary>The verdicts a run spreads across its cases, in order, repeating.</summary>
    private static readonly string[] VerdictCycle = [Passed, Passed, Failed, Passed, "Blocked", Passed, "Skipped"];

    /// <returns>The run, or null when it was refused, which the report carries.</returns>
    public async Task<Guid?> CreateAsync(
        DemoCast cast,
        Guid projectId,
        Guid? planId,
        Guid configurationId,
        IReadOnlyList<Guid> caseIds,
        string name,
        string release,
        string build,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        ArgumentNullException.ThrowIfNull(report);
        store.Forget();
        var outcome = await runCreate.CreateAsync(
            cast.Lead,
            projectId,
            new RunWriteBody(
                name, planId, configurationId, release, null, build, "9f2c1ab", $"release/{release}",
                [.. caseIds.Select(id => (Guid?)id)], [], [], cast.Engineer, null),
            DemoIdempotency.Key(projectId, "run", name),
            cancellationToken);
        switch (outcome)
        {
            case RunWrite.Created created:
                return created.View.Id;
            case RunWrite.Replayed replayed:
                return replayed.View.Id;
            default:
                Refuse(report, DemoElement.Run, $"Run '{name}' was refused: {outcome.GetType().Name}");
                return null;
        }
    }

    /// <param name="everything">Off, only the first three executions get a verdict, which leaves a run legibly in progress.</param>
    /// <param name="withEvidence">A failed execution also gets a file and a defect link.</param>
    /// <returns>How many verdicts were recorded.</returns>
    public async Task<int> RecordVerdictsAsync(
        DemoCast cast,
        Guid projectId,
        Guid runId,
        IReadOnlyDictionary<string, Guid> statusIds,
        bool withEvidence,
        bool everything,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(statusIds);
        ArgumentNullException.ThrowIfNull(report);
        store.Forget();
        if (await runs.FindOneAsync(cast.Lead, projectId, runId, cancellationToken) is not { } run)
        {
            return 0;
        }

        var recorded = 0;
        foreach (var (index, target) in run.Executions.Take(everything ? int.MaxValue : 3).Index())
        {
            var verdict = VerdictCycle[index % VerdictCycle.Length];
            if (!statusIds.TryGetValue(verdict, out var statusId))
            {
                continue;
            }

            // The tester alternates, so "executed by" and the report's per-tester section hold more than one person.
            var tester = index % 2 == 0 ? cast.Engineer : cast.Tester;
            var steps = await StepResultsAsync(cast, projectId, runId, target.Id, statusIds, verdict, cancellationToken);

            store.Forget();
            var outcome = await executions.RecordAsync(
                tester,
                projectId,
                runId,
                target.Id,
                new ExecutionResultBody(statusId, CommentFor(verdict), 120_000L + (index * 9_000L), steps),
                null,
                cancellationToken);
            if (outcome is not ExecutionWrite.Updated)
            {
                Refuse(report, DemoElement.Result, $"Result for execution {target.Id} was refused: {outcome.GetType().Name}");
                continue;
            }

            recorded++;
            if (withEvidence && verdict == Failed)
            {
                await AttachFailureTrailAsync(projectId, runId, target.Id, tester, cancellationToken);
            }
        }

        return recorded;
    }

    /// <summary>
    /// Every step passes except the last, which takes the execution's own verdict: a failed execution whose steps are all green
    /// is a screen nobody can read.
    /// </summary>
    private async Task<IReadOnlyList<StepResultBody?>> StepResultsAsync(
        DemoCast cast,
        Guid projectId,
        Guid runId,
        Guid executionId,
        IReadOnlyDictionary<string, Guid> statusIds,
        string verdict,
        CancellationToken cancellationToken)
    {
        store.Forget();
        if (await executions.FindAsync(cast.Lead, projectId, runId, executionId, cancellationToken) is not { } found)
        {
            return [];
        }

        Guid? passed = statusIds.TryGetValue(Passed, out var passedId) ? passedId : null;
        var last = statusIds.TryGetValue(verdict, out var verdictId) ? verdictId : passed;
        return
        [
            .. found.Steps.Select((step, index) =>
            {
                var isLast = index == found.Steps.Count - 1;
                return new StepResultBody(
                    step.StepId,
                    isLast ? last : passed,
                    isLast && verdict != Passed ? "This is the step it goes wrong on." : null);
            }),
        ];
    }

    private static string? CommentFor(string verdict) => verdict switch
    {
        Failed => "Reproduced twice on the release candidate. Raised as NW-2214.",
        "Blocked" => "The payments sandbox was returning 503 for the whole window.",
        "Skipped" => "Out of scope for this build — the feature flag is off.",
        _ => null,
    };

    private async Task AttachFailureTrailAsync(
        Guid projectId, Guid runId, Guid executionId, Guid tester, CancellationToken cancellationToken)
    {
        var bytes = Encoding.UTF8.GetBytes(
            "Screenshot placeholder for the failing step. A one-pixel PNG would render as a broken image; "
            + "this is a text file, and the evidence list shows its type.");

        using var content = new MemoryStream(bytes);
        store.Forget();
        await evidence.AttachAsync(
            tester,
            projectId,
            runId,
            executionId,
            new EvidenceUpload(
                new BlobUpload("failure-notes.txt", "text/plain", bytes.Length, content),
                "What the page looked like when the card was declined.",
                null),
            cancellationToken);

        store.Forget();
        await defects.LinkAsync(
            tester,
            projectId,
            runId,
            executionId,
            new DefectLinkBody(null, "NW-2214", "https://issues.northwind.test/browse/NW-2214"),
            cancellationToken);
    }

    private void Refuse(DemoSeedReport report, string element, string refusal)
    {
        LogRefused(refusal);
        report.Refusal(element, refusal);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Demo seed: {Refusal}")]
    private partial void LogRefused(string refusal);
}
