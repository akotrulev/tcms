using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary><c>BudgetInput</c> with every member nullable, so that an absent one is answered under its own field.</summary>
internal sealed record BudgetBody(string? Basis, double? Amount, string? Currency)
{
    /// <summary>Whether <see cref="Basis"/> is absent or one the contract lists, spelt exactly.</summary>
    public bool HasReadableBasis() => Basis is null || Enum.GetNames<BudgetBasis>().Contains(Basis, StringComparer.Ordinal);
}
