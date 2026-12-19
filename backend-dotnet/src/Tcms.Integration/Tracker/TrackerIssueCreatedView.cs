using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// The filed issue. Not the contract's <c>TrackerIssueCreated</c> because a replay of an issue whose binding has since been
/// removed has no binding to name, and the Java sends null there.
/// </summary>
internal sealed record TrackerIssueCreatedView(TrackerProvider Provider, string Id, string Key, string Url, Guid? BindingId);
