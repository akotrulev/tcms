using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// <c>GET /actuator/health</c>, which the contract does not describe. <c>groups</c> is Spring's probe-group list
/// (<c>liveness</c>, <c>readiness</c>): the Java sends it, and .NET from plan 033 B4 (025 D34, 033 D3).
/// </summary>
public sealed record HealthReportDto
{
    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("groups")]
    public IReadOnlyList<string> Groups { get; init; } = [];
}
