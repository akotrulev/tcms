using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>A page of the audit trail: <c>PageMeta</c> and its <c>items</c> (an inline schema, so not generated).</summary>
public sealed record AuditEventPageDto
{
    [JsonPropertyName("page")]
    public int Page { get; init; }

    [JsonPropertyName("size")]
    public int Size { get; init; }

    [JsonPropertyName("total")]
    public int Total { get; init; }

    [JsonPropertyName("items")]
    public IReadOnlyList<AuditEvent> Items { get; init; } = [];
}
