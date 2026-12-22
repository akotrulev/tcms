using Tcms.Http.Contract;

namespace Tcms.Repository.Cases;

/// <summary>
/// What a project's classification offers a test case, as a write needs it (the Java <c>ClassificationVocabulary</c>); a list that
/// classifies issues only is left out, so its values are refused like any unknown one: which dimension a value
/// belongs to, which dimensions take one value, and their names. A value absent from it is retired, another project's, or nothing at
/// all, and the three are one message on purpose: distinguishing them would confirm the existence of a value the caller may not use.
/// </summary>
internal sealed record ClassificationVocabulary(
    IReadOnlyDictionary<Guid, Guid> DimensionByValue,
    IReadOnlySet<Guid> SingleValueDimensions,
    IReadOnlyDictionary<Guid, string> DimensionNames)
{
    public static ClassificationVocabulary None { get; } = new(
        new Dictionary<Guid, Guid>(), new HashSet<Guid>(), new Dictionary<Guid, string>());

    public IReadOnlySet<Guid> LiveValueIds => DimensionByValue.Keys.ToHashSet();

    public static ClassificationVocabulary Of(IReadOnlyList<ClassificationDimension> dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        var byValue = new Dictionary<Guid, Guid>();
        var single = new HashSet<Guid>();
        var names = new Dictionary<Guid, string>();
        foreach (var dimension in dimensions.Where(dimension => dimension.AppliesTo != ClassificationDimensionAppliesTo.ISSUE))
        {
            names[dimension.Id] = dimension.Name;
            if (dimension.Cardinality == ClassificationDimensionCardinality.SINGLE)
            {
                single.Add(dimension.Id);
            }

            foreach (var value in dimension.Values)
            {
                byValue[value.Id] = dimension.Id;
            }
        }

        return new ClassificationVocabulary(byValue, single, names);
    }

    public Guid? DimensionOf(Guid valueId) => DimensionByValue.TryGetValue(valueId, out var dimension) ? dimension : null;

    public bool AllowsOnlyOneValue(Guid dimensionId) => SingleValueDimensions.Contains(dimensionId);

    public string NameOf(Guid dimensionId) => DimensionNames.TryGetValue(dimensionId, out var name) ? name : "this dimension";
}
