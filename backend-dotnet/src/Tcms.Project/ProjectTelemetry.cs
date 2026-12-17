using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Project;

/// <summary>
/// <c>Tcms.Project</c>'s source and instruments (plan 026 §4, B7, B8). Spans carry the company, project and user ids; no names
/// or keys. The metric carries the bounded <c>to_state</c> only.
/// </summary>
internal static class ProjectTelemetry
{
    /// <summary>One project create, from the gate to the committed project, its seeded defaults and its audit row.</summary>
    public const string CreateSpan = "project.create";

    /// <summary>One ladder move told to the review record, from the policy read to the saved row; tagged with what it did.</summary>
    public const string ReviewTransitionSpan = "review.transition";

    /// <summary>The state a review moved into: <c>IN_REVIEW</c> when opened, else how it ended.</summary>
    public const string ToState = "to_state";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Project");

    /// <summary>Reviews opened and closed, by <see cref="ToState"/>; a move that writes nothing is not counted.</summary>
    public static readonly Counter<long> ReviewTransitions = Module.Meter.CreateCounter<long>(
        "tcms.review.transitions", "{transition}", "Review state changes, by the state the review moved into.");

    public static ActivitySource Source => Module.Source;
}
