namespace Tcms.Tracker.Imports;

/// <summary>The Java <c>ImportProperties</c>: what an import may do to this instance. No value is a secret.</summary>
internal sealed class ImportSettings
{
    public const string SectionName = "Tcms:Tracker:Imports";

    /// <summary>The ceiling on one source project, which is read whole into memory. The preview refuses above it, naming it.</summary>
    public int MaxIssues { get; set; } = 5000;

    /// <summary>How long the source may take to answer one page: the read runs inside the caller's request.</summary>
    public TimeSpan ReadTimeout { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a run may stay <c>RUNNING</c> before the reaper calls it abandoned.</summary>
    public TimeSpan RunTimeout { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Whether a source that resolves inside this network may be dialled. This module's own switch: allowing a self-hosted Jira
    /// says nothing about where the integration module's webhooks may post.
    /// </summary>
    public bool AllowPrivateHosts { get; set; }
}
