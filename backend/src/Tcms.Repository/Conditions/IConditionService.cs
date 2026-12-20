namespace Tcms.Repository.Conditions;

/// <summary>Adding to a project's condition library. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IConditionService
{
    Task<ConditionWrite> CreateAsync(Guid userId, Guid projectId, ConditionBody request, CancellationToken cancellationToken);
}
