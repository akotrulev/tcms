using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DefinitionRow = Tcms.Reporting.Persistence.ReportDefinition;

namespace Tcms.Reporting;

/// <summary>
/// Saved reports: list mine, save one, delete one — the Java <c>ReportDefinitionService</c>. A definition is its owner's alone, so
/// the caller's id is a predicate on every query; somebody else's row is the same 404 as no row. All three cost
/// <c>project:contribute</c>, the writes included: nothing leaves the server and the row is visible to one person.
/// </summary>
internal sealed class ReportDefinitionService(
    TcmsDbContext db,
    ProjectScope scope,
    ReportTypes types,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The caller's saved reports for this project, newest first.</summary>
    public async Task<DefinitionOutcome> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (await RefusedAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var rows = await db.Set<DefinitionRow>().AsNoTracking()
            .Where(row => row.ProjectId == projectId && row.OwnerId == userId)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .ToListAsync(cancellationToken);
        var owner = await OwnerAsync(userId, cancellationToken);
        return new DefinitionOutcome.Listed([.. rows.Select(row => View(row, owner))]);
    }

    public async Task<DefinitionOutcome> CreateAsync(
        Guid userId, Guid projectId, ReportDefinitionBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (await RefusedAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var errors = ReportDefinitionRules.Refusals(types, body);
        if (errors.Count > 0 || body is not { Type: { } type, Name: { } name })
        {
            return new DefinitionOutcome.Invalid(errors);
        }

        var row = DefinitionRow.Create(
            ids.NewId(),
            CompanyId,
            projectId,
            type.Trim(),
            name.Trim(),
            ReportDefinitionRules.ParametersText(body),
            userId,
            time.GetUtcNow());
        db.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new DefinitionOutcome.Saved(View(row, await OwnerAsync(userId, cancellationToken)));
    }

    /// <summary>
    /// Deletes one. The jobs it produced and the files they wrote survive as ad-hoc ones: both foreign keys are
    /// <c>ON DELETE SET NULL</c>.
    /// </summary>
    public async Task<DefinitionOutcome> DeleteAsync(
        Guid userId, Guid projectId, Guid definitionId, CancellationToken cancellationToken)
    {
        if (await RefusedAsync(userId, projectId, cancellationToken) is { } refused)
        {
            return refused;
        }

        var deleted = await db.Set<DefinitionRow>()
            .Where(row => row.Id == definitionId && row.ProjectId == projectId && row.OwnerId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? new DefinitionOutcome.NotFound() : new DefinitionOutcome.Deleted();
    }

    private async Task<DefinitionOutcome?> RefusedAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, ReportPermissions.View, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => null,
            ProjectScope.Gate.Denied => new DefinitionOutcome.Forbidden(),
            _ => new DefinitionOutcome.NotFound(),
        };

    // report_definition.owner_id points at app_user with no cascade, and the view's owner is required: an account
    // that has since gone is named as what it is rather than invented.
    private async Task<UserRef> OwnerAsync(Guid userId, CancellationToken cancellationToken)
    {
        var resolved = await people.ResolveAsync(CompanyId, [userId], cancellationToken);
        return resolved.TryGetValue(userId, out var person) ? person : new UserRef(null, "Former member", string.Empty, userId);
    }

    private static ReportDefinition View(DefinitionRow row, UserRef owner) =>
        new(row.Id, row.Name, owner, JsonElement.Parse(row.Parameters), row.Type);
}
