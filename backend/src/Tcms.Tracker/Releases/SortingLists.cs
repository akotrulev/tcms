using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.Releases;

/// <summary>A project's live Area and Audience values in their lists' order.</summary>
internal sealed record SortingLists(IReadOnlyList<IssueSortingValue> Areas, IReadOnlyList<IssueSortingValue> Audiences)
{
    public static SortingLists Of(IReadOnlyList<ClassificationDimension> dimensions)
    {
        var vocabulary = SortingVocabulary.Of(dimensions);
        return new SortingLists(Ordered(dimensions, vocabulary.Areas), Ordered(dimensions, vocabulary.Audiences));
    }

    /// <summary>The issue's area if it is still in the list; a retired one is no area.</summary>
    public Guid? LiveArea(Guid? areaId) => AreaPosition(areaId) is null ? null : areaId;

    public Guid? LiveAudience(Guid? audienceId) => AudiencePosition(audienceId) is null ? null : audienceId;

    public int? AreaPosition(Guid? areaId) => PositionIn(Areas, areaId);

    public int? AudiencePosition(Guid? audienceId) => PositionIn(Audiences, audienceId);

    private static List<IssueSortingValue> Ordered(
        IReadOnlyList<ClassificationDimension> dimensions, IReadOnlyDictionary<Guid, string> names) =>
        dimensions.SelectMany(dimension => dimension.Values)
            .Where(value => names.ContainsKey(value.Id))
            .Select(value => new IssueSortingValue(value.Id, value.Name))
            .ToList();

    private static int? PositionIn(IReadOnlyList<IssueSortingValue> list, Guid? id)
    {
        for (var position = 0; position < list.Count; position++)
        {
            if (list[position].Id == id)
            {
                return position;
            }
        }

        return null;
    }
}
