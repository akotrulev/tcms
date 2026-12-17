namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The query-string parameters of a case read, in the order sent. A value is the literal the user typed: the client encodes
/// it, so <c>100%</c> reaches the endpoint as <c>100%25</c>, which is what a browser sends. A name may repeat — a filter
/// with several values is that parameter repeated.
/// </summary>
public sealed class CaseQuery
{
    private readonly List<KeyValuePair<string, string>> pairs;

    private CaseQuery(List<KeyValuePair<string, string>> pairs)
    {
        this.pairs = pairs;
    }

    /// <summary>No parameter at all.</summary>
    public static CaseQuery Empty => new([]);

    public IReadOnlyList<KeyValuePair<string, string>> Pairs => pairs;

    public static CaseQuery Of(params (string Name, string Value)[] parameters) =>
        new(parameters.Select(parameter => new KeyValuePair<string, string>(parameter.Name, parameter.Value)).ToList());

    /// <summary>Whether the query already names <paramref name="name"/>.</summary>
    public bool Names(string name) => pairs.Any(pair => pair.Key == name);
}
