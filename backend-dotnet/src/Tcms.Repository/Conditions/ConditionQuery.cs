using Tcms.Http.Contract;

namespace Tcms.Repository.Conditions;

/// <summary>
/// The library's filter (the Java <c>ConditionQuery</c>): an optional title fragment and an optional role. A blank fragment is no filter —
/// <c>?q=</c> arrives whenever the SPA's search box is cleared — and the fragment is a <c>LIKE</c> over the lower-cased title, never the
/// search vector (plan 027 D3), with the three <c>LIKE</c> metacharacters escaped so <c>100%</c> and <c>user_account</c> mean what they say.
/// </summary>
internal sealed record ConditionQuery(string? Q, ConditionType? Type)
{
    /// <summary>The escape character the <c>LIKE</c> is told about.</summary>
    public const string Escape = "\\";

    public string? Q { get; } = Cases.CaseEdit.TrimToNull(Q);

    /// <summary>The roles an entry may hold to be offered: asking for a precondition offers <c>BOTH</c> too, since that is what <c>BOTH</c> means.</summary>
    public IReadOnlyList<string> Types => Matching(Type);

    /// <summary>The <c>LIKE</c> pattern: <c>%</c> for no filter, otherwise the escaped, lower-cased fragment between two wildcards.</summary>
    public string Needle => Q is null ? "%" : "%" + EscapeLike(Q.ToLowerInvariant()) + "%";

    /// <summary>No opinion resolves to all three values rather than an empty <c>IN ()</c>.</summary>
    internal static IReadOnlyList<string> Matching(ConditionType? requested) => requested switch
    {
        null => [nameof(ConditionType.PRE), nameof(ConditionType.POST), nameof(ConditionType.BOTH)],
        ConditionType.PRE => [nameof(ConditionType.PRE), nameof(ConditionType.BOTH)],
        ConditionType.POST => [nameof(ConditionType.POST), nameof(ConditionType.BOTH)],
        ConditionType.BOTH => [nameof(ConditionType.BOTH)],
        _ => throw new ArgumentOutOfRangeException(nameof(requested), requested, "Not a condition type."),
    };

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
}
