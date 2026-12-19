using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>A page of a project's cases: <c>PageMeta</c>, its <c>items</c> and its <c>facets</c> (an inline schema, so not generated).</summary>
public sealed record CasePageDto
{
    [JsonPropertyName("page")]
    public int Page { get; init; }

    [JsonPropertyName("size")]
    public int Size { get; init; }

    [JsonPropertyName("total")]
    public int Total { get; init; }

    [JsonPropertyName("items")]
    public IReadOnlyList<TestCaseSummary> Items { get; init; } = [];

    [JsonPropertyName("facets")]
    public IReadOnlyList<Facet> Facets { get; init; } = [];
}
