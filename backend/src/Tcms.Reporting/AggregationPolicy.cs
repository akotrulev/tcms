namespace Tcms.Reporting;

/// <summary>
/// How a case executed many times resolves to one result. Reporting's own copy of the vocabulary <c>execution</c> answers the
/// plan page with (plan 031 D7): the two resolve one rule over different tables, and a test holds the names equal.
/// </summary>
internal enum AggregationPolicy
{
    /// <summary>Each case counts once, using its most recent result. The default.</summary>
    LATEST,

    /// <summary>Each case counts once per configuration.</summary>
    LATEST_PER_CONFIG,

    /// <summary>A case that failed anywhere counts as failed.</summary>
    WORST,

    /// <summary>Every execution counted separately.</summary>
    ALL,
}
