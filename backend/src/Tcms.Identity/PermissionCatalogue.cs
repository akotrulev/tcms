namespace Tcms.Identity;

/// <summary>
/// The closed set of permission keys — the Java <c>PermissionCatalogue</c>. It exists so that a typo in a check
/// (<c>Has("case:edt")</c>) throws instead of answering false: a false from a typo and a false from a real denial are
/// indistinguishable at the call site, and the first presents as a grants problem where nothing is wrong.
/// </summary>
public sealed class PermissionCatalogue : IPermissionCatalogue
{
    private readonly HashSet<string> keys;

    /// <exception cref="InvalidOperationException">No keys: every check would deny, which reads as a grants problem
    /// rather than the catalogue one it is.</exception>
    public PermissionCatalogue(IEnumerable<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        this.keys = new HashSet<string>(keys, StringComparer.Ordinal);
        if (this.keys.Count == 0)
        {
            throw new InvalidOperationException(
                "The permission catalogue is empty. Its keys are the permission reference data of V1__initial_schema.sql; "
                + "with none, every authorization check would deny, which reads as a grants problem rather than a catalogue one.");
        }
    }

    /// <summary>The instance's catalogue: <see cref="PermissionKeys.All"/>.</summary>
    public static PermissionCatalogue Default { get; } = new(PermissionKeys.All);

    public IReadOnlyCollection<string> Keys => keys;

    public bool Contains(string permissionKey) => keys.Contains(permissionKey);
}
