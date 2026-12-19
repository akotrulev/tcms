using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary><c>RateCardInput</c> with every member nullable, so that an absent one is answered under its own field.</summary>
internal sealed record RateCardBody(Guid? ClientId, string? Currency, IReadOnlyList<RateCardEntryBody?>? Entries)
{
    /// <summary>Whether each entry's <c>scope</c> is absent or one the contract lists, spelt exactly.</summary>
    public bool HasReadableScopes() =>
        Entries is null
        || Entries.All(entry => entry?.Scope is not { } scope || Enum.GetNames<RateCardScope>().Contains(scope, StringComparer.Ordinal));
}
