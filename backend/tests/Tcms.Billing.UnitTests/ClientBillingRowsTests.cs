using Tcms.Http.Contract;
using static Tcms.Billing.UnitTests.InvoiceWorld;

namespace Tcms.Billing.UnitTests;

/// <summary>The client page's rows: a month and a project, and which invoice it names.</summary>
[TestFixture]
public sealed class ClientBillingRowsTests
{
    private static readonly DateOnly August = new(2026, 8, 1);
    private static readonly DateOnly September = new(2026, 9, 1);
    private static readonly IReadOnlyDictionary<(Guid, Guid), Money> Nothing = new Dictionary<(Guid, Guid), Money>();

    [Test]
    public void Should_RowEachMonthAndProjectNewestFirst_When_HoursSpreadOverTwo()
    {
        var rows = ClientBillingRows.Of(
            [
                Hour(1, Mira, Portal, 2.00m, new DateOnly(2026, 9, 3)),
                Hour(2, Mira, Storefront, 3.00m, new DateOnly(2026, 9, 4)),
                Hour(3, Mira, Storefront, 5.00m, new DateOnly(2026, 8, 31)),
                Hour(4, Tomas, Storefront, 1.00m, new DateOnly(2026, 9, 30)),
            ],
            [],
            Names,
            Nothing);

        Assert.That(
            rows.Select(row => (row.PeriodLabel, row.ProjectName, row.ApprovedHours, row.InvoiceId, row.InvoiceStatus)),
            Is.EqualTo(new (string, string, double, Guid?, InvoiceStatus?)[]
            {
                ("Sep 2026", "Acme Storefront", 4.0, null, null),
                ("Sep 2026", "Bergstrom Portal", 2.0, null, null),
                ("Aug 2026", "Acme Storefront", 5.0, null, null),
            }));
    }

    [Test]
    public void Should_NameTheIssuedInvoiceBeforeALaterDraft_When_BothCoverTheMonth()
    {
        var issued = Raised(1, August, new DateOnly(2026, 9, 15), InvoiceStatus.ISSUED);
        var draft = Raised(2, September, new DateOnly(2026, 9, 30), InvoiceStatus.DRAFT);

        var rows = ClientBillingRows.Of(
            [Hour(1, Mira, Storefront, 3.00m, new DateOnly(2026, 9, 4))],
            [draft, issued],
            Names,
            new Dictionary<(Guid, Guid), Money> { [(issued.Id, Storefront)] = new Money(234.00m, "EUR") });

        Assert.That(
            rows.Select(row => (row.InvoiceId, row.Amount)),
            Is.EqualTo(new[] { ((Guid?)issued.Id, (Tcms.Http.Contract.Money?)new(234.0, "EUR")) }));
    }

    [Test]
    public void Should_NameTheLatestPeriod_When_TwoIssuedInvoicesCoverTheMonth()
    {
        var earlier = Raised(1, August, new DateOnly(2026, 9, 15), InvoiceStatus.ISSUED);
        var later = Raised(2, September, new DateOnly(2026, 9, 30), InvoiceStatus.ISSUED);

        var rows = ClientBillingRows.Of(
            [Hour(1, Mira, Storefront, 3.00m, new DateOnly(2026, 9, 4))], [earlier, later], Names, Nothing);

        Assert.That(rows.Select(row => (row.InvoiceId, row.Amount)), Is.EqualTo(new[] { ((Guid?)later.Id, (Tcms.Http.Contract.Money?)null) }));
    }

    private static RaisedInvoice Raised(int n, DateOnly from, DateOnly to, InvoiceStatus status) =>
        new(Id(0x70 + n), from, to, status.ToString(), null, "EUR", null);
}
