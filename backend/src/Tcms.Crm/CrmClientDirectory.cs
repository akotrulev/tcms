using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ClientEntity = Tcms.Crm.Persistence.Client;
using ContactEntity = Tcms.Crm.Persistence.ClientContact;
using ContactView = Tcms.Http.Contract.ClientContact;

namespace Tcms.Crm;

/// <summary>
/// <c>crm</c>'s answer to <see cref="IClientDirectory"/> — the Java <c>CrmClientDirectory</c>. It resolves and does not authorize:
/// the caller has already gated. Every question runs under the company filter and RLS. With Clients switched off it answers
/// no names, which is what drops the client from every project read (plan 050).
/// </summary>
internal sealed class CrmClientDirectory(TcmsDbContext db, ICompanyModules modules) : IClientDirectory
{
    public async Task<IReadOnlyDictionary<Guid, string>> NamesOfAsync(
        IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken) =>
        clientIds.Count == 0 || !await modules.IsOnAsync(CompanyModule.Clients, cancellationToken)
            ? new Dictionary<Guid, string>()
            : await db.Set<ClientEntity>()
                .Where(client => clientIds.Contains(client.Id))
                .ToDictionaryAsync(client => client.Id, client => client.Name, cancellationToken);

    public Task<bool> ExistsInCompanyAsync(Guid clientId, CancellationToken cancellationToken) =>
        db.Set<ClientEntity>().AnyAsync(client => client.Id == clientId, cancellationToken);

    public async Task<IReadOnlyList<ClientRef>> ActiveClientsAsync(CancellationToken cancellationToken) =>
        await db.ActiveClientsAsync(cancellationToken);

    public async Task<IReadOnlyList<ContactView>> ContactsOfAsync(Guid clientId, CancellationToken cancellationToken)
    {
        if (!await ExistsInCompanyAsync(clientId, cancellationToken))
        {
            return [];
        }

        var contacts = await db.Set<ContactEntity>().AsNoTracking()
            .Where(contact => contact.ClientId == clientId)
            .OrderBy(contact => contact.Name).ThenBy(contact => contact.Id)
            .ToListAsync(cancellationToken);
        return [.. contacts.Select(ClientViews.Of)];
    }
}
