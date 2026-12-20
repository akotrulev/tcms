using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>A <c>ResultCounts</c> in the contract's own order, so an assertion reads like the wire shape.</summary>
public static class CountVector
{
    /// <summary>Passed, failed, blocked, skipped, not run, total.</summary>
    public static int[] Of(ResultCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        return [counts.Passed, counts.Failed, counts.Blocked, counts.Skipped, counts.NotRun, counts.Total];
    }

    /// <summary>The five buckets added up, which must equal the total.</summary>
    public static int Buckets(ResultCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        return counts.Passed + counts.Failed + counts.Blocked + counts.Skipped + counts.NotRun;
    }
}
