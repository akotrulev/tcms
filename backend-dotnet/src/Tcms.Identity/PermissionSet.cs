namespace Tcms.Identity;

/// <summary>
/// What a caller holds in one scope: each held permission key with its <see cref="PermissionQualifier"/> — the
/// Java <c>PermissionSet</c>. "Holds everything" is derived from the catalogue, never a stored wildcard.
/// </summary>
/// <remarks>
/// Declared by plan 026 Q1 so its tests compile against the shape; every member answers
/// <see cref="NotImplementedException"/> until B2 ports the Java class.
/// </remarks>
public sealed class PermissionSet
{
    private readonly IReadOnlyDictionary<string, PermissionQualifier> held;

    private PermissionSet(IReadOnlyDictionary<string, PermissionQualifier> held)
    {
        this.held = held;
    }

    /// <summary>The held keys.</summary>
    public IReadOnlyCollection<string> Keys => throw Pending();

    /// <summary>Nothing is held.</summary>
    public bool IsEmpty => throw Pending();

    /// <summary>Every key of the catalogue is held.</summary>
    public bool CoversEverything => throw Pending();

    /// <summary>
    /// A set over <paramref name="catalogue"/>. A key outside it, or a key qualified to
    /// <see cref="PermissionQualifier.None"/> ("held, covering ABSENT rows"), is refused.
    /// </summary>
    /// <exception cref="ArgumentException">An unknown key, or a held key qualified to none.</exception>
    public static PermissionSet Of(IPermissionCatalogue catalogue, IReadOnlyDictionary<string, PermissionQualifier> held)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        ArgumentNullException.ThrowIfNull(held);
        throw Pending();
    }

    /// <summary>Whether <paramref name="permissionKey"/> is held.</summary>
    /// <exception cref="ArgumentException">The key is not in the catalogue — a typo is never a denial.</exception>
    public bool Has(string permissionKey) => throw PendingFor(permissionKey);

    /// <summary>Whether every key is held; every key is validated.</summary>
    public bool HasAll(params string[] permissionKeys) => throw PendingFor(permissionKeys);

    /// <summary>Whether any key is held; every key is validated, not only those up to the first match.</summary>
    public bool HasAny(params string[] permissionKeys) => throw PendingFor(permissionKeys);

    private NotImplementedException PendingFor(object keys) =>
        new($"B2: PermissionSet over {held.Count} keys cannot answer for {keys} yet.");

    private static NotImplementedException Pending() => new("B2");
}
