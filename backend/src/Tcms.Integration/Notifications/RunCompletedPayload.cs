using System.Text.Json.Serialization;

namespace Tcms.Integration.Notifications;

/// <summary>This module's reading of <c>execution.run_completed</c>; the member names are the producer's.</summary>
internal sealed record RunCompletedPayload(
    [property: JsonRequired] Guid EventId,
    Guid RunId,
    string RunKey,
    string RunName,
    [property: JsonRequired] Guid ProjectId,
    string Status,
    int Passed,
    int Failed,
    int Blocked,
    int Total);
