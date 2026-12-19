namespace Tcms.Reporting.Analytics;

/// <summary>
/// A gated analytics read. <see cref="Report"/> is null when the gate refused, and also when it allowed and the burn-up's release
/// id names nothing in the project.
/// </summary>
internal sealed record AnalyticsRead<TReport>(ProjectScope.Gate Gate, TReport? Report)
    where TReport : class;
