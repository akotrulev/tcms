using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Findings;

/// <summary><c>FindingClosure</c> as bound: every member nullable, so a missing one is a field error and not a default.</summary>
internal sealed record FindingClosureBody(
    int? RowVersion, FindingCloseReason? Reason, string? Note, Guid? DuplicateOfId);
