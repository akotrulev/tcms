namespace Tcms.Identity.Pending;

/// <summary>Plan 026 Q1's stand-in for B2's evaluator: every question answers <see cref="NotImplementedException"/>.</summary>
internal sealed class PendingPermissionEvaluator : IPermissionEvaluator
{
    public Task<PermissionSet> EvaluateAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task<PermissionSet> EvaluateCompanyWideAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task<PermissionSet> EvaluateInstanceWideAsync(Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public Task<PermissionQualifier> QualifierOfAsync(
        Guid userId, Guid projectId, string permissionKey, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B2");

    public void ForgetMemoizedAnswers() => throw new NotImplementedException("B2");
}
