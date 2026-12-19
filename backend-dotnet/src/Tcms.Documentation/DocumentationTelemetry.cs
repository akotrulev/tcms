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

    public const string HitsTag = "hits";

    public static ActivitySource Source => Module.Source;

    /// <summary>Page saves by <c>outcome</c> (<c>created</c>, <c>edited</c>, <c>refused</c>). A replayed create saves nothing and is not counted.</summary>
    public static readonly Counter<long> PagesSaved = Module.Meter.CreateCounter<long>(
        "tcms.documentation.page.saved", "{page}", "Documentation page saves, refused ones included.");
}
