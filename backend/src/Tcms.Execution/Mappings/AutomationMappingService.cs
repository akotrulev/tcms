using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Execution.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Execution.Mappings;

/// <summary>
/// The names a person has bound to cases — the Java <c>AutomationMappingService</c>. Listing needs <c>project:read</c>; a write
/// needs <c>project:contribute</c>, which a CI token does not hold: one that did could bind a failing test to a throwaway case.
/// </summary>
internal sealed class AutomationMappingService(
    TcmsDbContext db,
    ProjectScope scope,
    ICaseFacts cases,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string Read = "project:read";
    private const string Contribute = "project:contribute";
    private const string AuditTarget = "automation_key_mapping";
    private const string NameConstraint = "uq_automation_mapping";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<AutomationMappingWrite> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, Read, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var rows = await db.Set<AutomationKeyMapping>().AsNoTracking()
            .Where(mapping => mapping.ProjectId == projectId)
            .OrderBy(mapping => mapping.NormalizedTestName)
            .ToListAsync(cancellationToken);
        return new AutomationMappingWrite.Listed(await RenderAsync(projectId, rows, cancellationToken));
    }

    public async Task<AutomationMappingWrite> ConfirmAsync(
        Guid userId, Guid projectId, AutomationMappingBody body, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, Contribute, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        var liveCase = body.CaseId is { } named
            && (await cases.LiveCaseIdsAsync(projectId, [named], cancellationToken)).Contains(named);
        if (AutomationMappingEdit.Refusals(body, liveCase) is { Count: > 0 } errors)
        {
            return new AutomationMappingWrite.Invalid(errors);
        }

        try
        {
            return await UpsertAsync(userId, projectId, body, cancellationToken);
        }
        catch (DbUpdateException race) when (race is DbUpdateConcurrencyException
            || race.InnerException is PostgresException { ConstraintName: NameConstraint })
        {
            // Another confirmation of the name landed, or its row went: read it again and write over what is there.
            db.ChangeTracker.Clear();
            return await UpsertAsync(userId, projectId, body, cancellationToken);
        }
    }

    /// <summary>Gone either way: deleting a binding that is not there is not an error.</summary>
    public async Task<AutomationMappingWrite> DeleteAsync(
        Guid userId, Guid projectId, Guid mappingId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync(userId, projectId, Contribute, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        // By project as well as by id: RLS passes a sibling project's row.
        await db.Set<AutomationKeyMapping>()
            .Where(mapping => mapping.Id == mappingId && mapping.ProjectId == projectId)
            .ExecuteDeleteAsync(cancellationToken);
        return new AutomationMappingWrite.Deleted();
    }

    /// <summary>The row and its audit event, saved together.</summary>
    private async Task<AutomationMappingWrite> UpsertAsync(
        Guid userId, Guid projectId, AutomationMappingBody body, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var name = AutomationMappingEdit.NameOf(body);
        var caseId = body.CaseId!.Value;
        var mapping = await db.Set<AutomationKeyMapping>()
            .SingleOrDefaultAsync(row => row.NormalizedTestName == name, cancellationToken);
        var moved = mapping is not null;
        if (mapping is null)
        {
            mapping = AutomationKeyMapping.Confirm(ids.NewId(), CompanyId, projectId, name, caseId, userId, now);
            db.Add(mapping);
        }
        else
        {
            mapping.Reconfirm(projectId, caseId, userId, now);
        }

        var keys = await cases.CaseKeysAsync(projectId, [caseId], cancellationToken);
        var changes = new JsonObject { ["test"] = name, ["case"] = keys.GetValueOrDefault(caseId) ?? string.Empty };
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId,
            // Two acts: binding a new name, and correcting somebody's earlier binding.
            moved ? "automation_mapping.repointed" : "automation_mapping.confirmed",
            AuditTarget, [mapping.Id], changes.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        return new AutomationMappingWrite.Confirmed((await RenderAsync(projectId, [mapping], cancellationToken))[0]);
    }

    private async Task<AutomationMappingWrite?> RefusalAsync(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await scope.WriteGateAsync(userId, projectId, permission, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => null,
            ProjectScope.Gate.Denied => new AutomationMappingWrite.Forbidden(),
            _ => new AutomationMappingWrite.NotFound(),
        };

    /// <summary>With every case key read in one query.</summary>
    private async Task<IReadOnlyList<AutomationMapping>> RenderAsync(
        Guid projectId, IReadOnlyList<AutomationKeyMapping> rows, CancellationToken cancellationToken)
    {
        var keys = await cases.CaseKeysAsync(projectId, [.. rows.Select(row => row.CaseId).Distinct()], cancellationToken);
        return
        [
            .. rows.Select(row => new AutomationMapping(
                row.CaseId,
                keys.GetValueOrDefault(row.CaseId),
                Instant.Of(row.ConfirmedAt),
                row.ConfirmedBy,
                row.Id,
                row.NormalizedTestName)),
        ];
    }
}
