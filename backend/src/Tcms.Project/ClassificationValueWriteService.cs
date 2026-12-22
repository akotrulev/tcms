using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using DimensionEntity = Tcms.Project.Persistence.ClassificationDimension;
using ValueEntity = Tcms.Project.Persistence.ClassificationValue;

namespace Tcms.Project;

/// <summary>
/// Adding, renaming and retiring a classification value — the Java <c>ClassificationValueWriteService</c>. The permission is
/// read from the stored dimension, never named by the request: the project's own Area and Audience lists needs <c>project:settings</c>,
/// the company's shared axes <c>company:vocabulary</c> at company scope. A dimension or value this project does not have is
/// a 404, decided before any permission is asked.
/// </summary>
internal sealed class ClassificationValueWriteService(
    TcmsDbContext db,
    ProjectGate gate,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : IClassificationValueWriteService
{
    private const string ProjectSettings = "project:settings";
    private const string CompanyVocabulary = "company:vocabulary";
    private const string AuditTarget = "classification_value";

    public async Task<ClassificationWrite> CreateAsync(
        Guid userId, Guid projectId, ClassificationValueBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (await gate.ReachableForWriteAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return new ClassificationWrite.NotFound();
        }

        var dimensions = await ClassificationDimensions.ForProject(db, project.Id).AsNoTracking().ToListAsync(cancellationToken);
        if (dimensions.FirstOrDefault(dimension => dimension.Id == body.DimensionId) is not { } dimension)
        {
            return new ClassificationWrite.NotFound();
        }

        if (!await gate.HoldsAsync(userId, project.Id, PermissionFor(dimension), cancellationToken))
        {
            return new ClassificationWrite.Forbidden();
        }

        var live = await LiveVocabularyAsync(dimensions, cancellationToken);
        var validated = ClassificationValueEdit.ValidateCreate(body, dimension.Id, live);
        if (validated is ClassificationValueEdit.Outcome.Invalid invalid)
        {
            return new ClassificationWrite.Invalid(invalid.Errors);
        }

        var edit = ((ClassificationValueEdit.Outcome.Valid)validated).Edit;
        var siblings = live.Where(value => value.DimensionId == dimension.Id).ToList();
        var parentPath = siblings.FirstOrDefault(value => value.Id == edit.ParentId)?.Path.ToString();
        var position = siblings.Where(value => value.ParentId == edit.ParentId).Select(value => value.Position + 1).DefaultIfEmpty(0).Max();
        var now = time.GetUtcNow();
        var created = ValueEntity.Create(
            ids.NewId(), CompanyId, dimension.Id, edit.ParentId, parentPath, edit.Name, edit.Color, position);
        db.Add(created);
        db.Add(Audit(project.Id, userId, "classification_value.created", created, now));
        await db.SaveChangesAsync(cancellationToken);
        return new ClassificationWrite.Created(ProjectConfigurationService.ViewOf(created));
    }

    /// <summary>Renames or recolours a value; a differing parent or dimension is refused, not ignored.</summary>
    public async Task<ClassificationWrite> UpdateAsync(
        Guid userId, Guid projectId, Guid valueId, ClassificationValueBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        switch (await GateOnValueAsync(userId, projectId, valueId, cancellationToken))
        {
            case ValueGate.Allowed { ProjectId: var projectIdGated, Value: var value, Live: var live }:
                var validated = ClassificationValueEdit.ValidateEdit(body, value, live);
                if (validated is ClassificationValueEdit.Outcome.Invalid invalid)
                {
                    return new ClassificationWrite.Invalid(invalid.Errors);
                }

                var edit = ((ClassificationValueEdit.Outcome.Valid)validated).Edit;
                value.Rename(edit.Name, edit.Color);
                db.Add(Audit(projectIdGated, userId, "classification_value.renamed", value, time.GetUtcNow()));
                await db.SaveChangesAsync(cancellationToken);
                return new ClassificationWrite.Updated(ProjectConfigurationService.ViewOf(value));
            case ValueGate.Refused { Outcome: var refused }:
                return refused;
            default:
                throw new InvalidOperationException("Unmapped classification gate.");
        }
    }

    /// <summary>Retires a value — soft, and refused while live children sit under it. A retired value is a 404.</summary>
    public async Task<ClassificationWrite> RetireAsync(Guid userId, Guid projectId, Guid valueId, CancellationToken cancellationToken)
    {
        switch (await GateOnValueAsync(userId, projectId, valueId, cancellationToken))
        {
            case ValueGate.Allowed { ProjectId: var projectIdGated, Value: var value, Live: var live }:
                var children = live.Count(candidate => candidate.ParentId == value.Id);
                if (children > 0)
                {
                    return new ClassificationWrite.HasChildren(children);
                }

                var now = time.GetUtcNow();
                value.Retire(now);
                db.Add(Audit(projectIdGated, userId, "classification_value.retired", value, now));
                await db.SaveChangesAsync(cancellationToken);
                return new ClassificationWrite.Retired();
            case ValueGate.Refused { Outcome: var refused }:
                return refused;
            default:
                throw new InvalidOperationException("Unmapped classification gate.");
        }
    }

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private static RequiredPermission PermissionFor(DimensionEntity dimension) =>
        dimension.ProjectId is null
            ? RequiredPermission.InCompany(CompanyVocabulary)
            : RequiredPermission.OnProject(ProjectSettings);

    /// <summary>The project's read gate, then the live value it names (404 otherwise), then the permission its dimension needs.</summary>
    private async Task<ValueGate> GateOnValueAsync(Guid userId, Guid projectId, Guid valueId, CancellationToken cancellationToken)
    {
        if (await gate.ReachableForWriteAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return new ValueGate.Refused(new ClassificationWrite.NotFound());
        }

        var dimensions = await ClassificationDimensions.ForProject(db, project.Id).AsNoTracking().ToListAsync(cancellationToken);
        var live = await LiveVocabularyAsync(dimensions, cancellationToken);
        if (live.FirstOrDefault(value => value.Id == valueId) is not { } value)
        {
            return new ValueGate.Refused(new ClassificationWrite.NotFound());
        }

        var dimension = dimensions.Single(candidate => candidate.Id == value.DimensionId);
        return await gate.HoldsAsync(userId, project.Id, PermissionFor(dimension), cancellationToken)
            ? new ValueGate.Allowed(project.Id, value, live)
            : new ValueGate.Refused(new ClassificationWrite.Forbidden());
    }

    /// <summary>The live values of every dimension that applies to the project, tracked so a write changes one in place.</summary>
    private async Task<IReadOnlyList<ValueEntity>> LiveVocabularyAsync(
        IReadOnlyList<DimensionEntity> dimensions, CancellationToken cancellationToken) =>
        dimensions.Count == 0
            ? []
            : await ClassificationDimensions.LiveValuesOf(db, [.. dimensions.Select(dimension => dimension.Id)])
                .ToListAsync(cancellationToken);

    private AuditEventEntity Audit(Guid projectId, Guid userId, string action, ValueEntity value, DateTimeOffset now) =>
        AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, action, AuditTarget, [value.Id],
            new JsonObject { ["dimensionId"] = value.DimensionId.ToString(), ["name"] = value.Name }.ToJsonString(), now);

    private abstract record ValueGate
    {
        private ValueGate()
        {
        }

        public sealed record Allowed(Guid ProjectId, ValueEntity Value, IReadOnlyList<ValueEntity> Live) : ValueGate;

        public sealed record Refused(ClassificationWrite Outcome) : ValueGate;
    }
}
