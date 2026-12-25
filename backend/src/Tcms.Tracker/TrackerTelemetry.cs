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
    public const string SortingConfirmSpan = "tracker.sorting.confirm";

    /// <summary>One batch handed to a sorting run, from the gate to the commit.</summary>
    public const string SortingTakeSpan = "tracker.sorting.take";

    /// <summary>One run's answers applied, from the gate to the commit.</summary>
    public const string SortingApplySpan = "tracker.sorting.apply";

    /// <summary>One "sort unsorted issues", from the gate to the commit.</summary>
    public const string SortingRequestSpan = "tracker.sorting.request";

    /// <summary>One proposed area accepted or dismissed, tagged with its operation.</summary>
    public const string AreaProposalSpan = "tracker.area_proposal.decide";

    /// <summary>One filing of a proposal, from the eligibility check to the commit; tagged with its outcome.</summary>
    public const string RefinementProposeSpan = "tracker.refinement.propose";

    /// <summary>One accept of proposed items, from the lock to the commit; tagged with its outcome.</summary>
    public const string RefinementAcceptSpan = "tracker.refinement.accept";

    public const string FieldTag = "field";

    public const string ProposedItems = "proposed";

    public const string SkippedItems = "skipped";

    public const string RejectedItems = "rejected";

    public const string SupersededItems = "superseded";

    public const string AcceptedItems = "accepted";

    /// <summary>
    /// Proposed refinement items, by <c>outcome</c> (<c>proposed</c>, <c>skipped</c>, <c>accepted</c>, <c>rejected</c>,
    /// <c>superseded</c>), counted when the write commits.
    /// </summary>
    private static readonly Counter<long> RefinementItems = Module.Meter.CreateCounter<long>(
        "tcms.tracker.refinement_items", "{item}", "Proposed refinement items.");

    /// <summary>Issues that started a wait to be sorted, counted when the write that marked them commits.</summary>
    public static readonly Counter<long> SortingRequests = Module.Meter.CreateCounter<long>(
        "tcms.tracker.sorting.requests", "{issue}", "Issues queued to be sorted.");

    /// <summary>
    /// What a sorting answer came to, by <c>field</c> (<c>area</c>, <c>audience</c>, <c>stack</c>, <c>summary</c>, or <c>issue</c>
    /// for a whole issue skipped) and <c>outcome</c> (<c>set</c>, <c>proposed</c>, or the contract's skip reason).
    /// </summary>
    public static readonly Counter<long> SortingFields = Module.Meter.CreateCounter<long>(
        "tcms.tracker.sorting.fields", "{field}", "Fields sorting set, proposed or skipped.");

    /// <summary>One <c>include</c> in the stack's open release, from the gate to the commit; tagged with its outcome.</summary>
    public const string IssueIncludeSpan = "tracker.issue.include";

    /// <summary>One <c>exclude</c> from the release, from the gate to the commit; tagged with its outcome.</summary>
    public const string IssueExcludeSpan = "tracker.issue.exclude";

    /// <summary>One <c>block</c> or <c>unblock</c> of an issue, from the gate to the commit; tagged with its outcome.</summary>
    public const string IssueBlockSpan = "tracker.issue.block";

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

    /// <summary>One cut of a release, from the lookup to the answer; tagged with its outcome.</summary>
    public const string ReleaseCutSpan = "tracker.release.cut";

    /// <summary>One verdict recorded or cleared, from the lock to the commit; tagged with its outcome.</summary>
    public const string ReleaseCheckSpan = "tracker.release.check";

    /// <summary>One production mark, or its undoing, from the lock to the commit; tagged with its outcome.</summary>
    public const string ReleaseProductionSpan = "tracker.release.production";

    /// <summary>One close of a release, or of several, from the locks to the commit; tagged with its outcome.</summary>
    public const string ReleaseCloseSpan = "tracker.release.close";

    /// <summary>One start of a runbook run, tagged with its outcome.</summary>
    public const string ReleaseRunStartSpan = "tracker.release.run.start";

    /// <summary>One finish of a runbook run, from the locks to the commit; tagged with its outcome.</summary>
    public const string ReleaseRunFinishSpan = "tracker.release.run.finish";

    /// <summary>One recording of a finding, from the lock to the commit; tagged with its outcome.</summary>
    public const string FindingCreateSpan = "tracker.release.finding.create";

    /// <summary>One log of a finding, from the permission check to the commit; tagged with its outcome.</summary>
    public const string FindingLogSpan = "tracker.release.finding.log";

    /// <summary>The finding a span is about: a span attribute, never a metric tag.</summary>
    public const string FindingTag = "tcms.finding.id";

    public const string EventTag = "event";

    /// <summary>What a logged or closed finding became: its outcome or its close reason.</summary>
    public const string AsTag = "as";

    public const string RecordedEvent = "recorded";

    public const string LoggedEvent = "logged";

    public const string ClosedEvent = "closed";

    public const string ReopenedEvent = "reopened";

    /// <summary>What happened to findings, by <c>event</c> and, once resolved, <c>as</c>; counted when the write commits.</summary>
    private static readonly Counter<long> Findings = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.findings", "{finding}", "Findings of cut releases.");

    /// <summary>One save of a runbook's notes or of one of its tests, tagged with its operation and outcome.</summary>
    public const string RunbookSaveSpan = "tracker.runbook.save";

    /// <summary>One part's sheet or material read, from the state check to the answer; tagged with its outcome.</summary>
    public const string PackReadSpan = "tracker.release.pack.read";

    /// <summary>One save of a sheet entry or a tester note, from the body check to the commit; tagged with its operation and outcome.</summary>
    public const string PackSaveSpan = "tracker.release.pack.save";

    /// <summary>One batch of cases suggested for an issue, from the gate's yes to the commit.</summary>
    public const string CaseSuggestSpan = "tracker.cases.suggest";

    /// <summary>One release issue's linked cases and results read, from the gate's yes to the answer; tagged with its outcome.</summary>
    public const string CaseReleaseReadSpan = "tracker.cases.release_read";

    /// <summary>One release's proof read, from the gate to the answer; tagged with its verdict.</summary>
    public const string ReleaseProofSpan = "tracker.release.proof";

    /// <summary>One release's changes since the previous working day read, from the gate to the answer.</summary>
    public const string ReleaseChangesSpan = "tracker.release.changes";

    public const string WriterTag = "writer";

    public const string PersonWriter = "person";

    public const string TokenWriter = "token";

    public const string ReleaseTag = "tcms.release.id";

    public const string KindTag = "kind";

    public const string ResultTag = "result";

    public const string DispositionTag = "disposition";

    public const string RecordedDisposition = "recorded";

    public const string WaitingDisposition = "waiting";

    public const string UnchangedDisposition = "unchanged";

    public const string VerdictKind = "verdict";

    public const string SmokeKind = "smoke";

    /// <summary>
    /// Checks a person recorded, by <c>kind</c> (<c>verdict</c>, <c>smoke</c>) and <c>result</c>, counted when the write commits.
    /// </summary>
    public static readonly Counter<long> ReleaseChecks = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.checks", "{check}", "Verdicts and smoke tests recorded on cut releases.");

    /// <summary>
    /// Case suggestions filed and decided, by <c>outcome</c> (<c>added</c>, <c>skipped</c>, <c>accepted</c>, <c>rejected</c>),
    /// counted when the write commits.
    /// </summary>
    public static readonly Counter<long> CaseSuggestions = Module.Meter.CreateCounter<long>(
        "tcms.tracker.case_suggestions", "{suggestion}", "Existing test cases suggested for issues, and decided.");

    /// <summary>
    /// What finished runs made of each issue, by <c>disposition</c> (<c>recorded</c>, <c>waiting</c>, <c>unchanged</c>) and
    /// <c>result</c>, counted when the finish commits.
    /// </summary>
    public static readonly Counter<long> RunOutcomes = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.run_outcomes", "{issue}", "Issue outcomes of finished runbook runs.");

    /// <summary>Releases a person closed, counted when the close commits.</summary>
    public static readonly Counter<long> ReleasesClosed = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.closed", "{release}", "Releases closed.");

    /// <summary>Issues a close moved to the next release, the tasks under them included, counted when the close commits.</summary>
    public static readonly Counter<long> IssuesCarriedOver = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.carried_over", "{issue}", "Issues carried over to the next release by a close.");

    /// <summary>Sheet entries saved, by <c>writer</c> (<c>person</c>, <c>token</c>), counted when the save commits.</summary>
    public static readonly Counter<long> PackEntries = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.pack_entries", "{entry}", "Sheet entries saved.");

    /// <summary>Releases cut, counted when the cut commits.</summary>
    public static readonly Counter<long> ReleasesCut = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.cut", "{release}", "Releases cut.");

    /// <summary>Releases cut without at least one issue that one of theirs needs, counted when the cut commits.</summary>
    public static readonly Counter<long> ReleasesCutWithoutNeeds = Module.Meter.CreateCounter<long>(
        "tcms.tracker.releases.cut_without_needs", "{release}", "Releases cut with an acknowledged unmet need.");

    /// <summary>How many releases one cut, production mark or close request names.</summary>
    public const string ReleasesTag = "releases";

    /// <summary>One dry run, from the gate's yes to the assembled preview; tagged with its provider and outcome.</summary>
    public const string ImportPreviewSpan = "tracker.import.preview";

    /// <summary>One accepted run, from its dispatch to its end; tagged with its provider and outcome.</summary>
    public const string ImportRunSpan = "tracker.import.run";

    /// <summary>One company's sweep for stranded runs, inside its <c>job.company</c> span.</summary>
    public const string ImportReapSpan = "tracker.import.reap";

    /// <summary>One stack write (add, rename, reorder, archive, unarchive, delete), from the gate to the commit; tagged with its operation and outcome.</summary>
    public const string StackWriteSpan = "tracker.stack.write";

    /// <summary>One delivered pull request change applied to the issues it names, from the first read to the commit.</summary>
    public const string PullRequestSpan = "tracker.pull_request";

    /// <summary>One draft upload, from the gate to the commit; tagged with its outcome.</summary>
    public const string AttachmentUploadSpan = "tracker.attachment.upload";

    /// <summary>One claim of drafts by id, from the gate to the commit; tagged with its outcome.</summary>
    public const string AttachmentClaimSpan = "tracker.attachment.claim";

    /// <summary>One file removal, from the gate to the bytes; tagged with its outcome.</summary>
    public const string AttachmentRemoveSpan = "tracker.attachment.remove";

    /// <summary>One company's sweep of expired drafts, inside its <c>job.company</c> span.</summary>
    public const string DraftSweepSpan = "tracker.draft.sweep";

    /// <summary>One comment edit, from the gate to the commit; tagged with its outcome.</summary>
    public const string CommentEditSpan = "tracker.comment.edit";

    /// <summary>One comment delete, from the gate to the bytes; tagged with its outcome.</summary>
    public const string CommentDeleteSpan = "tracker.comment.delete";

    /// <summary>One upload link asked for, from the gate to the save; tagged with its outcome.</summary>
    public const string UploadLinkIssueSpan = "tracker.upload_link.issue";

    /// <summary>One send to an upload link, from the lookup to the answer; tagged with its outcome and never with the link.</summary>
    public const string UploadLinkRedeemSpan = "tracker.upload_link.redeem";

    public const string RemovedReason = "removed";

    public const string CommentDeletedReason = "comment_deleted";

    public const string IssueDeletedReason = "issue_deleted";

    public const string DraftExpiredReason = "draft_expired";

    public const string ReasonTag = "reason";

    public const string CompletedOutcome = "completed";

    public const string FailedOutcome = "failed";

    public const string AbandonedOutcome = "abandoned";

    public const string ProviderTag = "provider";

    public const string OperationTag = "operation";

    public const string LevelTag = "level";

    public const string RowsTag = "tcms.rows";

    public const string ActionTag = "action";

    /// <summary>Needs added or removed, by <c>action</c> (<c>add</c>, <c>remove</c>). A change that changed nothing is not counted.</summary>
    public static readonly Counter<long> NeedsChanged = Module.Meter.CreateCounter<long>(
        "tcms.tracker.needs.changed", "{need}", "Needs added or removed between issues.");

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
    /// What a pull request's change did to one issue it names, by <c>outcome</c>: <c>to_review</c>, <c>to_working</c>, <c>completed</c>,
    /// <c>included</c>, <c>held</c>, <c>waiting</c>, <c>refused</c> (the workflow forbids the move), <c>stale</c> (an older event) or
    /// <c>unmoved</c> (a change that asked for nothing). Counted when the change commits.
    /// </summary>
    public static readonly Counter<long> PullRequestMoves = Module.Meter.CreateCounter<long>(
        "tcms.tracker.pull_request_moves", "{move}", "What a pull request's change did to the issues it names.");

    /// <summary>Blocked marks set and cleared by hand, by <c>change</c> (<c>block</c>, <c>unblock</c>). An unblock that found no mark counts nothing.</summary>
    public static readonly Counter<long> IssueBlocks = Module.Meter.CreateCounter<long>(
        "tcms.tracker.issues.blocked", "{issue}", "Blocked marks set or cleared on issues.");

    /// <summary>
    /// Cards dropped onto a column that changed the issue's status or were refused by the workflow, by <c>outcome</c>. A drop onto
    /// the column the card is in already writes nothing and is not counted.
    /// </summary>
    public static readonly Counter<long> BoardMoves = Module.Meter.CreateCounter<long>(
        "tcms.tracker.board.moves", "{move}", "Board card moves.");

    /// <summary>
    /// Calls handed to an import source, by <c>provider</c> and <c>outcome</c> (<c>ok</c>, <c>refused</c>, <c>unavailable</c>);
    /// a site the guard refused counts as <c>refused</c> though no source was asked.
    /// </summary>
    public static readonly Counter<long> ImportSourceCalls = Module.Meter.CreateCounter<long>(
        "tcms.tracker.import.source_calls", "{call}", "Calls to an import source.");

    /// <summary>Import runs that ended, by <c>provider</c> and <c>outcome</c> (<c>completed</c>, <c>failed</c>, <c>abandoned</c>).</summary>
    private static readonly Counter<long> ImportRuns = Module.Meter.CreateCounter<long>(
        "tcms.tracker.import.runs", "{run}", "Import runs ended.");

    /// <summary>Issues written by completed import runs.</summary>
    public static readonly Counter<long> ImportIssuesWritten = Module.Meter.CreateCounter<long>(
        "tcms.tracker.import.issues_written", "{issue}", "Issues written by imports.");

    /// <summary>Issues whose stack or release placement changed and committed, by <c>change</c> (<c>stack</c>, <c>target</c>, <c>leave</c>, <c>include</c>, <c>exclude</c>).</summary>
    public static readonly Counter<long> IssuePlacementsChanged = Module.Meter.CreateCounter<long>(
        "tcms.tracker.issues.placed", "{issue}", "Issue stack or release placements changed.");

    /// <summary>Stack writes that committed, by <c>operation</c> (<c>create</c>, <c>rename</c>, <c>reorder</c>, <c>archive</c>, <c>unarchive</c>, <c>delete</c>).</summary>
    public static readonly Counter<long> StacksWritten = Module.Meter.CreateCounter<long>(
        "tcms.tracker.stacks.written", "{write}", "Stack writes committed.");

    /// <summary>The size of each draft stored.</summary>
    public static readonly Histogram<long> AttachmentSize = Module.Meter.CreateHistogram<long>(
        "tcms.tracker.attachment.size", "By", "Size of a file uploaded for an issue.");

    /// <summary>Drafts claimed for an issue or a comment, once the claim has committed.</summary>
    public static readonly Counter<long> FilesClaimed = Module.Meter.CreateCounter<long>(
        "tcms.tracker.attachment.claimed", "{file}", "Drafts claimed.");

    /// <summary>
    /// Files whose row is gone, by <c>reason</c> (<c>removed</c>, <c>comment_deleted</c>, <c>issue_deleted</c>,
    /// <c>draft_expired</c>).
    /// </summary>
    private static readonly Counter<long> FilesRemoved = Module.Meter.CreateCounter<long>(
        "tcms.tracker.attachment.removed", "{file}", "Files removed.");

    /// <summary>Files whose bytes could not be deleted after their row was: each is logged with its storage key.</summary>
    public static readonly Counter<long> FilesOrphaned = Module.Meter.CreateCounter<long>(
        "tcms.tracker.attachment.orphaned", "{file}", "Files left on disk without a row.");

    /// <summary>Upload links handed out.</summary>
    public static readonly Counter<long> UploadLinksIssued = Module.Meter.CreateCounter<long>(
        "tcms.tracker.upload_link.issued", "{link}", "Upload links issued.");

    /// <summary>
    /// Sends to an upload link, by <c>outcome</c> (<c>stored</c>, <c>unknown</c>, <c>expired</c>, <c>forbidden</c>,
    /// <c>invalid</c>, <c>too_large</c>).
    /// </summary>
    public static readonly Counter<long> UploadLinksRedeemed = Module.Meter.CreateCounter<long>(
        "tcms.tracker.upload_link.redeemed", "{send}", "Files sent to upload links.");

    /// <summary>A count of none is not recorded.</summary>
    public static void RefinementItemsAre(string outcome, int count)
    {
        if (count > 0)
        {
            RefinementItems.Add(count, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
        }
    }

    public static void FindingsAre(string happened) => Findings.Add(1, new KeyValuePair<string, object?>(EventTag, happened));

    public static void FindingsAre(string happened, string resolvedAs) =>
        Findings.Add(
            1,
            new KeyValuePair<string, object?>(EventTag, happened),
            new KeyValuePair<string, object?>(AsTag, resolvedAs));

    public static void FilesRemovedBy(string reason, int count) =>
        FilesRemoved.Add(count, new KeyValuePair<string, object?>(ReasonTag, reason));

    public static void RunEnded(string provider, string outcome) =>
        ImportRuns.Add(
            1,
            new KeyValuePair<string, object?>(ProviderTag, provider),
            new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));

    /// <summary>The provider as the metric and span spell it: <c>jira_cloud</c>, <c>jira_data_center</c>, <c>azure_devops</c>.</summary>
    public static string ProviderName(ImportProvider provider) => provider switch
    {
        ImportProvider.JIRA_CLOUD => "jira_cloud",
        ImportProvider.JIRA_DATA_CENTER => "jira_data_center",
        _ => "azure_devops",
    };
}
