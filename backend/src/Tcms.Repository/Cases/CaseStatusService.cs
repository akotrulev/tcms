using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Cases;

/// <summary>
/// Moving one case along §6g's ladder — submit for review, approve, withdraw, deprecate, revive (the Java <c>CaseStatusService</c>).
/// </summary>
/// <remarks>
/// <para>
/// The permission is read from the row: <see cref="LifecycleLadder.PermissionFor"/> needs both ends of the move and one of them is
/// stored, so a gate that saw only the target would let a Test Engineer rescind a lead's approval by asking for <c>DRAFT</c>. An unreadable
/// status asks the lower key, so a Viewer is refused before learning the vocabulary while a caller who may gets the field error.
/// </para>
/// <para>
/// No <c>If-Match</c>: the request names an absolute target state, so a repeated call is the same call. No version row and no bump of the
/// case's version: the status is not authored content and is not in the hash.
/// </para>
/// </remarks>
internal sealed class CaseStatusService(
    TcmsDbContext db,
    ProjectScope scope,
    CaseRenderer renderer,
    IReviewLadder reviews,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : ICaseStatusService
{
    private const string AuditTarget = "case";

    /// <summary>The two keys a case's ladder asks (<c>BulkOperations.CASE_KEYS</c>): the bulk path prices the same edges with them.</summary>
    internal static readonly LifecycleLadder.Keys Keys = new("case:edit", "case:approve");

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<CaseWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid caseId, CaseStatusBody? request, CancellationToken cancellationToken) =>
        CaseWriteTrace.RunAsync("status", CompanyId, userId, projectId, () =>
            GatedAsync(userId, projectId, caseId, SuiteStatusService.Parse(request?.Status), cancellationToken));

    /// <summary>The audit verb, by where the case landed and, for <c>DRAFT</c>, by where it came from: withdrawing, rescinding and reviving are not one act to a reader.</summary>
    internal static string ActionFor(LifecycleStatus previous, LifecycleStatus target) => target switch
    {
        LifecycleStatus.IN_REVIEW => "case.submitted",
        LifecycleStatus.APPROVED => "case.approved",
        LifecycleStatus.DEPRECATED => "case.deprecated",
        _ => previous switch
        {
            LifecycleStatus.APPROVED => "case.unapproved",
            LifecycleStatus.DEPRECATED => "case.revived",
            _ => "case.withdrawn",
        },
    };

    private async Task<CaseWrite> GatedAsync(
        Guid userId, Guid projectId, Guid caseId, LifecycleStatus? requested, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken)
            || await CaseRows.TrackedLiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } row)
        {
            return new CaseWrite.NotFound();
        }

        var current = ContractEnum.Parse<LifecycleStatus>(row.LifecycleStatus);
        var permission = requested is { } target ? LifecycleLadder.PermissionFor(current, target, Keys) : Keys.Edit;
        if (!await scope.HoldsAsync(userId, projectId, permission, cancellationToken))
        {
            return new CaseWrite.Forbidden();
        }

        if (requested is not { } status)
        {
            return new CaseWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["status"] = ["Choose a status: DRAFT, IN_REVIEW, APPROVED or DEPRECATED."],
            });
        }

        switch (LifecycleLadder.Decide(current, status, "case"))
        {
            case LifecycleLadder.Decision.Refused refused:
                return new CaseWrite.Refused(refused.Message);
            case LifecycleLadder.Decision.Unchanged:
                // 200 with the case and nothing written: a repeated click must not bury the change that happened.
                return new CaseWrite.Updated(await ViewAsync(projectId, row, cancellationToken));
            case LifecycleLadder.Decision.Move move:
                // The review policy gets its say AFTER the ladder agrees the move exists and BEFORE anything is written.
                return await reviews.RefusesAsync(
                        projectId, ReviewSubjectType.Case, row.Id, LifecycleLadder.StandingOf(move.Target), userId, cancellationToken)
                    is { } policy
                    ? new CaseWrite.Refused(policy)
                    : await MoveAsync(userId, projectId, row, current, move.Target, cancellationToken);
            default:
                throw new InvalidOperationException("Unmapped ladder decision.");
        }
    }

    private async Task<CaseWrite> MoveAsync(
        Guid userId, Guid projectId, TestCaseRow row, LifecycleStatus previous, LifecycleStatus target, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        row.MoveToStatus(target.ToString(), userId, now);
        await db.SaveChangesAsync(cancellationToken);

        // Inside this transaction, so the case's status and the record of who reviewed it commit together. The version pinned is the
        // case's current one, which stays the version standing BEFORE this move because a status mints none.
        await reviews.MovedAsync(
            projectId, ReviewSubjectType.Case, row.Id, row.CurrentVersionNo, LifecycleLadder.StandingOf(target), userId, now, cancellationToken);

        // Both ends of the move: "case.approved" alone does not say which state it replaced.
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, ActionFor(previous, target), AuditTarget, [row.Id],
            new JsonObject { ["key"] = row.Key, ["from"] = previous.ToString(), ["to"] = target.ToString() }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        var view = await ViewAsync(projectId, row, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RepositoryTelemetry.CasesWritten.Add(1, new KeyValuePair<string, object?>(RepositoryTelemetry.Operation, "status"));
        return new CaseWrite.Updated(view);
    }

    private async Task<TestCase> ViewAsync(Guid projectId, TestCaseRow row, CancellationToken cancellationToken) =>
        await renderer.RenderAsync(CompanyId, projectId, row, await LiveSuites.OfProjectAsync(db, projectId, cancellationToken), cancellationToken);
}
