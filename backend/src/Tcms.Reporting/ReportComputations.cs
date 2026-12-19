namespace Tcms.Reporting;

/// <summary>
/// Which report types this server can compute — the Java <c>ReportComputations</c>. A report becomes requestable by being
/// registered, and two claiming one type are refused: it would be a silent choice of which a client gets.
/// </summary>
internal sealed class ReportComputations
{
    private readonly Dictionary<string, IReportComputation> byType = new(StringComparer.Ordinal);

    public ReportComputations(IEnumerable<IReportComputation> computations)
    {
        foreach (var computation in computations)
        {
            if (!byType.TryAdd(computation.Type, computation))
            {
                throw new InvalidOperationException(
                    $"Two report computations claim '{computation.Type}': "
                    + $"{byType[computation.Type].GetType().FullName} and {computation.GetType().FullName}");
            }
        }
    }

    /// <summary>Every type this server can compute, sorted.</summary>
    public IReadOnlyList<string> Supported => [.. byType.Keys.Order(StringComparer.Ordinal)];

    public IReportComputation? Find(string? type) => type is null ? null : byType.GetValueOrDefault(type);

    /// <summary>The computation of an accepted job; a type nothing computes here is a defect in the request's validation.</summary>
    public IReportComputation Require(string type) =>
        Find(type) ?? throw new InvalidOperationException(
            $"No computation for report type '{type}', yet a job was accepted for it");
}
