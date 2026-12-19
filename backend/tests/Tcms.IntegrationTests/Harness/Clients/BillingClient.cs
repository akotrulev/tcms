using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// Rate cards, budgets and their burn, expenses, invoices and the company summary (plan 032 Q2), as the bearer of
/// <paramref name="token"/>. <c>GET /clients/{clientId}/billing</c> is <see cref="CrmClient"/>'s, under its own path.
/// </summary>
public sealed class BillingClient(ApiClient api, string token)
{
    public Task<RestResponse> RateCardsRawAsync(CancellationToken cancellationToken) =>
        SendAsync(new RestRequest("/api/v1/rate-cards"), cancellationToken);

    public async Task<List<RateCardSlot>> RateCardsAsync(CancellationToken cancellationToken) =>
        Read<List<RateCardSlot>>(await RateCardsRawAsync(cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> RateCardRawAsync(Guid rateCardId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/rate-cards/{rateCardId:D}"), cancellationToken);

    public async Task<RateCard> RateCardAsync(Guid rateCardId, CancellationToken cancellationToken) =>
        Read<RateCard>(await RateCardRawAsync(rateCardId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> CreateRateCardRawAsync(RateCardInput card, CancellationToken cancellationToken) =>
        SendAsync(Json("/api/v1/rate-cards", Method.Post, card), cancellationToken);

    public async Task<RateCard> CreateRateCardAsync(RateCardInput card, CancellationToken cancellationToken) =>
        Read<RateCard>(await CreateRateCardRawAsync(card, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> UpdateRateCardRawAsync(Guid rateCardId, RateCardInput card, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/rate-cards/{rateCardId:D}", Method.Put, card), cancellationToken);

    public async Task<RateCard> UpdateRateCardAsync(Guid rateCardId, RateCardInput card, CancellationToken cancellationToken) =>
        Read<RateCard>(await UpdateRateCardRawAsync(rateCardId, card, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DeleteRateCardRawAsync(Guid rateCardId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/rate-cards/{rateCardId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> BudgetsRawAsync(CancellationToken cancellationToken) =>
        SendAsync(new RestRequest("/api/v1/budgets"), cancellationToken);

    public async Task<List<Budget>> BudgetsAsync(CancellationToken cancellationToken) =>
        Read<List<Budget>>(await BudgetsRawAsync(cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> SetBudgetRawAsync(Guid projectId, BudgetInput budget, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/projects/{projectId:D}/budget", Method.Put, budget), cancellationToken);

    public async Task<Budget> SetBudgetAsync(Guid projectId, BudgetInput budget, CancellationToken cancellationToken) =>
        Read<Budget>(await SetBudgetRawAsync(projectId, budget, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> ClearBudgetRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/budget", Method.Delete), cancellationToken);

    public Task<RestResponse> BurnRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/budget-burn"), cancellationToken);

    public async Task<BudgetBurn> BurnAsync(Guid projectId, CancellationToken cancellationToken) =>
        Read<BudgetBurn>(await BurnRawAsync(projectId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> ExpensesRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest("/api/v1/expenses").AddQueryParameter("projectId", projectId.ToString("D")), cancellationToken);

    public Task<RestResponse> RecordExpenseRawAsync(ExpenseInput expense, CancellationToken cancellationToken) =>
        SendAsync(Json("/api/v1/expenses", Method.Post, expense), cancellationToken);

    public Task<RestResponse> DeleteExpenseRawAsync(Guid expenseId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/expenses/{expenseId:D}", Method.Delete), cancellationToken);

    /// <summary><paramref name="status"/> is sent as written; absent means every status.</summary>
    public Task<RestResponse> InvoicesRawAsync(InvoiceStatus? status, CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/invoices");
        if (status is { } only)
        {
            request.AddQueryParameter("status", only.ToString());
        }

        return SendAsync(request, cancellationToken);
    }

    public async Task<List<Invoice>> InvoicesAsync(InvoiceStatus? status, CancellationToken cancellationToken) =>
        Read<List<Invoice>>(await InvoicesRawAsync(status, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> InvoiceRawAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/invoices/{invoiceId:D}"), cancellationToken);

    public async Task<InvoiceDetail> InvoiceAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        Read<InvoiceDetail>(await InvoiceRawAsync(invoiceId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DraftInvoiceRawAsync(InvoiceDraftInput draft, CancellationToken cancellationToken) =>
        SendAsync(Json("/api/v1/invoices", Method.Post, draft), cancellationToken);

    public async Task<InvoiceDetail> DraftInvoiceAsync(InvoiceDraftInput draft, CancellationToken cancellationToken) =>
        Read<InvoiceDetail>(await DraftInvoiceRawAsync(draft, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> IssueInvoiceRawAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/invoices/{invoiceId:D}/issue", Method.Post), cancellationToken);

    public async Task<InvoiceDetail> IssueInvoiceAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        Read<InvoiceDetail>(await IssueInvoiceRawAsync(invoiceId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DiscardInvoiceRawAsync(Guid invoiceId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/invoices/{invoiceId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> SummaryRawAsync(DateOnly? on, CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/billing/summary");
        if (on is { } day)
        {
            request.AddQueryParameter("on", CalendarDay.Iso(day));
        }

        return SendAsync(request, cancellationToken);
    }

    public async Task<BillingSummary> SummaryAsync(DateOnly? on, CancellationToken cancellationToken) =>
        Read<BillingSummary>(await SummaryRawAsync(on, cancellationToken), HttpStatusCode.OK);

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);

    private static RestRequest Json<T>(string path, Method method, T body) =>
        new RestRequest(path, method).AddStringBody(JsonSerializer.Serialize(body, TcmsJson.Options), ContentType.Json);

    private static T Read<T>(RestResponse response, HttpStatusCode expected)
    {
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"{response.Request.Method} {response.Request.Resource}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }
}
