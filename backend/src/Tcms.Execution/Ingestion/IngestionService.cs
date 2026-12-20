using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Execution.Persistence;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using IngestionJobRow = Tcms.Execution.Persistence.IngestionJob;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Ingestion;

/// <summary>
/// A CI job posts a report — the Java <c>IngestionService</c>, gate <c>result:submit</c>, asked again by the run
/// it opens. The parse runs outside any transaction. A report that cannot be read is recorded as a failed job in a transaction
/// of its own; everything else — run, verdicts, job, audit row, notice — commits together.
/// </summary>
internal sealed partial class IngestionService(
    TcmsDbContext db,
    ProjectScope scope,
    ReportParsers parsers,
    AutomationMatcher matcher,
    RunCreateService runCreates,
    ResultStatuses statuses,
    IRawReportStore rawReports,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<IngestionService> logger) : IIngestionService
{
    private const string SubmitResult = "result:submit";
    private const string AuditAction = "ingestion.completed";
    private const string AuditTarget = "ingestion_job";
    private const string CompletedJobIndex = "ingestion_job_completed_idempotency_key_idx";
    private const string RunKeyIndex = "test_run_created_idempotency_key_idx";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<IngestionWrite> IngestAsync(
        Guid userId, Guid projectId, IngestionBody? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.IngestSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = IngestionEdit.Validate(body, idempotencyKey) switch
            {
                IngestionEdit.Outcome.Valid valid => await ParsedAsync(userId, projectId, valid.Edit, cancellationToken),
                IngestionEdit.Outcome.Invalid invalid => new IngestionWrite.Invalid(invalid.Errors),
                var other => throw new InvalidOperationException($"Unknown validation outcome {other.GetType().Name}."),
            };
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>
    /// Before the gate as well as outside the transaction: "that is not XML" is a statement about the caller's own bytes and
    /// discloses nothing about the project.
    /// </summary>
    private async Task<IngestionWrite> ParsedAsync(
        Guid userId, Guid projectId, IngestionEdit edit, CancellationToken cancellationToken)
    {
        IReadOnlyList<IngestedResult> parsed;
        try
        {
            parsed = parsers.Parse(edit.Format, edit.Report);
        }
        catch (MalformedReportException malformed)
        {
            await RecordFailureAsync(userId, projectId, edit, malformed.Message, cancellationToken);
            return new IngestionWrite.Invalid(FieldError("report", malformed.Message));
        }

        return await scope.WriteGateAsync(userId, projectId, SubmitResult, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await ApplyAsync(userId, projectId, edit, parsed, cancellationToken),
            ProjectScope.Gate.Denied => new IngestionWrite.Forbidden(),
            _ => new IngestionWrite.NotFound(),
        };
    }

    /// <summary>
    /// Writes the failed job, so a pipeline posting rubbish does not look like one nobody wired up. A caller who may not post
    /// results writes nothing, and still gets the parse's refusal.
    /// </summary>
    private async Task RecordFailureAsync(
        Guid userId, Guid projectId, IngestionEdit edit, string error, CancellationToken cancellationToken)
    {
        if (await scope.WriteGateAsync(userId, projectId, SubmitResult, cancellationToken) != ProjectScope.Gate.Allowed)
        {
            return;
        }

        var jobId = ids.NewId();
        var storageKey = BlobUpload.Key(CompanyId, jobId, ids);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(IngestionJobRow.Failed(
            jobId, CompanyId, projectId, edit.Format.ToString(), edit.IdempotencyKey, storageKey, error, time.GetUtcNow()));
        await db.SaveChangesAsync(cancellationToken);

        // Row first, bytes second: a row without its file downloads as a 404; a file without a row is never found.
        await rawReports.PutAsync(storageKey, Encoding.UTF8.GetBytes(edit.Report), cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        CountJob(edit.Format, "failed");
        LogRefused(logger, jobId, edit.Format);
    }

    private async Task<IngestionWrite> ApplyAsync(
        Guid userId, Guid projectId, IngestionEdit edit, IReadOnlyList<IngestedResult> parsed, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var outcome = await ReplayOfAsync(edit, cancellationToken)
                ?? await WriteAsync(userId, projectId, edit, parsed, cancellationToken);
            if (outcome is IngestionWrite.Ingested ingested)
            {
                await transaction.CommitAsync(cancellationToken);
                Count(edit.Format, ingested);
            }

            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            return new IngestionWrite.Stale();
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: CompletedJobIndex or RunKeyIndex })
        {
            // Two posts of one key raced past the read: the loser answers with the winner's job.
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(edit, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its job is not readable.");
        }
    }

    /// <summary>
    /// The completed job this key already made. Read by key alone, as the index that refuses a second one is company-wide.
    /// </summary>
    private async Task<IngestionWrite?> ReplayOfAsync(IngestionEdit edit, CancellationToken cancellationToken)
    {
        var job = await db.Set<IngestionJobRow>().AsNoTracking().SingleOrDefaultAsync(
            row => row.IdempotencyKey == edit.IdempotencyKey && row.Status == IngestionStatuses.Completed, cancellationToken);
        if (job is null)
        {
            return null;
        }

        var runKey = job.RunId is { } runId
            ? await db.LiveRuns(job.ProjectId).Where(run => run.Id == runId).Select(run => run.Key).SingleOrDefaultAsync(cancellationToken)
            : null;
        CountJob(edit.Format, "replayed");
        LogReplayed(logger, job.Id);
        return new IngestionWrite.Replayed(IngestionViews.Of(job, runKey, IngestionPayload.Unmatched(job.RawPayload)));
    }

    private async Task<IngestionWrite> WriteAsync(
        Guid userId, Guid projectId, IngestionEdit edit, IReadOnlyList<IngestedResult> parsed, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var matches = await matcher.MatchAsync(projectId, parsed, cancellationToken);

        // Before a run is made, so a missing status refuses without burning a display key.
        var vocabulary = (await statuses.InOrderAsync(projectId, cancellationToken))
            .GroupBy(status => status.Kind)
            .ToDictionary(kind => kind.Key, kind => kind.First());
        if (IngestionRules.MissingKinds(matches, vocabulary.Keys) is { } missing)
        {
            return new IngestionWrite.Invalid(FieldError("report", missing));
        }

        var byCase = IngestionRules.WorstPerCase(matches);
        TestRunRow? run = null;
        if (edit.Body.RunId is { } named)
        {
            run = await db.LiveRuns(projectId).AsNoTracking().SingleOrDefaultAsync(row => row.Id == named, cancellationToken);
            if (run is null)
            {
                return new IngestionWrite.NotFound();
            }

            if (RunLifecycle.IsClosed(run.Status))
            {
                return new IngestionWrite.RunClosed();
            }
        }
        else if (byCase.Count > 0)
        {
            var (runId, refusal) = await OpenRunAsync(userId, projectId, edit, byCase, cancellationToken);
            if (refusal is not null)
            {
                return refusal;
            }

            run = await db.LiveRuns(projectId).AsNoTracking().SingleAsync(row => row.Id == runId, cancellationToken);
        }

        // With no run there is nothing to write to: an empty one would read as finished.
        var recorded = run is null
            ? []
            : await RecordAsync(userId, run, byCase, vocabulary, now, cancellationToken);
        return await CompleteAsync(userId, projectId, edit, run, matches, recorded, now, cancellationToken);
    }

    /// <summary>
    /// The one run-creation path, so the pinned versions, the key and the approval gate are a person's run's. No override of
    /// that gate: a project that wants approved cases means it for CI too.
    /// </summary>
    private async Task<(Guid RunId, IngestionWrite? Refusal)> OpenRunAsync(
        Guid userId, Guid projectId, IngestionEdit edit, IReadOnlyList<CaseMatch> byCase, CancellationToken cancellationToken)
    {
        var body = edit.Body;
        var request = new RunWriteBody(
            IngestionRules.RunName(body.RunName, body.BuildNumber),
            PlanId: null,
            body.ConfigurationId,
            body.ReleaseVersion,
            body.ReleaseStack,
            body.BuildNumber,
            body.CommitSha,
            body.Branch,
            [.. byCase.Select(match => match.CaseId)],
            SuiteIds: [],
            Tags: [],
            AssigneeId: null,
            OverrideApprovalGate: null);

        return await runCreates.CreateIngestedAsync(
            userId, projectId, request, IngestionRules.RunKey(edit.IdempotencyKey), cancellationToken) switch
        {
            RunWrite.Created created => (created.View.Id, null),
            RunWrite.Replayed replayed => (replayed.View.Id, null),
            RunWrite.NotFound => (Guid.Empty, new IngestionWrite.NotFound()),
            RunWrite.Forbidden => (Guid.Empty, new IngestionWrite.Forbidden()),
            RunWrite.Invalid invalid => (Guid.Empty, new IngestionWrite.Invalid(invalid.Errors)),
            // On `report`: no field of the request is wrong, the cases the report names are refused.
            RunWrite.Gated gated => (Guid.Empty, new IngestionWrite.Invalid(FieldError("report", gated.Message))),
            var other => throw new InvalidOperationException($"A run create answered {other.Name}."),
        };
    }

    /// <summary>
    /// The verdicts, on the run's existing rows only: a case a named run does not hold is not added from a CI job. No person
    /// ran these tests, so <c>executed_by</c> stays empty and the credential is what is recorded.
    /// </summary>
    /// <returns>The cases that took a verdict.</returns>
    private async Task<HashSet<Guid>> RecordAsync(
        Guid userId,
        TestRunRow run,
        IReadOnlyList<CaseMatch> byCase,
        IReadOnlyDictionary<StatusKind, CaseStatus> vocabulary,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var rows = await db.Set<TestExecutionRow>()
            .Where(execution => execution.ProjectId == run.ProjectId && execution.RunId == run.Id)
            .ToDictionaryAsync(execution => execution.CaseId, cancellationToken);
        var recorded = new HashSet<Guid>();
        foreach (var match in byCase)
        {
            var caseId = match.CaseId!.Value;
            if (!rows.TryGetValue(caseId, out var execution))
            {
                continue;
            }

            execution.Record(
                vocabulary[match.Result.Outcome.Kind()].Id,
                actorId: null,
                token.Token?.TokenId,
                match.Result.Message,
                match.Result.DurationMs,
                now);
            recorded.Add(caseId);
        }

        if (recorded.Count == 0)
        {
            return recorded;
        }

        await db.SaveChangesAsync(cancellationToken);
        await db.StartIfNotStartedAsync(run.ProjectId, run.Id, actorId: null, now, cancellationToken);
        await outbox.RecordCoalescedAsync(OutboxEvents.ResultsChanged, cancellationToken);
        LogRecorded(logger, userId, run.Id, recorded.Count);
        return recorded;
    }

    private async Task<IngestionWrite> CompleteAsync(
        Guid userId,
        Guid projectId,
        IngestionEdit edit,
        TestRunRow? run,
        IReadOnlyList<CaseMatch> matches,
        IReadOnlySet<Guid> recorded,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var unmatched = IngestionRules.UnmatchedIn(matches, recorded);
        var matched = matches.Count - unmatched.Count;
        var jobId = ids.NewId();
        var storageKey = BlobUpload.Key(CompanyId, jobId, ids);
        var job = IngestionJobRow.Completed(
            jobId, CompanyId, projectId, run?.Id, edit.Format.ToString(), edit.IdempotencyKey,
            IngestionPayload.Write(matches, recorded), storageKey, matched, unmatched.Count, now);
        db.Add(job);
        var changes = new JsonObject
        {
            ["run"] = run?.Key,
            ["format"] = edit.Format.ToString(),
            ["matched"] = matched,
            ["unmatched"] = unmatched.Count,
        };
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, AuditAction, AuditTarget, [jobId],
            changes.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);

        // Row first, bytes second. Inside the transaction: the report is capped and the store is local.
        await rawReports.PutAsync(storageKey, Encoding.UTF8.GetBytes(edit.Report), cancellationToken);
        return new IngestionWrite.Ingested(IngestionViews.Of(job, run?.Key, unmatched), recorded.Count);
    }

    private void Count(ReportFormat format, IngestionWrite.Ingested ingested)
    {
        var view = ingested.View;
        CountJob(format, "completed");
        ExecutionTelemetry.ResultsRecorded.Add(ingested.Recorded, new TagList { { "source", "ingested" } });
        ExecutionTelemetry.IngestionUnmatched.Add(view.UnmatchedCount);
        LogCompleted(logger, view.Id, format, view.MatchedCount, view.UnmatchedCount);
    }

    private static void CountJob(ReportFormat format, string outcome) =>
        ExecutionTelemetry.IngestionJobs.Add(1, new TagList
        {
            { ExecutionTelemetry.FormatTag, format.ToString().ToLowerInvariant() },
            { TelemetryAttributes.Outcome, outcome },
        });

    private static Dictionary<string, IReadOnlyList<string>> FieldError(string field, string message) =>
        new(StringComparer.Ordinal) { [field] = [message] };

    [LoggerMessage(Level = LogLevel.Information, Message = "Ingestion {JobId} refused: the {Format} report could not be read")]
    private static partial void LogRefused(ILogger logger, Guid jobId, ReportFormat format);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ingestion replayed job {JobId} for its idempotency key")]
    private static partial void LogReplayed(ILogger logger, Guid jobId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "User {UserId}'s report records {Count} results on run {RunId}")]
    private static partial void LogRecorded(ILogger logger, Guid userId, Guid runId, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Ingestion {JobId} completed: {Format}, {Matched} matched, {Unmatched} unmatched")]
    private static partial void LogCompleted(ILogger logger, Guid jobId, ReportFormat format, int matched, int unmatched);
}
