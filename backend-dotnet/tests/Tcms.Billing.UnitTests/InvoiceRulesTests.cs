using Tcms.Http.Contract;
using InvoiceRow = Tcms.Billing.Persistence.Invoice;

namespace Tcms.Billing.UnitTests;

/// <summary>A draft body's rules, the number (plan 032 D4), the list's status filter and the one transition.</summary>
[TestFixture]
public sealed class InvoiceRulesTests
{
    private static readonly DateOnly First = new(2026, 8, 1);
    private static readonly DateOnly Last = new(2026, 8, 31);
    private static readonly DateTimeOffset Now = new(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);

    [TestCase("2026-09-01T08:00:00+00:00", 1, "INV-2026-001")]
    [TestCase("2027-01-01T00:30:00+01:00", 41, "INV-2026-041")]
    [TestCase("2026-12-31T23:30:00-01:00", 7, "INV-2027-007")]
    [TestCase("2026-09-01T08:00:00+00:00", 1000, "INV-2026-1000")]
    public void Should_CarryTheUtcYearOfIssue_When_ANumberIsRendered(string issuedAt, long seq, string expected) =>
        Assert.That(
            InvoiceNumbers.Render(DateTimeOffset.Parse(issuedAt, System.Globalization.CultureInfo.InvariantCulture), seq),
            Is.EqualTo(expected));

    [Test]
    public void Should_GiveThirtyDays_When_NoTermsAreSent() =>
        Assert.That(
            InvoiceDraftEdit.Validate(new(null, First, Last, null)).Edit, Is.EqualTo(new InvoiceDraftEdit(First, Last, 30)));

    [Test]
    public void Should_KeepZeroTerms_When_ADayOnePeriodIsSentWithThem() =>
        Assert.That(
            InvoiceDraftEdit.Validate(new(null, First, First, 0)).Edit, Is.EqualTo(new InvoiceDraftEdit(First, First, 0)));

    [TestCase(false, true, 30, "periodStart", "An invoice covers a period, so it needs both dates.")]
    [TestCase(true, false, 30, "periodStart", "An invoice covers a period, so it needs both dates.")]
    [TestCase(true, true, -1, "termsDays", "Payment terms cannot be negative.")]
    public void Should_RefuseTheBody_When_APartIsWrong(bool start, bool end, int terms, string field, string message) =>
        Assert.That(
            InvoiceDraftEdit.Validate(new(null, start ? First : null, end ? Last : null, terms)).Refusal,
            Is.EqualTo(new Refusal(field, message)));

    [Test]
    public void Should_RefuseThePeriod_When_ItEndsBeforeItStarts() =>
        Assert.That(
            InvoiceDraftEdit.Validate(new(null, Last, First, null)).Refusal,
            Is.EqualTo(new Refusal("periodEnd", "A period cannot end before it starts.")));

    [TestCase("DRAFT", InvoiceStatus.DRAFT)]
    [TestCase("issued", InvoiceStatus.ISSUED)]
    [TestCase("ALL", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    [TestCase("PAID", null)]
    [TestCase("1", null)]
    public void Should_FilterOnlyByAKnownStatus_When_TheListNamesOne(string? sent, InvoiceStatus? expected) =>
        Assert.That(InvoiceEndpoints.StatusFilter(sent), Is.EqualTo(expected));

    [Test]
    public void Should_MoveEveryIssuedColumnTogether_When_ADraftIsIssued()
    {
        var invoice = Drafted();

        invoice.Issue(3, "INV-2026-003", 780.00m, InvoiceWorld.Mira, Now);

        Assert.Multiple(() =>
        {
            Assert.That(invoice.IsDraft, Is.False);
            Assert.That(
                (invoice.Seq, invoice.Number, invoice.TotalAmount, invoice.IssuedBy, invoice.IssuedAt, invoice.LockVersion),
                Is.EqualTo(((long?)3, "INV-2026-003", (decimal?)780.00m, (Guid?)InvoiceWorld.Mira, (DateTime?)Now.UtcDateTime, 1L)));
        });
    }

    [Test]
    public void Should_Refuse_When_AnIssuedInvoiceIsIssuedAgain()
    {
        var invoice = Drafted();
        invoice.Issue(3, "INV-2026-003", 780.00m, InvoiceWorld.Mira, Now);

        Assert.That(
            () => invoice.Issue(4, "INV-2026-004", 780.00m, InvoiceWorld.Mira, Now), Throws.InvalidOperationException);
    }

    private static InvoiceRow Drafted() =>
        InvoiceRow.Draft(InvoiceWorld.Id(1), InvoiceWorld.Id(2), InvoiceWorld.Id(3), First, Last, "EUR", 30, null, Now);
}
