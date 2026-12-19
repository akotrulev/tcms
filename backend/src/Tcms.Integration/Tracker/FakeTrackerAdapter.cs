using System.Collections.Concurrent;
using System.Globalization;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// The tracker fault switch — the Java <c>FakeTrackerAdapter</c>, chosen by <c>Tcms:Integration:Tracker:Fake</c> in place of both
/// real adapters (plan 029 D4). It reaches the states no screen can otherwise reach: down, not visible, never connected.
/// </summary>
internal sealed class FakeTrackerAdapter : ITrackerPort
{
    private readonly ConcurrentDictionary<string, TrackerIssue> issues = new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<(string? Account, string IssueId), bool> entitlements = new();

    private readonly ConcurrentDictionary<string, string> outages = new(StringComparer.Ordinal);

    private int calls;

    public int Calls => Volatile.Read(ref calls);

    public bool Supports(TrackerProvider provider) => true;

    public void Register(TrackerIssue issue) => issues[issue.Id] = issue;

    public void Entitle(string accountId, string issueId, bool allowed) => entitlements[(accountId, issueId)] = allowed;

    public void BreakHost(string baseUrl, string message) => outages[baseUrl] = message;

    public void Reset()
    {
        issues.Clear();
        entitlements.Clear();
        outages.Clear();
        Volatile.Write(ref calls, 0);
    }

    public Task<IReadOnlyList<TrackerIssue>> SearchAsync(
        TrackerCredential credential, TrackerBindingTarget target, string query, int limit, CancellationToken cancellationToken)
    {
        Call(target.BaseUrl, TrackerOperations.Search);
        IReadOnlyList<TrackerIssue> matches = issues.Values
            .Where(issue => Visible(credential, issue.Id)
                && (issue.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || issue.Key.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .Take(limit)
            .Select(issue => Rebind(issue, target))
            .ToList();
        return Task.FromResult(matches);
    }

    public Task<TrackerIssue?> GetAsync(
        TrackerCredential credential, TrackerBindingTarget target, string issueId, CancellationToken cancellationToken)
    {
        Call(target.BaseUrl, TrackerOperations.Get);
        return Task.FromResult(
            Visible(credential, issueId) && issues.TryGetValue(issueId, out var issue) ? Rebind(issue, target) : null);
    }

    public Task<TrackerIssue> CreateAsync(
        TrackerCredential credential, TrackerBindingTarget target, TrackerDraft draft, CancellationToken cancellationToken)
    {
        Call(target.BaseUrl, TrackerOperations.Create);
        var id = (10000 + issues.Count).ToString(CultureInfo.InvariantCulture);
        var key = $"{target.ExternalProject}-{issues.Count + 1}";
        var created = new TrackerIssue(
            target.BindingId, id, key, target.Provider, TrackerIssueStatusCategory.TODO, "To Do", draft.Title,
            $"{target.BaseUrl}/browse/{key}");
        issues[id] = created;
        entitlements[(credential.AccountId, id)] = true;
        return Task.FromResult(created);
    }

    public Task VerifyAsync(TrackerCredential credential, CancellationToken cancellationToken)
    {
        Call(credential.BaseUrl, TrackerOperations.Verify);
        return Task.CompletedTask;
    }

    private static TrackerIssue Rebind(TrackerIssue issue, TrackerBindingTarget target) =>
        issue with { Provider = target.Provider, BindingId = target.BindingId };

    private bool Visible(TrackerCredential credential, string issueId) =>
        entitlements.GetValueOrDefault((credential.AccountId, issueId));

    /// <summary>A broken host refuses before the call is counted, as the Java's does.</summary>
    private void Call(string baseUrl, string operation)
    {
        using var span = TrackerCallTrace.Start(TrackerCallTrace.Fake, operation);
        if (outages.TryGetValue(baseUrl, out var outage))
        {
            TrackerCallTrace.End(span, TrackerCallTrace.Fake, TrackerCallTrace.Unavailable);
            throw new TrackerUnavailableException(outage);
        }

        Interlocked.Increment(ref calls);
        TrackerCallTrace.End(span, TrackerCallTrace.Fake, TrackerCallTrace.Ok);
    }
}
