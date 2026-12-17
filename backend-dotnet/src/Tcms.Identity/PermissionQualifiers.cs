namespace Tcms.Identity;

/// <summary>The Java <c>PermissionQualifier</c>'s methods: how two terms combine, and how a stored value is read.</summary>
internal static class PermissionQualifiers
{
    /// <summary>
    /// The union of two terms holding one key — strongest wins, so an added role never takes capability away.
    /// <see cref="PermissionQualifier.None"/> is the identity and <see cref="PermissionQualifier.All"/> absorbs.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="PermissionQualifier.Own"/> against
    /// <see cref="PermissionQualifier.PlanScope"/>: they restrict different things, and neither is the stronger.</exception>
    public static PermissionQualifier Strongest(this PermissionQualifier self, PermissionQualifier other)
    {
        if (self == other)
        {
            return self;
        }

        if (self == PermissionQualifier.All || other == PermissionQualifier.All)
        {
            return PermissionQualifier.All;
        }

        if (self == PermissionQualifier.None)
        {
            return other;
        }

        if (other == PermissionQualifier.None)
        {
            return self;
        }

        throw new InvalidOperationException(
            $"Cannot merge qualifiers {self} and {other}: they restrict different things, so neither is the stronger and "
            + "their union is not expressible. No permission key may be granted with two different restrictive qualifiers "
            + "(V19 and the seed data test).");
    }

    /// <summary>
    /// The intersection of a held qualifier with a ceiling — an API token's role, which may narrow but never widen.
    /// Two different restrictions intersect to nothing.
    /// </summary>
    public static PermissionQualifier NarrowedBy(this PermissionQualifier self, PermissionQualifier other)
    {
        if (self == other)
        {
            return self;
        }

        if (self == PermissionQualifier.None || other == PermissionQualifier.None)
        {
            return PermissionQualifier.None;
        }

        if (self == PermissionQualifier.All)
        {
            return other;
        }

        return other == PermissionQualifier.All ? self : PermissionQualifier.None;
    }

    /// <summary>Reads <c>role_permission.qualifier</c>. <c>NONE</c> is never stored: a grant covering nothing is an absent row.</summary>
    /// <exception cref="InvalidOperationException">A value no code path implements.</exception>
    public static PermissionQualifier OfStored(string stored) =>
        stored switch
        {
            "ALL" => PermissionQualifier.All,
            "OWN" => PermissionQualifier.Own,
            "PLAN_SCOPE" => PermissionQualifier.PlanScope,
            _ => throw new InvalidOperationException(
                $"role_permission.qualifier holds '{stored}', which no code path implements. Every authorization decision "
                + "reading it would be a guess."),
        };
}
