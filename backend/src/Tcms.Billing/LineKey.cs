using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>What an invoice line is: one project, one matched rung, one rate.</summary>
internal sealed record LineKey(Guid ProjectId, RateCardScope Scope, Guid? PersonId, Guid? RoleId, decimal Rate);
