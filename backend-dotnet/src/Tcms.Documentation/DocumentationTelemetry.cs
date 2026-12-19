using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Documentation;

/// <summary>
/// <c>Tcms.Documentation</c>'s source and meter (plan 029 §4). Spans carry the company, project and user ids; no title, block text or
/// search query goes into any attribute.
/// </summary>
internal static class DocumentationTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Documentation");

    /// <summary>One page create or edit, from the gate to the commit; tagged with its outcome.</summary>
    public const string PageSaveSpan = "documentation.page.save";

    /// <summary>One full-text search of a project's pages, tagged with the number of hits.</summary>
    public const string PageSearchSpan = "documentation.page.search";

    /// <summary>One write of a link: block, external, issue or plan document.</summary>
    public const string LinkWriteSpan = "documentation.link.write";

    /// <summary>One artifact create, edit, status move or delete, from the gate to the commit; tagged with its outcome.</summary>
    public const string ArtifactWriteSpan = "documentation.artifact.write";

    /// <summary>One upload of a file, an artifact's or a page's; tagged with its owner and outcome.</summary>
    public const string FileUploadSpan = "documentation.file.upload";

    public const string HitsTag = "hits";

    public const string OwnerTag = "owner";
    public const string ArtifactOwner = "artifact";
    public const string DocPageOwner = "doc_page";

    public const string KindTag = "kind";
    public const string OperationTag = "op";

    public const string BlockKind = "block";
    public const string ExternalKind = "external";
    public const string IssueKind = "issue";
    public const string PlanDocumentKind = "plan_document";

    public const string Create = "create";
    public const string Delete = "delete";
    public const string Relabel = "relabel";
    public const string Edit = "edit";
    public const string SetStatus = "status";

    public static ActivitySource Source => Module.Source;

    /// <summary>Page saves by <c>outcome</c> (<c>created</c>, <c>edited</c>, <c>refused</c>). A replayed create saves nothing and is not counted.</summary>
    public static readonly Counter<long> PagesSaved = Module.Meter.CreateCounter<long>(
        "tcms.documentation.page.saved", "{page}", "Documentation page saves, refused ones included.");

    private static readonly Counter<long> LinksWritten = Module.Meter.CreateCounter<long>(
        "tcms.documentation.links.written", "{link}", "Links created, removed or relabelled. A write that changed nothing is not counted.");

    /// <summary>Counts <paramref name="count"/> committed links by <c>kind</c> and <c>op</c>.</summary>
    public static void CountLinks(int count, string kind, string operation) =>
        LinksWritten.Add(count, new KeyValuePair<string, object?>(KindTag, kind), new KeyValuePair<string, object?>(OperationTag, operation));

    private static readonly Counter<long> FilesUploaded = Module.Meter.CreateCounter<long>(
        "tcms.documentation.file.uploaded", "{file}", "Uploads stored or refused. A replayed upload stores nothing and is not counted.");

    private static readonly Histogram<long> FileSize = Module.Meter.CreateHistogram<long>(
        "tcms.documentation.file.size", "By", "The size of each stored upload.");

    public static void CountStoredFile(string owner, long sizeBytes)
    {
        var ownerTag = new KeyValuePair<string, object?>(OwnerTag, owner);
        FilesUploaded.Add(1, ownerTag, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, "stored"));
        FileSize.Record(sizeBytes, ownerTag);
    }

    public static void CountRefusedFile(string owner) =>
        FilesUploaded.Add(
            1, new KeyValuePair<string, object?>(OwnerTag, owner), new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, "refused"));
}
