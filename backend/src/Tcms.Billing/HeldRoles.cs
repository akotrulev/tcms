namespace Tcms.Billing;

/// <summary>Every role each person of a batch is staffed with: per project where a grant names one, else company-wide.</summary>
internal sealed record HeldRoles(
    IReadOnlyDictionary<(Guid PersonId, Guid ProjectId), IReadOnlySet<Guid>> Named,
    IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> Inherited)
{
    private static readonly IReadOnlySet<Guid> None = new HashSet<Guid>();

    /// <summary>
    /// The roles this person holds on this project. A grant naming the project replaces the company-wide ones and is never added to
    /// them (roles spec §A1.1): a union would price somebody at the rate of a role they were moved out of.
    /// </summary>
    public IReadOnlySet<Guid> On(Guid personId, Guid projectId) =>
        Named.TryGetValue((personId, projectId), out var onProject) ? onProject : Inherited.GetValueOrDefault(personId, None);
}
