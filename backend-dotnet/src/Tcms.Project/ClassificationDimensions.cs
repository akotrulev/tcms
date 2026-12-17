using Tcms.Tenancy.Persistence;
using DimensionEntity = Tcms.Project.Persistence.ClassificationDimension;
using ValueEntity = Tcms.Project.Persistence.ClassificationValue;

namespace Tcms.Project;

/// <summary>
/// The two classification queries the read and the writes share — the Java <c>findForProject</c> and
/// <c>findLiveForDimensions</c> — so "which dimensions apply to this project" has one answer.
/// </summary>
internal static class ClassificationDimensions
{
    /// <summary>The company's dimensions (no project) and this project's own, by position then key.</summary>
    public static IQueryable<DimensionEntity> ForProject(TcmsDbContext db, Guid projectId) =>
        db.Set<DimensionEntity>()
            .Where(dimension => dimension.ProjectId == null || dimension.ProjectId == projectId)
            .OrderBy(dimension => dimension.Position).ThenBy(dimension => dimension.Key).ThenBy(dimension => dimension.Id);

    /// <summary>The values of <paramref name="dimensionIds"/> not retired, by position then name.</summary>
    public static IQueryable<ValueEntity> LiveValuesOf(TcmsDbContext db, IReadOnlyCollection<Guid> dimensionIds) =>
        db.Set<ValueEntity>()
            .Where(value => dimensionIds.Contains(value.DimensionId) && value.DeletedAt == null)
            .OrderBy(value => value.Position).ThenBy(value => value.Name).ThenBy(value => value.Id);
}
