using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Tcms.Http;

/// <summary>
/// A contract enum from the string the database and the catalogue spell it as — the name the generated member carries in
/// its <see cref="JsonStringEnumMemberNameAttribute"/> (<c>"Company Admin"</c>, <c>"project:read"</c>), else its own name.
/// </summary>
public static class ContractEnum
{
    private static readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, object>> Names = new();

    /// <exception cref="InvalidOperationException"><paramref name="wire"/> names no member: the stored value and the contract
    /// have drifted, which must fail loudly rather than answer a default.</exception>
    public static TEnum Parse<TEnum>(string wire)
        where TEnum : struct, Enum =>
        Names.GetOrAdd(typeof(TEnum), static type => type
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .ToDictionary(
                    field => field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? field.Name,
                    field => field.GetValue(null) ?? throw new InvalidOperationException($"{type.Name}.{field.Name} has no value."),
                    StringComparer.Ordinal))
            .TryGetValue(wire, out var member)
            ? (TEnum)member
            : throw new InvalidOperationException($"'{wire}' is not a {typeof(TEnum).Name} in the contract.");

    /// <summary>As <see cref="Parse{TEnum}"/>, for a nullable column: null stays null, and an unknown name still throws.</summary>
    public static TEnum? ParseOrNull<TEnum>(string? wire)
        where TEnum : struct, Enum =>
        wire is null ? null : Parse<TEnum>(wire);
}
