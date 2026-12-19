using Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// The clients a project may be for, asked by the modules that may not see <c>crm</c>'s rows — the Java <c>ClientDirectory</c>,
/// declared here and implemented by <c>Tcms.Crm</c>. Every question is asked in the scope's company, so another company's client is
/// absent, never an error. It resolves and does not authorize.
/// </summary>
public interface IClientDirectory
{
    /// <summary>
    /// The name of each of <paramref name="clientIds"/> the active company holds; any other id is absent. An empty set asks nothing.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string>> NamesOfAsync(IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken);

    /// <summary>
    /// Whether <paramref name="clientId"/> is a client of the active company. The foreign key is not this check: referential
    /// integrity ignores RLS.
    /// </summary>
    Task<bool> ExistsInCompanyAsync(Guid clientId, CancellationToken cancellationToken);

    /// <summary>Every ACTIVE client of the active company, by name.</summary>
    Task<IReadOnlyList<ClientRef>> ActiveClientsAsync(CancellationToken cancellationToken);

    /// <summary>The client's contacts in the client page's order (by name); empty for a client the company cannot see.</summary>
    Task<IReadOnlyList<ClientContact>> ContactsOfAsync(Guid clientId, CancellationToken cancellationToken);
}
