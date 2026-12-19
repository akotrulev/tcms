using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;

namespace Tcms.Tracker;

/// <summary>
/// <c>Tcms.Tracker</c>'s source and meter (plan 030 §4). Spans carry the company, project and user ids; no title, description,
/// label or status name goes into any attribute.
/// </summary>
internal static class TrackerTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Tracker");

    /// <summary>One create, from the gate to the commit; tagged with its outcome.</summary>
    public const string IssueCreateSpan = "tracker.issue.create";

    /// <summary>One field edit, from the gate to the save; tagged with its outcome.</summary>
    public const string IssueUpdateSpan = "tracker.issue.update";

    /// <summary>One move asked for, from the gate to the save; tagged with its outcome.</summary>
    public const string IssueTransitionSpan = "tracker.issue.transition";

    /// <summary>One whole-company re-projection of <c>issue_fact</c>.</summary>
    public const string IssueFactRefreshSpan = "tracker.issue_fact.refresh";

    /// <summary>One whole-company rebuild of the issue documentation link mirror.</summary>
    public const string DocLinksRefreshSpan = "tracker.doc_links.refresh";

    /// <summary>One board create, update or delete, from the gate to the commit; tagged with its operation and outcome.</summary>
    public const string BoardWriteSpan = "tracker.board.write";

    /// <summary>One card dropped into a column, from the lookup to the answer; tagged with its outcome.</summary>
    public const string BoardMoveSpan = "tracker.board.move";

    /// <summary>One backlog placement, from the gate to the commit; tagged with its outcome.</summary>
    public const string IssueRankSpan = "tracker.issue.rank";

    /// <summary>One release's full readiness answer, from the lookup to the answer; tagged with its verdict.</summary>
    public const string ReleaseReadinessSpan = "tracker.release.readiness";

    /// <summary>One publish asked for, from the lookup to the save; tagged with its outcome.</summary>
    public const string ReleasePublishSpan = "tracker.release.publish";

    /// <summary>One dry run, from the gate's yes to the assembled preview; tagged with its provider and outcome.</summary>
    public const string ImportPreviewSpan = "tracker.import.preview";

    public const string ProviderTag = "provider";

    public const string OperationTag = "operation";

    public const string LevelTag = "level";

    public const string RowsTag = "tcms.rows";

    public static ActivitySource Source => Module.Source;

    /// <summary>Issues filed, by <c>level</c> (<c>epic</c>, <c>story</c>, <c>task</c>). A replayed create files nothing and is not counted.</summary>
    public static readonly Counter<long> IssuesCreated = Module.Meter.CreateCounter<long>(
        "tcms.tracker.issues.created", "{issue}", "Issues created.");

    /// <summary>
    /// Moves that changed a status or were refused by the workflow, by <c>outcome</c>. A move to the status the issue is already in
    /// is a retry and is not counted.
    /// </summary>
    public static readonly Counter<long> Transitions = Module.Meter.CreateCounter<long>(
        "tcms.tracker.transitions", "{transition}", "Issue status moves.");

    /// <summary>
    /// Cards dropped onto a column that changed the issue's status or were refused by the workflow, by <c>outcome</c>. A drop onto
    /// the column the card is in already writes nothing and is not counted.
    /// </summary>
    public static readonly Counter<long> BoardMoves = Module.Meter.CreateCounter<long>(
        "tcms.tracker.board.moves", "{move}", "Board card moves.");

    /// <summary>Releases marked released. Publishing one already out writes nothing and is not counted.</summary>
    public static readonly Counter<long> ReleasesPublished = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.published", "{release}", "Releases published.");

    /// <summary>
    /// Calls handed to an import source, by <c>provider</c> and <c>outcome</c> (<c>ok</c>, <c>refused</c>, <c>unavailable</c>);
    /// a site the guard refused counts as <c>refused</c> though no source was asked.
    /// </summary>
    public static readonly Counter<long> ImportSourceCalls = Module.Meter.CreateCounter<long>(
        "tcms.tracker.import.source_calls", "{call}", "Calls to an import source.");

    /// <summary>The provider as the metric and span spell it: <c>jira_cloud</c>, <c>jira_data_center</c>, <c>azure_devops</c>.</summary>
    public static string ProviderName(ImportProvider provider) => provider switch
    {
        ImportProvider.JIRA_CLOUD => "jira_cloud",
        ImportProvider.JIRA_DATA_CENTER => "jira_data_center",
        _ => "azure_devops",
    };
}
