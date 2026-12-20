using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Repository.Lifecycle;

/// <summary>
/// Quarantining a flaky test, and letting it back into the gate: the only writer of <c>case_flake</c>'s four authored columns (the Java
/// <c>CaseQuarantineService</c>).
/// </summary>
/// <remarks>
/// <para>
/// The gate is <c>project:contribute</c>, and no key was invented. Automation Service does not hold it, so a leaked CI token can post results and
/// cannot quarantine a test to stop its own red results from gating.
/// </para>
/// <para>
/// The reason is required to quarantine and never to release, and a release that finds no row answers success without creating one: a row whose
/// every column is a default is a claim the recompute has not made yet. The audit row keeps the reason, since <c>case_flake</c> keeps only the
/// current one and a release clears it.
/// </para>
/// </remarks>
internal sealed class CaseQuarantineService(
    TcmsDbContext db,
    ProjectScope scope,
    CaseOwners owners,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Contribute = "project:contribute";
    private const string AuditTarget = "test_case";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<QuarantineWrite> SetAsync(
        Guid userId, Guid projectId, Guid caseId, bool quarantined, string? reason, CancellationToken cancellationToken) =>
        await scope.WriteGateAsync(userId, projectId, Contribute, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await ApplyAsync(userId, projectId, caseId, quarantined, reason?.Trim(), cancellationToken),
            ProjectScope.Gate.Denied => new QuarantineWrite.Forbidden(),
            _ => new QuarantineWrite.NotFound(),
        };

    private async Task<QuarantineWrite> ApplyAsync(
        Guid userId, Guid projectId, Guid caseId, bool quarantined, string? reason, CancellationToken cancellationToken)
    {
        if (quarantined && string.IsNullOrEmpty(reason))
        {
            return new QuarantineWrite.Invalid(
                "reason",
                "Say why this test is being quarantined. The reason is what makes the quarantine reviewable by somebody who did not make the decision.");
        }

        if (await CaseDetailService.LiveInProjectAsync(db, projectId, caseId, cancellationToken) is not { } testCase)
        {
            return new QuarantineWrite.NotFound();
        }

        var now = time.GetUtcNow();
        var existing = await db.Set<CaseFlake>().FirstOrDefaultAsync(flake => flake.CaseId == caseId, cancellationToken);
        if (existing is null && !quarantined)
        {
            return await DoneAsync(CaseFlake.Unscored(caseId, CompanyId, projectId, now), cancellationToken);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var flake = existing ?? db.Add(CaseFlake.Unscored(caseId, CompanyId, projectId, now)).Entity;
        if (quarantined)
        {
            flake.Quarantine(reason!, userId, now);
        }
        else
        {
            flake.Release();
        }

        var changes = new JsonObject { ["key"] = testCase.Key };
        if (quarantined)
        {
            changes["reason"] = reason;
        }

        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId,
            quarantined ? "case.quarantined" : "case.quarantine_released", AuditTarget, [caseId], changes.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DoneAsync(flake, cancellationToken);
    }

    private async Task<QuarantineWrite> DoneAsync(CaseFlake flake, CancellationToken cancellationToken)
    {
        var people = flake.QuarantinedBy is { } decider
            ? await owners.ResolveAsync(CompanyId, [decider], cancellationToken)
            : null;
        return new QuarantineWrite.Done(FlakeViews.Of(flake, people?[flake.QuarantinedBy]));
    }
}
