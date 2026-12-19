using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>A validated entry of a card: the id its scope needs, and no other.</summary>
internal sealed record Rung(RateCardScope Scope, Guid? PersonId, Guid? RoleId, decimal HourlyRate, DateOnly EffectiveFrom);
