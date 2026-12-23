using Tcms.Http.Contract;
using ReleaseAreaView = Tcms.Http.Contract.ReleaseArea;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>One part of a release area that has issues, as the release page reads it.</summary>
/// <param name="Issues">The part's issues for testing, in the release page's order.</param>
/// <param name="Parts">How many parts the area has in the release.</param>
internal sealed record PackPart(
    ReleaseContents Contents, ReleaseAreaView Area, int Parts, IReadOnlyList<ReleaseIssue> Issues)
{
    /// <summary>The part, or null when the release does not have it or nothing is in it.</summary>
    public static PackPart? Of(ReleaseContents contents, Guid? areaId, int part) =>
        contents.ReleaseAreas.SingleOrDefault(area => area.AreaId == areaId && area.Part == part) is { } found
            ? new PackPart(
                contents,
                found,
                contents.ReleaseAreas.Count(area => area.AreaId == areaId),
                contents.Issues.Where(issue => issue.AreaId == areaId && issue.Part == part).ToList())
            : null;

    /// <summary>The area's name, or null for "No area".</summary>
    public string? AreaName => Contents.Areas.SingleOrDefault(area => area.Id == Area.AreaId)?.Name;
}
