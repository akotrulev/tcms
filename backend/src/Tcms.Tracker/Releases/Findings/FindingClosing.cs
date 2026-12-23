using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>A close whose shape is judged: <c>duplicateOfId</c> goes with <c>DUPLICATE</c> and nothing else.</summary>
internal sealed record FindingClosing(int RowVersion, FindingCloseReason Reason, string? Note, Guid? DuplicateOfId);
