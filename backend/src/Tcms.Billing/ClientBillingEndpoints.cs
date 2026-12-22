using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Billing;

/// <summary>
/// <c>GET /clients/{clientId}/billing</c> — the Java <c>ClientBillingController</c>: the one path under a <c>clients</c> URL that
/// this module answers, because the answer is invoices and hours.
/// </summary>
public static class ClientBillingEndpoints
{
    public static RouteGroupBuilder MapClientBillingEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Billing);
        module.MapGet("/clients/{clientId:guid}/billing", ReadAsync);
        return api;
    }

    internal static async Task<IResult> ReadAsync(
        Guid clientId, HttpContext http, ClientBillingService billing, CancellationToken cancellationToken) =>
        BillingResults.Answer(
            await billing.ReadAsync(http.User.UserId(), clientId, cancellationToken),
            "You do not have permission to see this client.");
}
