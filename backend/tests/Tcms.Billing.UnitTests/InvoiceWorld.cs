using Tcms.Http.Contract;
using EntryRow = Tcms.Billing.Persistence.RateCardEntry;

namespace Tcms.Billing.UnitTests;

/// <summary>Ids, cards and hours for the pure invoice rules.</summary>
internal static class InvoiceWorld
{
    public static readonly Guid Storefront = Id(0x10);
    public static readonly Guid Portal = Id(0x11);
    public static readonly Guid Mira = Id(0x20);
    public static readonly Guid Tomas = Id(0x21);
    public static readonly Guid TestLead = Id(0x30);
    public static readonly DateOnly Worked = new(2026, 8, 12);

    public static readonly HeldRoles NoRoles = new(
        new Dictionary<(Guid, Guid), IReadOnlySet<Guid>>(), new Dictionary<Guid, IReadOnlySet<Guid>>());

    public static readonly IReadOnlyDictionary<Guid, string> Names = new Dictionary<Guid, string>
    {
        [Storefront] = "Acme Storefront",
        [Portal] = "Bergstrom Portal",
    };

    public static Guid Id(int n) => new(0x60000000, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, (byte)n);

    public static ApprovedEntry Hour(int n, Guid person, Guid project, decimal hours, DateOnly? on = null) =>
        new(Id(n), person, project, Id(0x50), on ?? Worked, hours, new DateTime(2026, 8, 17, 9, 0, 0, DateTimeKind.Utc), null);

    public static EntryRow Rung(int n, RateCardScope scope, decimal rate, Guid? person = null, Guid? role = null) =>
        EntryRow.Create(
            Id(n),
            Id(0x40),
            Id(0x41),
            scope.ToString(),
            person,
            role,
            rate,
            new DateOnly(2026, 1, 1),
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public static PricedCard Card(string currency, params EntryRow[] rungs) => new(currency, rungs);
}
