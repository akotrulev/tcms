using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>A project's live Area and Audience names by id. A retired value is in neither, so it reads as no value.</summary>
internal sealed record SortingVocabulary(IReadOnlyDictionary<Guid, string> Areas, IReadOnlyDictionary<Guid, string> Audiences)
{
    private const string AreaKey = "area";
    private const string AudienceKey = "audience";

    public static SortingVocabulary None { get; } = new(new Dictionary<Guid, string>(), new Dictionary<Guid, string>());

    public static SortingVocabulary Of(IReadOnlyList<ClassificationDimension> dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        return new SortingVocabulary(ValuesOf(dimensions, AreaKey), ValuesOf(dimensions, AudienceKey));
    }

    private static Dictionary<Guid, string> ValuesOf(IReadOnlyList<ClassificationDimension> dimensions, string key) =>
        dimensions.Where(dimension => dimension.Key == key)
            .SelectMany(dimension => dimension.Values)
            .ToDictionary(value => value.Id, value => value.Name);
}
