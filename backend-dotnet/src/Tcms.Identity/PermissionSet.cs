namespace Tcms.Identity;

/// <summary>
/// What a caller holds in one scope: each held permission key with its <see cref="PermissionQualifier"/> — the
/// Java <c>PermissionSet</c>. "Holds everything" is derived from the catalogue, never a stored wildcard.
/// </summary>
/// <remarks>
/// Immutable. Every key asked of it is checked against the catalogue — on every argument, not up to the first match — so
/// a typo throws rather than reading as a denial. A held key never carries <see cref="PermissionQualifier.None"/>:
/// a permission covering no rows is an absent entry.
/// </remarks>
public sealed class PermissionSet
{
    private readonly IPermissionCatalogue catalogue;
    private readonly Dictionary<string, PermissionQualifier> held;

    private PermissionSet(IPermissionCatalogue catalogue, Dictionary<string, PermissionQualifier> held)
    {
        this.catalogue = catalogue;
        this.held = held;
    }

    /// <summary>The held keys.</summary>
    public IReadOnlyCollection<string> Keys => held.Keys;

    /// <summary>The number of held keys.</summary>
    public int Count => held.Count;

    /// <summary>Each held key with the rows it covers.</summary>
    public IReadOnlyDictionary<string, PermissionQualifier> Qualifiers => held;

    /// <summary>Nothing is held.</summary>
    public bool IsEmpty => held.Count == 0;

    /// <summary>Every key of the catalogue is held.</summary>
    public bool CoversEverything => catalogue.Keys.All(held.ContainsKey);

    /// <summary>
    /// A set over <paramref name="catalogue"/>. A key outside it, or a key qualified to
    /// <see cref="PermissionQualifier.None"/> ("held, covering ABSENT rows"), is refused.
    /// </summary>
    /// <exception cref="ArgumentException">An unknown key, or a held key qualified to none.</exception>
    public static PermissionSet Of(IPermissionCatalogue catalogue, IReadOnlyDictionary<string, PermissionQualifier> held)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(held);
        foreach (var (key, qualifier) in held)
        {
            catalogue.RequireKnown(key);
            if (qualifier == PermissionQualifier.None)
            {
                throw new ArgumentException(
                    $"'{key}' was resolved to None and put in the held map. A permission covering no rows is an ABSENT "
                    + "entry, never a present one — otherwise Has() answers true for a grant that decides nothing.",
                    nameof(held));
            }
        }

        return new PermissionSet(catalogue, new Dictionary<string, PermissionQualifier>(held, StringComparer.Ordinal));
    }

    /// <summary>Holds nothing — every gate that zeroes the union answers this.</summary>
    internal static PermissionSet Empty(IPermissionCatalogue catalogue) =>
        new(catalogue, new Dictionary<string, PermissionQualifier>(StringComparer.Ordinal));

    /// <summary>Whether <paramref name="permissionKey"/> is held.</summary>
    /// <exception cref="ArgumentException">The key is not in the catalogue — a typo is never a denial.</exception>
    public bool Has(string permissionKey)
    {
        catalogue.RequireKnown(permissionKey);
        return held.ContainsKey(permissionKey);
    }

    /// <summary>The rows <paramref name="permissionKey"/> covers; <see cref="PermissionQualifier.None"/> when it is not held.</summary>
    /// <exception cref="ArgumentException">The key is not in the catalogue.</exception>
    public PermissionQualifier QualifierOf(string permissionKey)
    {
        catalogue.RequireKnown(permissionKey);
        return held.GetValueOrDefault(permissionKey, PermissionQualifier.None);
    }

    /// <summary>Whether every key is held; every key is validated. True for no keys.</summary>
    public bool HasAll(params string[] permissionKeys)
    {
        ArgumentNullException.ThrowIfNull(permissionKeys);
        return permissionKeys.Select(Has).ToList().TrueForAll(held => held);
    }

    /// <summary>Whether any key is held; every key is validated, not only those up to the first match. False for no keys.</summary>
    public bool HasAny(params string[] permissionKeys)
    {
        ArgumentNullException.ThrowIfNull(permissionKeys);
        return permissionKeys.Select(Has).ToList().Exists(held => held);
    }

    public override string ToString() =>
        "PermissionSet[" + string.Join(", ", held.OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => $"{entry.Key}({entry.Value})")) + "]";
}
