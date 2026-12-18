using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.Execution.History;

/// <summary>A case's history. The contract declares this shape inline, so no model is generated for it.</summary>
internal sealed record CaseHistoryResponse(
    [property: JsonPropertyName("summary")] CaseHistorySummary Summary,
    [property: JsonPropertyName("entries")] IReadOnlyList<ExecutionHistoryEntry> Entries,
    [property: JsonPropertyName("versionMarkers")] IReadOnlyList<VersionMarker> VersionMarkers);
