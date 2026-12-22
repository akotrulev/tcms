using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using CaseStatusEntity = Tcms.Project.Persistence.CaseStatus;
using CaseStatusView = Tcms.Http.Contract.CaseStatus;
using DimensionEntity = Tcms.Project.Persistence.ClassificationDimension;
using DimensionView = Tcms.Http.Contract.ClassificationDimension;
using ValueEntity = Tcms.Project.Persistence.ClassificationValue;
using ValueView = Tcms.Http.Contract.ClassificationValue;

namespace Tcms.Project;

/// <summary>
/// A project's two vocabularies, behind the project read gate — the Java <c>ProjectConfigurationService</c>: the
/// classification dimensions that apply to it (the company's shared axes and its own Area and Audience lists, indistinguishable on the
/// wire) and its execution statuses. Null is the bodiless 404 for all three unreachable reasons alike.
/// </summary>
internal sealed class ProjectConfigurationService(TcmsDbContext db, ProjectGate gate)
{
    public async Task<IReadOnlyList<DimensionView>?> FindClassificationAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        await gate.VisibleAsync(userId, projectId, cancellationToken) is { } project
            ? await ClassificationOfAsync(project.Id, cancellationToken)
            : null;

    public async Task<IReadOnlyList<CaseStatusView>?> FindStatusesAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (await gate.VisibleAsync(userId, projectId, cancellationToken) is not { } project)
        {
            return null;
        }

        var statuses = await db.Set<CaseStatusEntity>().AsNoTracking()
            .Where(status => status.ProjectId == project.Id)
            .OrderBy(status => status.Position).ThenBy(status => status.Name).ThenBy(status => status.Id)
            .ToListAsync(cancellationToken);
        return statuses.Select(ViewOf).ToList();
    }

    /// <summary>
    /// A status on the wire. The contract requires a colour while the column is nullable; the seed sets every one and nothing
    /// else writes a status yet, so a null is a data defect, and it fails loudly rather than rendering as a state.
    /// </summary>
    internal static CaseStatusView ViewOf(CaseStatusEntity status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return new CaseStatusView(
            color: status.Color ?? throw new InvalidOperationException(
                $"Status {status.Id} has no colour; the contract requires one and only the project seed writes statuses."),
            countsAsPass: status.CountsAsPass,
            id: status.Id,
            isFinal: status.IsFinal,
            kind: ContractEnum.Parse<StatusKind>(status.Kind),
            name: status.Name);
    }

    internal static ValueView ViewOf(ValueEntity value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new ValueView(value.Color, value.Id, value.Name, value.ParentId, value.Path.ToString());
    }

    internal async Task<IReadOnlyList<DimensionView>> ClassificationOfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var dimensions = await ClassificationDimensions.ForProject(db, projectId).AsNoTracking().ToListAsync(cancellationToken);
        if (dimensions.Count == 0)
        {
            return [];
        }

        Guid[] dimensionIds = [.. dimensions.Select(dimension => dimension.Id)];
        var values = await ClassificationDimensions.LiveValuesOf(db, dimensionIds).AsNoTracking().ToListAsync(cancellationToken);
        var byDimension = values.ToLookup(value => value.DimensionId);
        return dimensions.Select(dimension => ViewOf(dimension, byDimension[dimension.Id])).ToList();
    }

    private static DimensionView ViewOf(DimensionEntity dimension, IEnumerable<ValueEntity> values) =>
        new(
            appliesTo: ContractEnum.Parse<ClassificationDimensionAppliesTo>(dimension.AppliesTo),
            cardinality: ContractEnum.Parse<ClassificationDimensionCardinality>(dimension.Cardinality),
            hierarchical: dimension.Hierarchical,
            id: dimension.Id,
            key: dimension.Key,
            locked: dimension.Locked,
            name: dimension.Name,
            values: values.Select(ViewOf).ToList());
}
