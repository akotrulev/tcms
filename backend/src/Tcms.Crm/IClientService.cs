namespace Tcms.Crm;

/// <summary>Clients and their contacts. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IClientService
{
    Task<CrmOutcome<IReadOnlyList<Tcms.Http.Contract.Client>>> ListAsync(Guid userId, string? status, Guid? accountManagerId, CancellationToken cancellationToken);

    Task<CrmOutcome<Tcms.Http.Contract.ClientDetail>> ReadAsync(Guid userId, Guid clientId, CancellationToken cancellationToken);

    Task<CrmOutcome<Tcms.Http.Contract.Client>> CreateAsync(Guid userId, ClientBody body, CancellationToken cancellationToken);

    Task<CrmOutcome<Tcms.Http.Contract.ClientContact>> AddContactAsync(Guid userId, Guid clientId, ClientContactBody body, CancellationToken cancellationToken);
}
