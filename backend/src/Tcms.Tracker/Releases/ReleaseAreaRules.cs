using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases;

/// <summary>The rules of a cut release's areas and parts (plan 041 §2). Pure.</summary>
internal static class ReleaseAreaRules
{
    private const int MaxName = 60;
    private const string PartNumber = "Send a part number of 1 or more.";
    private static readonly string[] NullableMembers = ["areaId", "ownerId", "name"];

    /// <summary>Null for a cut release, the only one whose areas are written.</summary>
    public static ReleaseAreaOutcome? StateRefusal(ReleaseStatus status, string version) => status switch
    {
        ReleaseStatus.OPEN => new ReleaseAreaOutcome.NotCut(),
        ReleaseStatus.CLOSED => new ReleaseAreaOutcome.Frozen(
            $"Release {version} is closed, so its owners and parts no longer change."),
        _ => null,
    };

    /// <summary>
    /// The shape of <c>ReleaseAreaInput</c>. Its nullable members are required too: the body states the owner and the name as they
    /// should now be, so an absent one has no safe reading (plan 041 D13). Null when the shape is right.
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>>? InputRefusal(ReleaseAreaBody body, PatchBody sent)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(sent);
        var errors = new FieldErrors();
        foreach (var member in NullableMembers.Where(member => !sent.Has(member)))
        {
            errors.Add(member, "Send this member, as null when there is none.");
        }

        if (body.Part is not >= 1)
        {
            errors.Add("part", PartNumber);
        }

        if (body.Name is { Length: 0 or > MaxName })
        {
            errors.Add("name", $"Name the part in 1 to {MaxName} characters, or send null.");
        }

        return errors.IsEmpty ? null : errors.ToDictionary();
    }

    /// <summary>
    /// Whether an area and part can take an owner and a name: a part the release has, or part 1 of an area that has issues and no
    /// release area yet. Null when it can, else the field at fault.
    /// </summary>
    /// <param name="areaIsListed">False for an area that has left the project's list.</param>
    public static string? UnknownTarget(bool areaIsListed, IReadOnlyCollection<int> rowParts, bool areaHasIssues, int part)
    {
        ArgumentNullException.ThrowIfNull(rowParts);
        if (!areaIsListed || (rowParts.Count == 0 && !areaHasIssues))
        {
            return "areaId";
        }

        return rowParts.Contains(part) || (rowParts.Count == 0 && part == 1) ? null : "part";
    }

    /// <summary>A part of the area, or one above its highest. An area with no release area yet has part 1.</summary>
    public static bool MayMoveTo(int part, IReadOnlyCollection<int> rowParts)
    {
        ArgumentNullException.ThrowIfNull(rowParts);
        IReadOnlyCollection<int> parts = rowParts.Count == 0 ? [1] : rowParts;
        return parts.Contains(part) || part == parts.Max() + 1;
    }

    /// <summary>
    /// The release areas a move needs that are not there yet. An area with none gets part 1 as well: without it, the issues that
    /// stay would read as the new part, the area's lowest.
    /// </summary>
    public static IReadOnlyList<int> PartsToAdd(int target, IReadOnlyCollection<int> rowParts)
    {
        ArgumentNullException.ThrowIfNull(rowParts);
        if (rowParts.Count == 0)
        {
            return target == 1 ? [1] : [1, target];
        }

        return rowParts.Contains(target) ? [] : [target];
    }

    /// <summary>Whether no issue of the area reads as <paramref name="part"/>, so that it goes with its name and owner.</summary>
    /// <param name="issues">The part and area each issue of the area was given.</param>
    public static bool IsEmptied(
        int part, Guid? area, IReadOnlyCollection<int> rowParts, IEnumerable<(int? Part, Guid? AreaId)> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        return issues.All(issue => CutRules.PartOf(issue.Part, issue.AreaId, area, rowParts) != part);
    }
}
