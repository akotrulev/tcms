using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>The body of <c>GET …/cases/{caseId}/history</c>, whose schema the contract declares inline, so no record is generated.</summary>
public sealed record CaseHistoryDto(
    [property: JsonPropertyName("summary")] CaseHistorySummary Summary,
    [property: JsonPropertyName("entries")] IReadOnlyList<ExecutionHistoryEntry> Entries,
    [property: JsonPropertyName("versionMarkers")] IReadOnlyList<VersionMarker> VersionMarkers);
