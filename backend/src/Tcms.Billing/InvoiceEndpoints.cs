using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Billing;

/// <summary>
/// <c>/invoices</c> — the Java <c>InvoiceController</c>: the draft as a query, the issue as a record. Every path is behind a money
/// key, so an Account Manager holding <c>client:read</c> is refused all of them.
/// </summary>
public static class InvoiceEndpoints
{
    private const string Invoices = "/invoices";
    private const string Invoice = Invoices + "/{invoiceId:guid}";
    private const string NotRead = "You do not have permission to see invoices.";
    private const string NotDraft = "You do not have permission to draft an invoice.";
    private const string NotIssue = "You do not have permission to issue an invoice.";

    public static RouteGroupBuilder MapInvoiceEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Billing);
        module.MapGet(Invoices, ListAsync);
        module.MapPost(Invoices, DraftAsync);
        module.MapGet(Invoice, ReadAsync);
        module.MapDelete(Invoice, DiscardAsync);
        module.MapPost(Invoice + "/issue", IssueAsync);
        return api;
    }

    /// <summary>
    /// <c>ALL</c>, an empty value and one that names no status filter nothing: the operation declares no 400 for it.
    /// </summary>
    internal static InvoiceStatus? StatusFilter(string? status) =>
        Enum.GetValues<InvoiceStatus>()
            .Cast<InvoiceStatus?>()
            .FirstOrDefault(known => string.Equals(known.ToString(), status, StringComparison.OrdinalIgnoreCase));

    internal static async Task<IResult> ListAsync(
        HttpContext http, InvoiceService invoices, string? clientId, string? status, CancellationToken cancellationToken) =>
        BillingQuery.TryId(clientId, out var only)
            ? BillingResults.Answer(
                await invoices.ListAsync(http.User.UserId(), only, StatusFilter(status), cancellationToken), NotRead)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> ReadAsync(
        Guid invoiceId, HttpContext http, InvoiceService invoices, CancellationToken cancellationToken) =>
        BillingResults.Answer(await invoices.ReadAsync(http.User.UserId(), invoiceId, cancellationToken), NotRead);

    internal static async Task<IResult> DraftAsync(
        InvoiceDraftBody body, HttpContext http, InvoiceService invoices, CancellationToken cancellationToken) =>
        BillingResults.Answer(
            await invoices.DraftAsync(http.User.UserId(), body, cancellationToken), NotDraft, StatusCodes.Status201Created);

    internal static async Task<IResult> IssueAsync(
        Guid invoiceId, HttpContext http, InvoiceService invoices, CancellationToken cancellationToken) =>
        BillingResults.Answer(await invoices.IssueAsync(http.User.UserId(), invoiceId, cancellationToken), NotIssue);

    internal static async Task<IResult> DiscardAsync(
        Guid invoiceId, HttpContext http, InvoiceService invoices, CancellationToken cancellationToken) =>
        BillingResults.Answer(await invoices.DiscardAsync(http.User.UserId(), invoiceId, cancellationToken), NotDraft);
}
