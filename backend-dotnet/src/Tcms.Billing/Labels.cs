using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>The one rule that turns a rung into the words it applies to, shared by the card and, later, the invoice line.</summary>
internal sealed record Labels(IReadOnlyDictionary<Guid, UserRef> People, IReadOnlyDictionary<Guid, string> Roles)
{
    private const string Unresolved = "Unknown";

    public string Of(RateCardScope scope, Guid? personId, Guid? roleId) => scope switch
    {
        RateCardScope.PERSON => personId is { } person && People.TryGetValue(person, out var named) ? named.DisplayName : Unresolved,
        RateCardScope.ROLE => roleId is { } role && Roles.TryGetValue(role, out var name) ? name : Unresolved,
        RateCardScope.ALL_ROLES => "All roles",
        _ => throw new InvalidOperationException($"Unknown rate card scope {scope}."),
    };
}
