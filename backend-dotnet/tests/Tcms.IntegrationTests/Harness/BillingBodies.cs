using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The rate-card, budget, invoice and expense bodies the Java billing tests built (plan 032 Q2).</summary>
public static class BillingBodies
{
    /// <summary>The day every rung of the Java tests takes effect, unless it says otherwise.</summary>
    private static readonly DateOnly January = new(2026, 1, 1);

    public static RateCardInput Card(Guid clientId, string currency, params RateCardEntryInput[] entries) =>
        new(clientId: clientId, currency: currency, entries: entries);

    public static RateCardEntryInput AllRoles(double rate, DateOnly? from = null) =>
        Rung(RateCardScope.ALL_ROLES, rate, null, null, from ?? January);

    public static RateCardEntryInput Role(Guid roleId, double rate) => Rung(RateCardScope.ROLE, rate, null, roleId, January);

    public static RateCardEntryInput Person(Guid personId, double rate) => Rung(RateCardScope.PERSON, rate, personId, null, January);

    public static BudgetInput HoursBudget(double hours) => new(amount: hours, basis: BudgetBasis.HOURS, currency: null);

    public static BudgetInput MoneyBudget(double amount, string currency) =>
        new(amount: amount, basis: BudgetBasis.MONEY, currency: currency);

    /// <summary>A draft with no payment terms, so the server records its own.</summary>
    public static InvoiceDraftInput Draft(Guid clientId, DateOnly periodStart, DateOnly periodEnd) =>
        new(clientId: clientId, periodEnd: CalendarDay.Of(periodEnd), periodStart: CalendarDay.Of(periodStart), termsDays: null);

    public static ExpenseInput Expense(Guid projectId, DateOnly incurredOn, string description, double amount, string currency) =>
        new(amount: amount, currency: currency, description: description, incurredOn: CalendarDay.Of(incurredOn), projectId: projectId);

    private static RateCardEntryInput Rung(RateCardScope scope, double rate, Guid? personId, Guid? roleId, DateOnly from) =>
        new(effectiveFrom: CalendarDay.Of(from), hourlyRate: rate, personId: personId, roleId: roleId, scope: scope);
}
