namespace Tcms.Tracker.Releases;

/// <summary><c>IssueTestCasesInput</c> as bound: no list is the empty set, as in the Java.</summary>
internal sealed record IssueTestCasesBody(IReadOnlyList<Guid>? CaseIds);
