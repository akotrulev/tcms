namespace Tcms.Billing;

/// <summary><c>RateCardEntryInput</c> with every member nullable, so that an absent one is answered under <c>entries</c>.</summary>
internal sealed record RateCardEntryBody(string? Scope, Guid? PersonId, Guid? RoleId, double? HourlyRate, DateOnly? EffectiveFrom);
