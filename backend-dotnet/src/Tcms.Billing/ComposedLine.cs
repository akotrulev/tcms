using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>One line with its label, computed for a draft or read back from an issued invoice's rows.</summary>
internal sealed record ComposedLine(
    Guid ProjectId,
    RateCardScope Scope,
    Guid? PersonId,
    Guid? RoleId,
    string AppliesTo,
    decimal Hours,
    decimal Rate,
    decimal Amount,
    IReadOnlyList<ComposedEntry> Entries);
