namespace Tcms.Reporting;

/// <summary>
/// The one refusal for "this server cannot produce that report" — the Java <c>ReportTypes</c>, shared by saved definitions and
/// report requests so the two name the same catalogue.
/// </summary>
internal sealed class ReportTypes(ReportComputations computations)
{
    /// <summary>Why <paramref name="type"/> cannot be used, or null when it can.</summary>
    public string? Refusal(string? type)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            return $"Say which report this is. This server can produce: {Catalogue()}.";
        }

        return computations.Find(type) is null
            ? $"This server has no report called '{type}'. It can produce: {Catalogue()}."
            : null;
    }

    private string Catalogue() => string.Join(", ", computations.Supported);
}
