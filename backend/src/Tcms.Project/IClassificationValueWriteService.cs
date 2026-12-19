namespace Tcms.Project;

/// <summary>Adding a classification value. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IClassificationValueWriteService
{
    Task<ClassificationWrite> CreateAsync(Guid userId, Guid projectId, ClassificationValueBody body, CancellationToken cancellationToken);
}
