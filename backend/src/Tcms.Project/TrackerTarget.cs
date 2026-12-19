namespace Tcms.Project;

/// <summary>
/// A tracker a binding names. <paramref name="Provider"/> is <c>tracker_binding.provider</c> as text (<c>JIRA_CLOUD</c>): the
/// enum lives in <c>integration</c>, and a copy here would be a second spelling. <paramref name="Host"/> is its <c>base_url</c>.
/// </summary>
public sealed record TrackerTarget(Guid BindingId, string Provider, string Host);
