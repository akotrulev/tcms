using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using ClientEntity = Tcms.Crm.Persistence.Client;

namespace Tcms.Crm;

internal static class ClientQueries
{
    /// <summary>Saves, or answers false when another writer took a row's <c>lock_version</c> first and nothing was written.</summary>
    public static async Task<bool> TrySaveAsync(this TcmsDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    /// <summary>
    /// The clients something new may be started for, by name. The project picker and <c>IClientDirectory</c> share it, so the status
    /// filter and the order cannot differ between them.
    /// </summary>
    public static Task<List<ClientRef>> ActiveClientsAsync(this TcmsDbContext db, CancellationToken cancellationToken) =>
        db.Set<ClientEntity>()
            .Where(client => client.Status == ClientStatuses.Active)
            .OrderBy(client => client.Name).ThenBy(client => client.Id)
            .Select(client => new ClientRef(client.Id, client.Name))
            .ToListAsync(cancellationToken);
}
