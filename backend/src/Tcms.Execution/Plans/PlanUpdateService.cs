using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Persistence;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;
using TestPlanRow = Tcms.Execution.Persistence.TestPlan;

namespace Tcms.Execution.Plans;

/// <summary>
/// Editing a plan's content — the Java <c>PlanUpdateService</c>, gate <c>project:contribute</c>. The row, its scope lines, a new version
/// when the versioned content moved, and the audit rows commit together. An edit of an approved plan returns it to draft where
/// the project reviews plans and re-reviews on edit.
/// </summary>
internal sealed class PlanUpdateService(
    TcmsDbContext db,
    ProjectScope scope,
    PlanService views,
    ICaseFacts cases,
    IReviewLadder reviews,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Contribute = "project:contribute";

    public Task<PlanWrite> UpdateAsync(
        Guid userId,
        Guid projectId,
        Guid planId,
        PlanWriteBody request,
        long? expectedLockVersion,
        CancellationToken cancellationToken) =>
        PlanWrite.OrStaleAsync(async () =>
            PlanWrite.RefusedBy(await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken))
            ?? await ApplyAsync(userId, projectId, planId, request, expectedLockVersion, cancellationToken));

    /// <summary>A stale <c>If-Match</c> is told to reload before its fields are validated.</summary>
    private async Task<PlanWrite> ApplyAsync(
        Guid userId,
        Guid projectId,
        Guid planId,
        PlanWriteBody request,
        long? expectedLockVersion,
        CancellationToken cancellationToken)
    {
        if (await db.LivePlanAsync(projectId, planId, cancellationToken) is not { } plan)
        {
            return new PlanWrite.NotFound();
        }

        if (expectedLockVersion is { } expected && expected != plan.LockVersion)
        {
            return new PlanWrite.Stale();
        }

        var stored = PlanScope.OfItems(await db.Set<PlanScopeItem>().AsNoTracking()
            .Where(item => item.PlanId == plan.Id)
            .ToListAsync(cancellationToken));
        var validated = PlanEdit.ValidateUpdate(
            request,
            stored,
            await cases.LiveSuiteIdsAsync(projectId, [.. PlanEdit.RequestedSuiteIds(request), .. stored.AllSuiteIds()], cancellationToken),
            await cases.LiveCaseIdsAsync(projectId, [.. PlanEdit.RequestedCaseIds(request), .. stored.AllCaseIds()], cancellationToken));
        return validated switch
        {
            PlanEdit.Outcome.Valid valid => await SaveAsync(userId, plan, stored, valid.Edit, cancellationToken),
            PlanEdit.Outcome.Invalid invalid => new PlanWrite.Invalid(invalid.Errors),
            _ => throw new InvalidOperationException("Unknown plan validation outcome."),
        };
    }

    /// <summary>
    /// The plan row is saved first: its <c>lock_version</c> serializes two editors before either touches the scope lines. The
    /// snapshot is taken after the edit and holds no status, so a demotion does not change what the version covers.
    /// </summary>
    private async Task<PlanWrite> SaveAsync(
        Guid userId, TestPlanRow plan, PlanScope stored, PlanEdit edit, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var unApproves = plan.Status == PlanStatus.Approved
            && await reviews.ReReviewOnEditAsync(plan.ProjectId, ReviewSubjectType.Plan, cancellationToken);
        plan.ApplyEdit(edit, userId, now);

        var (snapshot, hash) = PlanSnapshot.Of(plan, edit.Scope).Rendered();
        var newest = await db.Set<TestPlanVersion>().AsNoTracking()
            .Where(version => version.PlanId == plan.Id)
            .OrderByDescending(version => version.VersionNo)
            .Select(version => version.ContentHash)
            .FirstOrDefaultAsync(cancellationToken);
        var isNewVersion = hash != newest;
        if (isNewVersion)
        {
            plan.StampVersion(plan.CurrentVersionNo + 1);
        }

        if (unApproves)
        {
            plan.ReturnToDraftWithEdit();
        }

        await db.SaveChangesAsync(cancellationToken);
        if (!edit.Scope.Equals(stored))
        {
            await db.Set<PlanScopeItem>().Where(item => item.PlanId == plan.Id).ExecuteDeleteAsync(cancellationToken);
            db.AddRange(PlanScopeItem.RowsOf(plan.CompanyId, plan.Id, edit.Scope, ids.NewId));
        }

        if (isNewVersion)
        {
            db.Add(TestPlanVersion.Of(ids.NewId(), plan.CompanyId, plan.Id, plan.CurrentVersionNo, snapshot, hash, userId, now));
        }

        Audit(userId, plan, "plan.updated", new JsonObject
        {
            ["key"] = plan.Key,
            ["versionNo"] = plan.CurrentVersionNo,
            ["scopeChanged"] = isNewVersion,
        }, now);
        if (unApproves)
        {
            Audit(userId, plan, "plan.re_review_required", new JsonObject
            {
                ["key"] = plan.Key,
                ["from"] = PlanStatus.Approved,
                ["to"] = PlanStatus.Draft,
                ["reason"] = "EDIT_AFTER_APPROVAL",
            }, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        var view = await views.ViewOfAsync(plan, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new PlanWrite.Updated(view);
    }

    private void Audit(Guid userId, TestPlanRow plan, string action, JsonObject changes, DateTimeOffset now) =>
        db.Add(AuditEventEntity.Record(
            ids.NewId(), plan.CompanyId, plan.ProjectId, userId, token.Token?.TokenId, action, "test_plan", [plan.Id],
            changes.ToJsonString(), now));
}
