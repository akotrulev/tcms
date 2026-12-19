using Microsoft.Extensions.DependencyInjection;
using Tcms.Billing;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// An issued invoice reads in the order it was composed. Its lines share one <c>created_at</c>, so the order is the ids' (plan 032
/// D23); the Java's is unspecified.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class InvoiceStoredOrderTests : DotnetOnlyTest
{
    private static readonly DateOnly Worked = new(2026, 8, 12);

    [Test]
    public async Task Should_ReadTheLinesInTheDraftsOrder_When_TheInvoiceIsIssued()
    {
        var company = await Seed.CompanyAsync(Cancellation);
        var storefront = await Seed.TrackerProjectAsync(company, "ORDS", "Acme Storefront", Cancellation);
        var portal = await Seed.TrackerProjectAsync(company, "ORDP", "Acme Portal", Cancellation);
        var admin = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        var mira = await Seed.TrackerMemberAsync(company, "Mira Sund", RoleIds.TestEngineer, [storefront, portal], Cancellation);
        var client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        await Seed.AttachClientAsync(company, storefront, client, Cancellation);
        await Seed.AttachClientAsync(company, portal, client, Cancellation);
        var issue = await Seed.TimeIssueFactAsync(company, storefront, new TimeIssueRow("ORDS-1", "Card capture"), Cancellation);
        var period = await Seed.PeriodWithIssueHoursAsync(
            company,
            new BillingPeriodRow(mira, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31), "APPROVED")
            {
                DecidedAt = new DateTimeOffset(2026, 8, 17, 9, 0, 0, TimeSpan.Zero),
                DecidedBy = admin,
            },
            storefront,
            issue,
            Worked,
            2.00m,
            Cancellation);
        await Seed.IssueEntryAsync(company, new BillingEntryRow(period, mira, Worked, 1.00m), portal, issue, Cancellation);

        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        await scope.ServiceProvider.GetRequiredService<RateCardService>().CreateAsync(
            admin, new RateCardBody(client, "EUR", [new RateCardEntryBody("ALL_ROLES", null, null, 80, Worked.AddMonths(-6))]), Cancellation);
        var invoices = scope.ServiceProvider.GetRequiredService<InvoiceService>();
        var draft = (BillingOutcome<InvoiceDetail>.Written)await invoices.DraftAsync(
            admin, new InvoiceDraftBody(client, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31), null), Cancellation);
        var issued = (BillingOutcome<InvoiceDetail>.Written)await invoices.IssueAsync(admin, draft.Value.Invoice.Id, Cancellation);
        var read = (BillingOutcome<InvoiceDetail>.Written)await invoices.ReadAsync(admin, draft.Value.Invoice.Id, Cancellation);

        var expected = new[] { "Acme Portal", "Acme Storefront" };
        Assert.Multiple(() =>
        {
            Assert.That(draft.Value.Lines.Select(line => line.ProjectName), Is.EqualTo(expected));
            Assert.That(issued.Value.Lines.Select(line => line.ProjectName), Is.EqualTo(expected));
            Assert.That(read.Value.Lines.Select(line => line.ProjectName), Is.EqualTo(expected));
            Assert.That(read.Value.Entries.Select(entry => entry.Hours), Is.EqualTo(new[] { 1.0, 2.0 }));
        });
    }
}
