using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Billing;

/// <summary><c>GET /billing/summary</c> — the Java <c>BillingSummaryController</c>.</summary>
public static class BillingSummaryEndpoints
{
    public static RouteGroupBuilder MapBillingSummaryEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Billing);
        module.MapGet("/billing/summary", ReadAsync);
        return api;
    }

    internal static async Task<IResult> ReadAsync(
        HttpContext http, BillingSummaryService summaries, string? on, CancellationToken cancellationToken) =>
        BillingQuery.TryDate(on, out var day)
            ? BillingResults.Answer(
                await summaries.ReadAsync(http.User.UserId(), day, cancellationToken),
                "You do not have permission to see billing.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);
}
