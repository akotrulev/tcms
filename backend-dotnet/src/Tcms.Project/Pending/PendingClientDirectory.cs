namespace Tcms.Project.Pending;

/// <summary>
/// Plan 026 B7's stand-in for plan 032's <c>CrmClientDirectory</c>. Asked only for a project that names a client, so a
/// company with no clients never reaches it.
/// </summary>
internal sealed class PendingClientDirectory : IClientDirectory
{
    public Task<IReadOnlyDictionary<Guid, string>> NamesOfAsync(IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken) =>
        throw new NotImplementedException("032");

    public Task<bool> ExistsInCompanyAsync(Guid clientId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("032");
}
