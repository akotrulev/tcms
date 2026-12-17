namespace Tcms.Project;

/// <summary>
/// The clients a project may be for — the Java <c>ClientDirectory</c>, a port <c>Tcms.Project</c> declares and <c>crm</c>
/// implements (plan 032); <see cref="Pending.PendingClientDirectory"/> until then. Every question is asked in the scope's
/// company, so another company's client is absent, never an error.
/// </summary>
/// <remarks>
/// Only the two questions the project module asks are declared; the Java's <c>activeClients</c> and <c>contactsOf</c> are
/// asked by modules plan 032 ports, which adds them with their first consumer.
/// </remarks>
public interface IClientDirectory
{
    /// <summary>The name of each of <paramref name="clientIds"/> the active company holds; any other id is absent.</summary>
    Task<IReadOnlyDictionary<Guid, string>> NamesOfAsync(IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken);

    /// <summary>Whether <paramref name="clientId"/> is a client of the active company.</summary>
    Task<bool> ExistsInCompanyAsync(Guid clientId, CancellationToken cancellationToken);
}
