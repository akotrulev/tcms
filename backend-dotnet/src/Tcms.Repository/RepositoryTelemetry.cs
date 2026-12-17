using System.Diagnostics;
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

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Repository");

    public static ActivitySource Source => Module.Source;
}
