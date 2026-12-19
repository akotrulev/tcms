using System.Globalization;
using System.Text.RegularExpressions;
using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>
/// One case-list request, normalized once at the edge — the Java <c>CaseQuery</c>. Blank is absent, lists are de-duplicated, an
/// empty filter means "no opinion" (never "match nothing": an omitted parameter and an empty one are the same bytes over
/// HTTP), <c>size</c> is clamped to 1..200 and <c>page</c> to 0.
/// </summary>
internal sealed partial class CaseQuery
{
    public const int DefaultSize = 50;
    public const int MaxSize = 200;

    public CaseQuery(
        string? q,
        IEnumerable<Guid>? ids,
        Guid? suiteId,
        Guid? featureId,
        Guid? testTypeId,
        Guid? testLevelId,
        Guid? ownerId,
        IEnumerable<LifecycleStatus>? lifecycleStatus,
        IEnumerable<AutomationStatus>? automationStatus,
        IEnumerable<Priority>? priority,
        IEnumerable<HealthSignal>? healthSignal,
        IEnumerable<string>? tags,
        bool unfiled,
        string? releaseVersion,
        int page,
        int size,
        string? sort)
    {
        Q = BlankToNull(q);
        Ids = [.. (ids ?? []).Distinct().Take(MaxSize)];
        SuiteId = suiteId;
        FeatureId = featureId;
        TestTypeId = testTypeId;
        TestLevelId = testLevelId;
        OwnerId = ownerId;
        LifecycleStatus = [.. (lifecycleStatus ?? []).Distinct()];
        AutomationStatus = [.. (automationStatus ?? []).Distinct()];
        Priority = [.. (priority ?? []).Distinct()];
        HealthSignal = [.. (healthSignal ?? []).Distinct()];
        Tags = [.. (tags ?? []).Select(BlankToNull).OfType<string>().Distinct(StringComparer.Ordinal)];
        Unfiled = unfiled;
        ReleaseVersion = BlankToNull(releaseVersion);
        Page = Math.Max(0, page);
        Size = Math.Clamp(size <= 0 ? DefaultSize : size, 1, MaxSize);
        Sort = sort;
    }

    public string? Q { get; }

    public IReadOnlyList<Guid> Ids { get; }

    public Guid? SuiteId { get; }

    public Guid? FeatureId { get; }

    public Guid? TestTypeId { get; }

    public Guid? TestLevelId { get; }

    public Guid? OwnerId { get; }

    public IReadOnlyList<LifecycleStatus> LifecycleStatus { get; }

    public IReadOnlyList<AutomationStatus> AutomationStatus { get; }

    public IReadOnlyList<Priority> Priority { get; }

    public IReadOnlyList<HealthSignal> HealthSignal { get; }

    public IReadOnlyList<string> Tags { get; }

    public bool Unfiled { get; }

    public string? ReleaseVersion { get; }

    public int Page { get; }

    public int Size { get; }

    public string? Sort { get; }

    /// <summary>
    /// The numeric part when <see cref="Q"/> is a case key (<c>TC-7</c>, <c>tc_7</c>, <c>TC7</c>), else null. A key short-circuits
    /// to an exact lookup: whoever pasted <c>TC-7</c> means that case, and a substring search would bury it under <c>TC-70</c>.
    /// </summary>
    public long? KeySeq => KeySeqOf(Q);

    /// <summary>True when <see cref="Q"/> is free text rather than a key; the two are never both applied.</summary>
    public bool HasFreeText => Q is not null && KeySeq is null;

    /// <summary>
    /// <see cref="KeySeq"/> over any string, so <c>TC-n</c> is parsed in one place. A key too large for a <c>bigint</c> answers
    /// <see cref="long.MinValue"/>, which no row holds (<c>key_seq</c> starts at 1): no rows, not a 500.
    /// </summary>
    public static long? KeySeqOf(string? q)
    {
        if (q is null || CaseKey().Match(q) is not { Success: true } match)
        {
            return null;
        }

        return long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seq) ? seq : long.MinValue;
    }

    /// <summary>Every case in scope, no filter of any kind: what a whole-project tally counts over.</summary>
    public static CaseQuery Unfiltered() =>
        new(null, null, null, null, null, null, null, null, null, null, null, null, false, null, 0, DefaultSize, null);

    private static string? BlankToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    [GeneratedRegex(@"^TC[_-]?(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CaseKey();
}
