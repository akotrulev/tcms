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

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Repository");

    /// <summary>Cases created, updated, deleted or moved, by <see cref="Operation"/>; a refused or replayed write is not counted, since nothing was written.</summary>
    public static readonly Counter<long> CasesWritten = Module.Meter.CreateCounter<long>(
        "tcms.repository.cases.written", "{case}", "Cases written, by operation.");

    public static ActivitySource Source => Module.Source;
}
