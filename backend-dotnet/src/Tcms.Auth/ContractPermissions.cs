using System.Reflection;
using System.Text.Json.Serialization;
using Tcms.Http.Contract;
using IdentityQualifier = Tcms.Identity.PermissionQualifier;
using WireQualifier = Tcms.Http.Contract.PermissionQualifier;

namespace Tcms.Auth;

/// <summary>A resolved permission on the wire: the catalogue key as the contract's enum, the qualifier likewise.</summary>
internal static class ContractPermissions
{
    private static readonly IReadOnlyDictionary<string, PermissionKey> Keys = typeof(PermissionKey)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .ToDictionary(
            field => field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? field.Name,
            field => (PermissionKey)field.GetValue(null)!,
            StringComparer.Ordinal);

    /// <exception cref="InvalidOperationException">A held key the contract does not name — the catalogue and the contract
    /// have drifted, which must fail loudly rather than drop a permission from the answer.</exception>
    public static HeldPermission Of(string key, IdentityQualifier qualifier) =>
        new(
            Keys.TryGetValue(key, out var wire) ? wire : throw new InvalidOperationException($"'{key}' is not a PermissionKey in the contract."),
            qualifier switch
            {
                IdentityQualifier.All => WireQualifier.ALL,
                IdentityQualifier.Own => WireQualifier.OWN,
                IdentityQualifier.PlanScope => WireQualifier.PLAN_SCOPE,
                _ => throw new InvalidOperationException("A permission held at NONE is not held; PermissionSet never holds one."),
            });
}
