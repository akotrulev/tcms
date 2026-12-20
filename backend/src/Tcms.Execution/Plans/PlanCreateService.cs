using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Execution.Persistence;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>
/// Creating a plan — the Java <c>PlanCreateService</c>. The gate is <c>project:contribute</c>; the key, the row, its scope, its v1
/// snapshot and the audit row commit together, and the number is allocated after validation so a refused create burns none.
/// </summary>
internal sealed class PlanCreateService(
    TcmsDbContext db,
    ProjectScope scope,
    PlanService views,
    ICaseFacts cases,
    IDisplayKeys displayKeys,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IPlanCreateService
{
    private const string Contribute = "project:contribute";
    private const string IdempotencyIndex = "test_plan_created_idempotency_key_idx";

    /// <summary>The longest <c>Idempotency-Key</c> stored, the contract's <c>maxLength</c>.</summary>
    public const int MaxIdempotencyKey = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<PlanWrite> CreateAsync(
        Guid userId, Guid projectId, PlanWriteBody request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        using var activity = ExecutionTelemetry.Source.StartActivity(ExecutionTelemetry.PlanCreateSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyAsync(userId, projectId, request, idempotencyKey, cancellationToken),
                ProjectScope.Gate.Denied => new PlanWrite.Forbidden(),
                _ => new PlanWrite.NotFound(),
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

    private async Task<PlanWrite> ApplyAsync(
        Guid userId, Guid projectId, PlanWriteBody request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        // FIRST, before validating: a retry of a create that succeeded answers with the plan it made, even if the body drifted.
        if (await ReplayOfAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
        {
            return replay;
        }

        var validated = PlanEdit.ValidateCreate(
            request,
            await cases.LiveSuiteIdsAsync(projectId, PlanEdit.RequestedSuiteIds(request), cancellationToken),
            await cases.LiveCaseIdsAsync(projectId, PlanEdit.RequestedCaseIds(request), cancellationToken));
        return validated switch
        {
            PlanEdit.Outcome.Valid valid => await WriteAsync(
                userId,
                projectId,
                valid.Edit,
                PlanCriteria.Serialize(valid.Edit.EntryCriteria),
                PlanCriteria.Serialize(valid.Edit.ExitCriteria),
                idempotencyKey,
                clonedFrom: null,
                cancellationToken),
            PlanEdit.Outcome.Invalid invalid => new PlanWrite.Invalid(invalid.Errors),
            _ => throw new InvalidOperationException("Unknown plan validation outcome."),
        };
    }

    /// <summary>The answer a key already settles — the plan it made, or the key being too long — and null when the write should run.</summary>
    public async Task<PlanWrite?> ReplayOfAsync(Guid projectId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is null)
        {
            return null;
        }

        if (idempotencyKey.Length > MaxIdempotencyKey)
        {
            return new PlanWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["Idempotency-Key"] = [$"Send a key of at most {MaxIdempotencyKey} characters."],
            });
        }

        return await db.Set<TestPlanRow>().AsNoTracking()
                .SingleOrDefaultAsync(plan => plan.ProjectId == projectId && plan.CreatedIdempotencyKey == idempotencyKey, cancellationToken)
            is { } already
            ? new PlanWrite.Replayed(await views.ViewOfAsync(already, cancellationToken))
            : null;
    }

    /// <summary>
    /// Writes a validated plan in its own transaction. Ungated: the caller has passed <c>project:contribute</c>. A clone names its
    /// source in <paramref name="clonedFrom"/>, and that provenance row commits with the plan.
    /// </summary>
    public async Task<PlanWrite> WriteAsync(
        Guid userId,
        Guid projectId,
        PlanEdit edit,
        string? entryCriteriaJson,
        string? exitCriteriaJson,
        string? idempotencyKey,
        TestPlanRow? clonedFrom,
        CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var allocated = await displayKeys.AllocateAsync(DisplayKeyEntityType.Plan, 1, cancellationToken);
        var created = TestPlanRow.Create(
            ids.NewId(), companyId, projectId, allocated.KeyAt(0), allocated.SeqAt(0), edit,
            entryCriteriaJson, exitCriteriaJson, userId, idempotencyKey, now);
        db.Add(created);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            // Two requests of one intent raced past the read: the loser answers with the winner's plan.
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(projectId, idempotencyKey, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its plan is not readable.");
        }

        var items = PlanScopeItem.RowsOf(companyId, created.Id, edit.Scope, ids.NewId);
        db.AddRange(items);
        var (snapshot, hash) = PlanSnapshot.Of(created, edit.Scope).Rendered();
        db.Add(TestPlanVersion.Of(ids.NewId(), companyId, created.Id, 1, snapshot, hash, userId, now));
        db.Add(AuditEventEntity.Record(
            ids.NewId(), companyId, projectId, userId, token.Token?.TokenId, "plan.created", "test_plan", [created.Id],
            new JsonObject { ["key"] = created.Key, ["scopeItems"] = items.Count }.ToJsonString(), now));
        if (clonedFrom is not null)
        {
            db.Add(AuditEventEntity.Record(
                ids.NewId(), companyId, projectId, userId, token.Token?.TokenId, "plan.cloned", "test_plan", [created.Id],
                new JsonObject
                {
                    ["key"] = created.Key,
                    ["clonedFrom"] = clonedFrom.Key,
                    ["clonedFromId"] = clonedFrom.Id.ToString("D"),
                }.ToJsonString(), now));
        }

        await db.SaveChangesAsync(cancellationToken);
        var view = await views.ViewOfAsync(created, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PlanWrite.Created(view);
    }
}
