using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// A served draft read for the members the draft tests assert on (plan 027 Q4). The generated <c>CaseDraft</c> carries its content as
/// a whole <c>TestCaseInput</c>, whose required enums cannot read the fragment a draft is allowed to be; the content here names the
/// three members the tests look at and skips the rest.
/// </summary>
public sealed record CaseDraftDto
{
    [JsonPropertyName("lockVersion")]
    public long LockVersion { get; init; }

    [JsonPropertyName("stale")]
    public bool Stale { get; init; }

    [JsonPropertyName("updatedAt")]
    public DateTimeOffset UpdatedAt { get; init; }

    [JsonPropertyName("content")]
    public DraftContentDto Content { get; init; } = new();
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record DraftContentDto
{
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("objective")]
    public string? Objective { get; init; }

    [JsonPropertyName("steps")]
    public IReadOnlyList<DraftStepDto> Steps { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
public sealed record DraftStepDto
{
    [JsonPropertyName("action")]
    public string? Action { get; init; }
}
