using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// An issue tracker — the Java <c>TrackerPort</c>. Every call is made as one person, with their credential. A refusal or an
/// outage is a <see cref="TrackerUnavailableException"/>.
/// </summary>
internal interface ITrackerPort
{
    bool Supports(TrackerProvider provider);

    Task<IReadOnlyList<TrackerIssue>> SearchAsync(
        TrackerCredential credential, TrackerBindingTarget target, string query, int limit, CancellationToken cancellationToken);

    /// <summary>Null when this person cannot see the issue, whatever the reason.</summary>
    Task<TrackerIssue?> GetAsync(
        TrackerCredential credential, TrackerBindingTarget target, string issueId, CancellationToken cancellationToken);

    Task<TrackerIssue> CreateAsync(
        TrackerCredential credential, TrackerBindingTarget target, TrackerDraft draft, CancellationToken cancellationToken);

    Task VerifyAsync(TrackerCredential credential, CancellationToken cancellationToken);
}
