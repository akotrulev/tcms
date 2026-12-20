using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Execution.Persistence;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Project.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ConfigurationView = Tcms.Http.Contract.Configuration;
using TestExecutionRow = Tcms.Execution.Persistence.TestExecution;
using TestRunRow = Tcms.Execution.Persistence.TestRun;

namespace Tcms.Execution.Runs;

/// <summary>
/// Creating a run and materializing its executions — the Java <c>RunCreateService</c>, gate <c>result:submit</c>. Each case's
/// current version is resolved once, here, and pinned on its execution. The key, the run, every execution and the audit rows
/// commit together: a checklist quietly shorter than the one asked for cannot be told from a smaller scope.
/// </summary>
internal sealed class RunCreateService(
    TcmsDbContext db,
    ProjectScope scope,
    RunService views,
    ICaseFacts cases,
    ExecutionPeople people,
    ConfigurationService configurations,
    IDisplayKeys displayKeys,
    ICompanyContext companyContext,
    ITokenContext token,
    AfterCommit afterCommit,
    TimeProvider time,
    IIdGenerator ids) : IRunCreateService
{
    /// <summary>The key every door asks for, the schedules' writes included.</summary>
    internal const string CreateRun = "result:submit";

    private const string Contribute = "project:contribute";
    private const string IdempotencyIndex = "test_run_created_idempotency_key_idx";
    private const int RefusalKeysQuoted = 5;

    /// <summary>The longest <c>Idempotency-Key</c> stored, the contract's <c>maxLength</c>.</summary>
    public const int MaxIdempotencyKey = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    Task<RunWrite> IRunCreateService.CreateAsync(
        Guid userId, Guid projectId, RunWriteBody request, string? idempotencyKey, CancellationToken cancellationToken) =>
        CreateAsync(userId, projectId, request, idempotencyKey, clonedFrom: null, cancellationToken);

    /// <param name="clonedFrom">A clone's source, whose <c>run.cloned</c> row commits with the new run; null for a plain create.</param>
    public Task<RunWrite> CreateAsync(
        Guid userId,
        Guid projectId,
        RunWriteBody request,
        string? idempotencyKey,
        TestRunRow? clonedFrom,
        CancellationToken cancellationToken) =>
        FromDoorAsync(userId, projectId, request, idempotencyKey, RunSource.Manual, clonedFrom, cancellationToken);

    /// <summary>
    /// The run an ingested report opens — the Java <c>createIngested</c>: the same gate, pins, key and approval gate, and no
    /// scope request, because nobody asked for one. It writes in the caller's transaction, which the caller commits.
    /// </summary>
    public Task<RunWrite> CreateIngestedAsync(
        Guid userId, Guid projectId, RunWriteBody request, string idempotencyKey, CancellationToken cancellationToken) =>
        FromDoorAsync(userId, projectId, request, idempotencyKey, RunSource.Ingested, clonedFrom: null, cancellationToken);

    /// <summary>
    /// The run a schedule opens — the Java <c>createScheduled</c>: the gate asks the schedule's owner, while the run and its audit
    /// row name nobody. It writes in the caller's transaction.
    /// </summary>
    public Task<RunWrite> CreateScheduledAsync(
        Guid ownerId, Guid projectId, RunWriteBody request, string idempotencyKey, CancellationToken cancellationToken) =>
        FromDoorAsync(ownerId, projectId, request, idempotencyKey, RunSource.Scheduled, clonedFrom: null, cancellationToken);

    private async Task<RunWrite> FromDoorAsync(
        Guid userId,
        Guid projectId,
        RunWriteBody request,
        string? idempotencyKey,
        string source,
        TestRunRow? clonedFrom,
        CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.RunCreateSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await scope.WriteGateAsync(userId, projectId, CreateRun, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed =>
                    await ApplyAsync(userId, projectId, request, idempotencyKey, source, clonedFrom, cancellationToken),
                ProjectScope.Gate.Denied => new RunWrite.Forbidden(),
                _ => new RunWrite.NotFound(),
            };
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<RunWrite> ApplyAsync(
        Guid userId,
        Guid projectId,
        RunWriteBody request,
        string? idempotencyKey,
        string source,
        TestRunRow? clonedFrom,
        CancellationToken cancellationToken)
    {
        // FIRST, before validating: a replay that fell through would make a second checklist.
        if (await ReplayOfAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
        {
            return replay;
        }

        var planExists = request.PlanId is { } planId
            && await db.Set<Persistence.TestPlan>().AnyAsync(
                plan => plan.Id == planId && plan.ProjectId == projectId && plan.DeletedAt == null, cancellationToken);
        var requestedCases = RunEdit.Ids(request.CaseIds);
        var requestedSuites = RunEdit.Ids(request.SuiteIds);
        var liveCases = await cases.LiveCaseIdsAsync(projectId, requestedCases, cancellationToken);
        var liveSuites = await cases.LiveSuiteIdsAsync(projectId, requestedSuites, cancellationToken);
        var resolved = await ResolveScopeAsync(projectId, request, planExists, cancellationToken);
        var pins = await cases.CurrentVersionIdsAsync(projectId, resolved, cancellationToken);
        var assigneeExists = request.AssigneeId is { } assignee
            && await people.IsActiveMemberAsync(CompanyId, assignee, cancellationToken);

        var validated = RunEdit.Validate(
            request, planExists, liveCases, liveSuites, resolved, assigneeExists, [.. pins.Keys]);
        if (validated is RunEdit.Outcome.Invalid invalid)
        {
            return new RunWrite.Invalid(invalid.Errors);
        }

        var edit = ((RunEdit.Outcome.Valid)validated).Edit;
        if (await ConfigurationOfAsync(projectId, request.ConfigurationId, cancellationToken) is not { } configuration)
        {
            return new RunWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["configurationId"] = ["That configuration is not in this project."],
            });
        }

        // Last of the refusals, so a malformed request gets its field errors, and before the key is allocated.
        var gate = await GateAsync(userId, projectId, edit.CaseIds, request.OverrideApprovalGate, cancellationToken);
        if (gate.Refusal is { } refusal)
        {
            return new RunWrite.Gated(refusal);
        }

        return await WriteAsync(
            userId, projectId, request, edit, configuration.Id, pins, gate, idempotencyKey, source, clonedFrom, cancellationToken);
    }

    /// <summary>The run a key already made, or the key being too long; null when the write should run.</summary>
    internal async Task<RunWrite?> ReplayOfAsync(Guid projectId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is null)
        {
            return null;
        }

        if (idempotencyKey.Length > MaxIdempotencyKey)
        {
            return new RunWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["Idempotency-Key"] = [$"Send a key of at most {MaxIdempotencyKey} characters."],
            });
        }

        return await db.Set<TestRunRow>().AsNoTracking()
                .SingleOrDefaultAsync(run => run.ProjectId == projectId && run.CreatedIdempotencyKey == idempotencyKey, cancellationToken)
            is { } already
            ? new RunWrite.Replayed(await views.ViewOfAsync(already, cancellationToken))
            : null;
    }

    /// <summary>
    /// The three explicit arms unioned when any is named, else the plan's scope — never both, so a narrowed pass is not widened
    /// back. The arms go in unfiltered: the query bounds them to this project's live rows.
    /// </summary>
    private async Task<IReadOnlyList<Guid>> ResolveScopeAsync(
        Guid projectId, RunWriteBody request, bool planExists, CancellationToken cancellationToken)
    {
        var caseIds = RunEdit.Ids(request.CaseIds);
        var suiteIds = RunEdit.Ids(request.SuiteIds);
        var tags = RunEdit.TagsOf(request);
        if (caseIds.Count > 0 || suiteIds.Count > 0 || tags.Count > 0)
        {
            return await cases.CaseIdsInRunScopeAsync(projectId, caseIds, suiteIds, tags, cancellationToken);
        }

        return planExists && request.PlanId is { } planId
            ? await cases.CaseIdsInPlanScopeAsync(projectId, planId, cancellationToken)
            : [];
    }

    /// <summary>
    /// The named configuration out of the project's own list (a sibling project's passes both RLS and the foreign key), else the
    /// default. Null when the project has no such one.
    /// </summary>
    private async Task<ConfigurationView?> ConfigurationOfAsync(
        Guid projectId, Guid? requested, CancellationToken cancellationToken)
    {
        var available = await configurations.OfAsync(projectId, cancellationToken);
        return requested is { } id
            ? available.FirstOrDefault(candidate => candidate.Id == id)
            // The default is first when there is one.
            : available.Count > 0 ? available[0] : null;
    }

    /// <summary>
    /// The project's approval gate over the resolved set, so that no scope arm bypasses it. <c>project:contribute</c> overrides, and
    /// is asked only of a caller who is about to be refused.
    /// </summary>
    private async Task<ApprovalGating.Verdict> GateAsync(
        Guid userId, Guid projectId, IReadOnlyList<Guid> caseIds, bool? overrideRequested, CancellationToken cancellationToken)
    {
        var settings = await db.Set<ProjectSettings>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.ProjectId == projectId, cancellationToken);
        if (!(settings?.ToSettings() ?? ProjectSettings.Defaults).RequireApprovedCaseForRun)
        {
            return ApprovalGating.Verdict.Proceed;
        }

        var unapproved = await cases.UnapprovedCasesAsync(projectId, caseIds, cancellationToken);
        if (unapproved.Count == 0)
        {
            return ApprovalGating.Verdict.Proceed;
        }

        return ApprovalGating.Verdict.Fired(
            overrideRequested == true && await scope.HoldsAsync(userId, projectId, Contribute, cancellationToken),
            GateRefusal(unapproved, caseIds.Count));
    }

    /// <summary>Names the first few offenders in key order, with both counts: nearly ready and never reviewed read differently.</summary>
    internal static string GateRefusal(IReadOnlyList<string> unapproved, int total)
    {
        var quoted = string.Join(", ", unapproved.Take(RefusalKeysQuoted));
        var rest = unapproved.Count > RefusalKeysQuoted ? $" and {unapproved.Count - RefusalKeysQuoted} more" : string.Empty;
        return $"This project only runs approved test cases. {unapproved.Count} of the {total} in this run "
            + $"{(unapproved.Count == 1 ? "is" : "are")} not approved: {quoted}{rest}.";
    }

    private async Task<RunWrite> WriteAsync(
        Guid userId,
        Guid projectId,
        RunWriteBody request,
        RunEdit edit,
        Guid configurationId,
        IReadOnlyDictionary<Guid, Guid> pins,
        ApprovalGating.Verdict gate,
        string? idempotencyKey,
        string source,
        TestRunRow? clonedFrom,
        CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var now = time.GetUtcNow();
        // Null when the caller's transaction is open: its commit, and its rollback, are the caller's.
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;

        Guid? actorId = source == RunSource.Scheduled ? null : userId;
        var allocated = await displayKeys.AllocateAsync(DisplayKeyEntityType.Run, 1, cancellationToken);
        var created = TestRunRow.Create(
            ids.NewId(), companyId, projectId, configurationId, allocated.KeyAt(0), allocated.SeqAt(0), edit,
            source, source == RunSource.Ingested ? null : RunScopeDocument.Of(request), actorId, idempotencyKey, now);
        db.Add(created);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (
            transaction is not null && race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            // Two requests of one intent raced past the read: the loser answers with the winner's run.
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(projectId, idempotencyKey, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its run is not readable.");
        }

        db.AddRange(edit.CaseIds.Select(caseId => TestExecutionRow.Materialise(
            ids.NewId(), companyId, projectId, created.Id, caseId, pins[caseId], edit.AssigneeId, edit.ReleaseVersion, now)));
        var changes = new JsonObject
        {
            ["key"] = created.Key,
            ["executions"] = edit.CaseIds.Count,
            ["planId"] = edit.PlanId?.ToString("D"),
        };
        if (gate.Overridden)
        {
            changes["approvalGateOverridden"] = true;
        }

        Audit(actorId, created, "run.created", changes, now);
        if (clonedFrom is not null)
        {
            Audit(
                actorId,
                created,
                "run.cloned",
                new JsonObject
                {
                    ["key"] = created.Key,
                    ["clonedFrom"] = clonedFrom.Key,
                    ["clonedFromId"] = clonedFrom.Id.ToString("D"),
                },
                now);
        }

        await db.SaveChangesAsync(cancellationToken);
        var view = await views.ViewOfAsync(created, cancellationToken);
        await afterCommit.RunAsync(db, _ => Count(source), cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return new RunWrite.Created(view);
    }

    private static Task Count(string source)
    {
        ExecutionTelemetry.RunsCreated.Add(1, new TagList { { "source", source.ToLowerInvariant() } });
        return Task.CompletedTask;
    }

    private void Audit(Guid? actorId, TestRunRow run, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), run.CompanyId, run.ProjectId, actorId, token.Token?.TokenId, action, "test_run", [run.Id],
            changes.ToJsonString(), now));
}
