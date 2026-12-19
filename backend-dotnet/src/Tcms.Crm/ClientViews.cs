using Tcms.Http;
using Tcms.Http.Contract;
using ClientEntity = Tcms.Crm.Persistence.Client;
using ClientView = Tcms.Http.Contract.Client;
using ContactEntity = Tcms.Crm.Persistence.ClientContact;
using ContactView = Tcms.Http.Contract.ClientContact;

namespace Tcms.Crm;

/// <summary>The rows as the contract serves them. No rate, cost, invoice or hours member exists on any of them.</summary>
internal static class ClientViews
{
    /// <param name="projectCount">Archived projects included: it is the number a delete is refused on.</param>
    public static ClientView Of(ClientEntity client, UserRef? accountManager, int projectCount, int contactCount) => new(
        accountManager: accountManager,
        contactCount: contactCount,
        createdAt: new DateTimeOffset(DateTime.SpecifyKind(client.CreatedAt, DateTimeKind.Utc)),
        id: client.Id,
        industry: client.Industry,
        location: client.Location,
        name: client.Name,
        notes: client.Notes,
        projectCount: projectCount,
        status: ContractEnum.Parse<ClientStatus>(client.Status));

    public static ContactView Of(ContactEntity contact) =>
        new(email: contact.Email, id: contact.Id, name: contact.Name, phone: contact.Phone, role: contact.Role);
}
