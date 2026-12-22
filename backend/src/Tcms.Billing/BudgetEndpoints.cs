using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Billing;

/// <summary>Budgets — the Java <c>BudgetController</c>: three money paths, and the burn, which carries no money.</summary>
public static class BudgetEndpoints
{
    private const string Budget = "/projects/{projectId:guid}/budget";
    private const string NotSet = "You do not have permission to set this project's budget.";

    public static RouteGroupBuilder MapBudgetEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Billing);
        module.MapGet("/budgets", ListAsync);
        module.MapPut(Budget, SetAsync);
        module.MapDelete(Budget, ClearAsync);
        module.MapGet(Budget + "-burn", BurnAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        HttpContext http, BudgetService budgets, string? clientId, CancellationToken cancellationToken) =>
        BillingQuery.TryId(clientId, out var only)
            ? BillingResults.Answer(
                await budgets.ListAsync(http.User.UserId(), only, cancellationToken),
                "You do not have permission to see budgets.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> SetAsync(
        Guid projectId, BudgetBody body, HttpContext http, BudgetService budgets, CancellationToken cancellationToken) =>
        body.HasReadableBasis()
            ? BillingResults.Answer(await budgets.SetAsync(http.User.UserId(), projectId, body, cancellationToken), NotSet)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> ClearAsync(
        Guid projectId, HttpContext http, BudgetService budgets, CancellationToken cancellationToken) =>
        BillingResults.Answer(await budgets.ClearAsync(http.User.UserId(), projectId, cancellationToken), NotSet);

    /// <summary>Its refusal names the project: whoever cannot reach this has no sight of the project, not of a budget.</summary>
    internal static async Task<IResult> BurnAsync(
        Guid projectId, HttpContext http, BudgetService budgets, CancellationToken cancellationToken) =>
        BillingResults.Answer(
            await budgets.BurnAsync(http.User.UserId(), projectId, cancellationToken),
            "You do not have permission to see this project.");
}
