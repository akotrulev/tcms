using RestSharp;
using Tcms.Http;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One well-formed request for each <c>billing</c>-tagged operation of the contract, keyed <c>METHOD /path</c> (plan 032 Q2). The
/// population is the contract's: an operation it declares and this table does not send fails the test that asks for it. A path id
/// names no row, so only a permission gate can answer before the lookup; a body is valid, so binding never answers first.
/// </summary>
public sealed class BillingOperationRequests
{
    private readonly Dictionary<string, Func<CancellationToken, Task<RestResponse>>> requests;

    public BillingOperationRequests(BillingClient billing, Guid clientId, Guid projectId, IIdGenerator ids)
    {
        ArgumentNullException.ThrowIfNull(billing);
        ArgumentNullException.ThrowIfNull(ids);
        var card = BillingBodies.Card(clientId, "EUR");
        var draft = BillingBodies.Draft(clientId, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31));
        var expense = BillingBodies.Expense(projectId, new DateOnly(2026, 1, 1), "A laptop", 900, "EUR");
        requests = new(StringComparer.Ordinal)
        {
            ["GET /billing/summary"] = cancel => billing.SummaryRawAsync(null, cancel),
            ["GET /rate-cards"] = billing.RateCardsRawAsync,
            ["POST /rate-cards"] = cancel => billing.CreateRateCardRawAsync(card, cancel),
            ["GET /rate-cards/{rateCardId}"] = cancel => billing.RateCardRawAsync(ids.NewId(), cancel),
            ["PUT /rate-cards/{rateCardId}"] = cancel => billing.UpdateRateCardRawAsync(ids.NewId(), card, cancel),
            ["DELETE /rate-cards/{rateCardId}"] = cancel => billing.DeleteRateCardRawAsync(ids.NewId(), cancel),
            ["GET /budgets"] = billing.BudgetsRawAsync,
            ["PUT /projects/{projectId}/budget"] = cancel => billing.SetBudgetRawAsync(projectId, BillingBodies.HoursBudget(100), cancel),
            ["DELETE /projects/{projectId}/budget"] = cancel => billing.ClearBudgetRawAsync(projectId, cancel),
            ["GET /projects/{projectId}/budget-burn"] = cancel => billing.BurnRawAsync(projectId, cancel),
            ["GET /invoices"] = cancel => billing.InvoicesRawAsync(null, cancel),
            ["POST /invoices"] = cancel => billing.DraftInvoiceRawAsync(draft, cancel),
            ["GET /invoices/{invoiceId}"] = cancel => billing.InvoiceRawAsync(ids.NewId(), cancel),
            ["DELETE /invoices/{invoiceId}"] = cancel => billing.DiscardInvoiceRawAsync(ids.NewId(), cancel),
            ["POST /invoices/{invoiceId}/issue"] = cancel => billing.IssueInvoiceRawAsync(ids.NewId(), cancel),
            ["GET /expenses"] = cancel => billing.ExpensesRawAsync(projectId, cancel),
            ["POST /expenses"] = cancel => billing.RecordExpenseRawAsync(expense, cancel),
            ["DELETE /expenses/{expenseId}"] = cancel => billing.DeleteExpenseRawAsync(ids.NewId(), cancel),
        };
    }

    public IReadOnlyCollection<string> Operations => requests.Keys;

    public Task<RestResponse> SendAsync(string operation, CancellationToken cancellationToken) =>
        requests.TryGetValue(operation, out var request)
            ? request(cancellationToken)
            : throw new InvalidOperationException(
                $"The contract declares the billing operation '{operation}' and BillingOperationRequests sends no request for it: "
                + "add one, so its refusal is asserted.");
}
