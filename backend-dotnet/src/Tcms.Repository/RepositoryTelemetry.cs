using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Repository;

/// <summary>
/// <c>Tcms.Repository</c>'s source and instruments (plan 027 §4). Spans carry the company, project and user ids; no name, key,
/// title or body goes into any attribute.
/// </summary>
internal static class RepositoryTelemetry
{
    /// <summary>One suite write, from the gate to the commit; tagged with <see cref="Operation"/> and what it did.</summary>
    public const string SuiteWriteSpan = "repository.suite.write";

    /// <summary><c>create</c>, <c>rename</c>, <c>delete</c> or <c>status</c>.</summary>
    public const string Operation = "operation";

    /// <summary>One case search or list read: the gate, the page, its total and the facet tallies.</summary>
    public const string CaseSearchSpan = "repository.case.search";

    /// <summary><c>project</c> for the project's case list, <c>company</c> for the cross-project search.</summary>
    public const string SearchScope = "scope";

    /// <summary>How many projects a cross-project search reached after the gate.</summary>
    public const string ProjectsSearched = "projects";

    /// <summary>The total the filter matched, a count and never a title.</summary>
    public const string Matched = "total";

    /// <summary>One case write, from the gate to the commit; tagged with <see cref="Operation"/> (<c>create</c>, <c>update</c>, <c>delete</c> or <c>status</c>) and its outcome.</summary>
    public const string CaseWriteSpan = "repository.case.write";

    /// <summary>One file attached to a case, from the gate to the commit. Ids and the outcome only: a file name is a client string and never an attribute.</summary>
    public const string AttachmentUploadSpan = "repository.attachment.upload";

    /// <summary>One decision on an AI proposal, tagged with <see cref="Verdict"/> and its outcome.</summary>
    public const string ProposalDecideSpan = "repository.proposal.decide";

    /// <summary><c>accepted</c> or <c>rejected</c>.</summary>
    public const string Verdict = "verdict";

    /// <summary>One bulk request, from the parse to the commit; tagged with <see cref="BulkAction"/>, <see cref="DryRun"/> and its outcome.</summary>
    public const string BulkApplySpan = "repository.bulk.apply";

    /// <summary>The Java <c>BulkAction</c> name the request carried (<c>SUBMIT_FOR_REVIEW</c> stays what it was sent as on the span, and is <c>SET_STATUS</c> on the metric).</summary>
    public const string BulkAction = "action";

    /// <summary>The Java <c>BulkVerdict</c> variant name: <c>Changed</c>, <c>Unchanged</c> or <c>Skipped</c>.</summary>
    public const string BulkVerdict = "verdict";

    /// <summary>Whether the request was a preview.</summary>
    public const string DryRun = "dry_run";

    /// <summary>One pasted scenario read by <c>parse-gherkin</c>; tagged with its outcome (<c>parsed</c> or the refusal's <c>type</c>). The text is never an attribute.</summary>
    public const string GherkinParseSpan = "repository.gherkin.parse";

    /// <summary>One <c>.feature</c> import, from the gate to the commit; tagged with <see cref="ImportMode"/> and its outcome. No path, feature or scenario name.</summary>
    public const string FeatureImportRunSpan = "repository.feature_import.run";

    /// <summary><c>PREVIEW</c> or <c>APPLY</c>.</summary>
    public const string ImportMode = "mode";

    /// <summary>One whole-company case-health recompute; tagged with <see cref="Trigger"/> and the number of <see cref="Cases"/> written. No case id, title or signal name.</summary>
    public const string HealthRecomputeSpan = "repository.health.recompute";

    /// <summary>What asked for the recompute: <c>schedule</c>, <c>results_changed</c> or <c>links_changed</c>.</summary>
    public const string Trigger = "trigger";

    /// <summary>How many cases a recompute wrote.</summary>
    public const string Cases = "cases";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Repository");

    /// <summary>Cases created, updated, deleted or moved, by <see cref="Operation"/>; a refused or replayed write is not counted, since nothing was written.</summary>
    public static readonly Counter<long> CasesWritten = Module.Meter.CreateCounter<long>(
        "tcms.repository.cases.written", "{case}", "Cases written, by operation.");

    /// <summary>The size of each file attached to a case, in bytes.</summary>
    public static readonly Histogram<long> AttachmentSize = Module.Meter.CreateHistogram<long>(
        "tcms.repository.attachment.size", "By", "Size of case attachments, in bytes.");

    /// <summary>Proposals accepted or rejected, by <see cref="Verdict"/>; a decision that answers the state already reached is not counted, since nothing was decided.</summary>
    public static readonly Counter<long> ProposalsDecided = Module.Meter.CreateCounter<long>(
        "tcms.repository.proposals.decided", "{proposal}", "AI proposals decided, by verdict.");

    /// <summary>
    /// The verdict of each case in a committed bulk operation, by action and verdict. A preview is not counted: it wrote nothing, and a client
    /// previews before every commit, so counting both would report every selection twice.
    /// </summary>
    public static readonly Counter<long> BulkItems = Module.Meter.CreateCounter<long>(
        "tcms.repository.bulk.items", "{case}", "Cases in committed bulk operations, by action and verdict.");

    /// <summary>
    /// The files of each COMMITTED import, by what became of each (<c>imported</c>, <c>skipped</c> or <c>refused</c>). A preview is not counted:
    /// it wrote nothing, and the SPA previews before every apply.
    /// </summary>
    public static readonly Counter<long> FeatureImportFiles = Module.Meter.CreateCounter<long>(
        "tcms.repository.feature_import.files", "{file}", "Files in committed .feature imports, by outcome.");

    /// <summary>Whole-company recomputes that committed, by <see cref="Trigger"/>.</summary>
    public static readonly Counter<long> HealthRecomputes = Module.Meter.CreateCounter<long>(
        "tcms.repository.health.recomputes", "{run}", "Case-health recomputes, by trigger.");

    /// <summary>How long a committed recompute took, in seconds, by <see cref="Trigger"/>.</summary>
    public static readonly Histogram<double> HealthRecomputeDuration = Module.Meter.CreateHistogram<double>(
        "tcms.repository.health.recompute.duration", "s", "Duration of case-health recomputes, in seconds.");

    public static ActivitySource Source => Module.Source;
}
