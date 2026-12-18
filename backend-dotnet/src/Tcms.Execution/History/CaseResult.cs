using Tcms.Http.Contract;

namespace Tcms.Execution.History;

/// <summary>
/// One recorded result of a case, as the strip above the timeline reads it: the version it pinned, the environment of its run,
/// and the release it is about (its own, else its run's).
/// </summary>
internal sealed record CaseResult(
    StatusKind Kind, int CaseVersionNo, Guid ConfigurationId, DateTimeOffset ExecutedAt, string? ReleaseVersion);
