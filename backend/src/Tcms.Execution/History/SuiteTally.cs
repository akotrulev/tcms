using Tcms.Http.Contract;

namespace Tcms.Execution.History;

/// <summary>One run's counts over a suite, and the suite version the rollup froze for it, if a rollup row is where it came from.</summary>
internal sealed record SuiteTally(ResultCounts Counts, DateTimeOffset? LastExecutedAt, int? FrozenVersionNo);
