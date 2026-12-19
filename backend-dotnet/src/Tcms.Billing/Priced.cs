using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>A matched rung: the rate an hour costs, and what an invoice line is grouped and labelled by.</summary>
internal sealed record Priced(decimal Rate, RateCardScope Scope, Guid? PersonId, Guid? RoleId);
