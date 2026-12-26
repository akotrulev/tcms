namespace Tcms.Identity;

/// <summary>
/// The union of a user's SYSTEM, COMPANY and PROJECT terms behind the account, membership and company gates —
/// the Java <c>PermissionEvaluator</c>. Company and project questions are asked in the scope's company; answers
/// are memoized for the DI scope (the Java memoized per transaction).
/// </summary>
public interface IPermissionEvaluator
{
    /// <summary>What <paramref name="userId"/> holds on <paramref name="projectId"/> in the scope's company.</summary>
    /// <exception cref="ArgumentException"><paramref name="projectId"/> is empty: that question is
    /// <see cref="EvaluateCompanyWideAsync"/>'s.</exception>
    Task<PermissionSet> EvaluateAsync(Guid userId, Guid projectId, CancellationToken cancellationToken);

    /// <summary>
    /// <see cref="EvaluateAsync"/> for each of <paramref name="projectIds"/>, keyed by project, in a fixed number of
    /// statements. An unknown project, or another company's, holds nothing.
    /// </summary>
    /// <exception cref="ArgumentException">A project id is empty.</exception>
    Task<IReadOnlyDictionary<Guid, PermissionSet>> EvaluateEachProjectAsync(
        Guid userId, IReadOnlyCollection<Guid> projectIds, CancellationToken cancellationToken);

    /// <summary><see cref="EvaluateAsync"/> for each of <paramref name="userIds"/>, keyed by user, in a fixed number of statements.</summary>
    /// <exception cref="ArgumentException"><paramref name="projectId"/> is empty.</exception>
    Task<IReadOnlyDictionary<Guid, PermissionSet>> EvaluateEachUserAsync(
        IReadOnlyCollection<Guid> userIds, Guid projectId, CancellationToken cancellationToken);

    /// <summary>What <paramref name="userId"/> holds company-wide: the SYSTEM and COMPANY terms only.</summary>
    Task<PermissionSet> EvaluateCompanyWideAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>What <paramref name="userId"/> holds instance-wide: the SYSTEM term, needing no company.</summary>
    Task<PermissionSet> EvaluateInstanceWideAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The rows <paramref name="permissionKey"/> covers for <paramref name="userId"/> on <paramref name="projectId"/>.</summary>
    /// <exception cref="ArgumentException">An unknown key, or an empty project id.</exception>
    Task<PermissionQualifier> QualifierOfAsync(Guid userId, Guid projectId, string permissionKey, CancellationToken cancellationToken);

    /// <summary>Drops everything the scope remembers, so a write made in the scope is seen by its next question.</summary>
    void ForgetMemoizedAnswers();
}
