using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>A page of the cross-project case search: <c>PageMeta</c> and its <c>items</c> (an inline schema, so not generated).</summary>
public sealed record CaseSearchPageDto
{
    [JsonPropertyName("page")]
    public int Page { get; init; }

    [JsonPropertyName("size")]
    public int Size { get; init; }

    [JsonPropertyName("total")]
    public int Total { get; init; }

    [JsonPropertyName("items")]
    public IReadOnlyList<CaseSearchHit> Items { get; init; } = [];
}
