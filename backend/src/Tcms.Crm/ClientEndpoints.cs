using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Crm;

/// <summary>
/// <c>/clients</c> and its contacts — the Java <c>ClientController</c>. The caller is the session's subject and the company the
/// session's, never a parameter.
/// </summary>
public static class ClientEndpoints
{
    private const string Client = "/clients/{clientId:guid}";
    private const string Contact = Client + "/contacts/{contactId:guid}";

    private const string NotRead = "You do not have permission to see this company's clients.";
    private const string NotContacts = "You do not have permission to edit a client's contacts.";

    public static RouteGroupBuilder MapClientEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Clients);
        module.MapGet("/clients", ListAsync);
        module.MapPost("/clients", CreateAsync);
        module.MapGet(Client, ReadAsync);
        module.MapPut(Client, UpdateAsync);
        module.MapDelete(Client, DeleteAsync);
        module.MapPost(Client + "/contacts", AddContactAsync);
        module.MapPut(Contact, UpdateContactAsync);
        module.MapDelete(Contact, RemoveContactAsync);
        return api;
    }

    /// <summary>
    /// No <c>status</c> lists ACTIVE, as does an empty one. <c>ALL</c> — and any value that names no status — filters nothing: an
    /// unknown value narrowing to nothing would answer "no clients" for a typo.
    /// </summary>
    internal static string? StatusFilter(string? status) =>
        string.IsNullOrEmpty(status) ? ClientStatuses.Active : ClientStatuses.IsKnown(status) ? status : null;

    internal static async Task<IResult> ListAsync(
        HttpContext http, ClientService clients, string? status, string? accountManagerId, CancellationToken cancellationToken)
    {
        Guid? managerId = null;
        if (!string.IsNullOrEmpty(accountManagerId))
        {
            if (!Guid.TryParse(accountManagerId, out var parsed))
            {
                return ContainerProblems.For(StatusCodes.Status400BadRequest);
            }

            managerId = parsed;
        }

        return CrmResults.Answer(
            await clients.ListAsync(http.User.UserId(), StatusFilter(status), managerId, cancellationToken), NotRead);
    }

    internal static async Task<IResult> ReadAsync(
        Guid clientId, HttpContext http, ClientService clients, CancellationToken cancellationToken) =>
        CrmResults.Answer(await clients.ReadAsync(http.User.UserId(), clientId, cancellationToken), NotRead);

    internal static async Task<IResult> CreateAsync(
        ClientBody body, HttpContext http, ClientService clients, CancellationToken cancellationToken) =>
        IsReadable(body)
            ? CrmResults.Answer(
                await clients.CreateAsync(http.User.UserId(), body, cancellationToken),
                "You do not have permission to record a client.",
                StatusCodes.Status201Created)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> UpdateAsync(
        Guid clientId, ClientBody body, HttpContext http, ClientService clients, CancellationToken cancellationToken) =>
        IsReadable(body)
            ? CrmResults.Answer(
                await clients.UpdateAsync(http.User.UserId(), clientId, body, cancellationToken),
                "You do not have permission to edit a client.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> DeleteAsync(
        Guid clientId, HttpContext http, ClientService clients, CancellationToken cancellationToken) =>
        CrmResults.Answer(
            await clients.DeleteAsync(http.User.UserId(), clientId, cancellationToken),
            "You do not have permission to delete a client.");

    internal static async Task<IResult> AddContactAsync(
        Guid clientId, ClientContactBody body, HttpContext http, ClientService clients, CancellationToken cancellationToken) =>
        CrmResults.Answer(
            await clients.AddContactAsync(http.User.UserId(), clientId, body, cancellationToken),
            NotContacts,
            StatusCodes.Status201Created);

    internal static async Task<IResult> UpdateContactAsync(
        Guid clientId, Guid contactId, ClientContactBody body, HttpContext http, ClientService clients,
        CancellationToken cancellationToken) =>
        CrmResults.Answer(
            await clients.UpdateContactAsync(http.User.UserId(), clientId, contactId, body, cancellationToken), NotContacts);

    internal static async Task<IResult> RemoveContactAsync(
        Guid clientId, Guid contactId, HttpContext http, ClientService clients, CancellationToken cancellationToken) =>
        CrmResults.Answer(
            await clients.RemoveContactAsync(http.User.UserId(), clientId, contactId, cancellationToken), NotContacts);

    /// <summary>A status the contract does not list is a body that cannot be read, not a field error.</summary>
    private static bool IsReadable(ClientBody body) => body.Status is null || ClientStatuses.IsKnown(body.Status);
}
