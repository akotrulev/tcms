namespace Tcms.Project.Pending;

/// <summary>Plan 026 Q5's stand-in for B7's issue-key allocator.</summary>
internal sealed class PendingProjectKeys : IProjectKeys
{
    public Task<ProjectKeyAllocation> AllocateAsync(Guid projectId, int count, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B7");
}
