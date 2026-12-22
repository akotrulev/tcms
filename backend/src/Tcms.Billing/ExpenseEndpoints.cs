using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Billing;

/// <summary><c>/expenses</c> — the Java <c>ExpenseController</c>: endpoints with no screen, for the command line and the agents.</summary>
public static class ExpenseEndpoints
{
    private const string Expenses = "/expenses";
    private const string NotRecord = "You do not have permission to record an expense.";

    public static RouteGroupBuilder MapExpenseEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Billing);
        module.MapGet(Expenses, ListAsync);
        module.MapPost(Expenses, RecordAsync);
        module.MapDelete(Expenses + "/{expenseId:guid}", DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        HttpContext http,
        ExpenseService expenses,
        Guid projectId,
        string? from,
        string? to,
        CancellationToken cancellationToken) =>
        BillingQuery.TryDate(from, out var first) && BillingQuery.TryDate(to, out var last)
            ? BillingResults.Answer(
                await expenses.ListAsync(http.User.UserId(), projectId, first, last, cancellationToken),
                "You do not have permission to see expenses.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> RecordAsync(
        ExpenseBody body, HttpContext http, ExpenseService expenses, CancellationToken cancellationToken) =>
        BillingResults.Answer(
            await expenses.RecordAsync(http.User.UserId(), body, cancellationToken), NotRecord, StatusCodes.Status201Created);

    internal static async Task<IResult> DeleteAsync(
        Guid expenseId, HttpContext http, ExpenseService expenses, CancellationToken cancellationToken) =>
        BillingResults.Answer(await expenses.DeleteAsync(http.User.UserId(), expenseId, cancellationToken), NotRecord);
}
