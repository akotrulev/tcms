namespace Tcms.Http.Telemetry;

/// <summary>
/// The attribute names plan 026 §4 decided. The three ids go on spans only — <strong>never on a metric</strong>, where
/// each id would be a series of its own. Metrics carry only the bounded ones (<see cref="Outcome"/>,
/// <see cref="Method"/>, <see cref="EventType"/>). No email, name, password, token, secret or body goes into any
/// attribute.
/// </summary>
public static class TelemetryAttributes
{
    /// <summary>Span only: the company the work ran for.</summary>
    public const string CompanyId = "tcms.company.id";

    /// <summary>Span only: the project the work touched.</summary>
    public const string ProjectId = "tcms.project.id";

    /// <summary>Span only: the user the work ran as.</summary>
    public const string UserId = "tcms.user.id";

    /// <summary>A bounded result, named by the instrument that carries it (<c>retry</c>, <c>dead</c>, <c>success</c>).</summary>
    public const string Outcome = "outcome";

    /// <summary>A bounded way of doing something (<c>password</c>, <c>sso</c>).</summary>
    public const string Method = "method";

    /// <summary>An outbox event type: a constant in the producing module's code, so bounded.</summary>
    public const string EventType = "event_type";
}
