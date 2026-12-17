using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// A <c>ReviewParticipationInput</c> whose verdict is any string: the contract's enum has only <c>LGTM</c> and
/// <c>CHANGES_REQUESTED</c>, and the refusals of <c>APPROVED</c> and <c>REJECTED</c> are what a test sends.
/// </summary>
public sealed record ReviewVerdictDto
{
    [JsonPropertyName("verdict")]
    public string Verdict { get; init; } = string.Empty;

    [JsonPropertyName("comment")]
    public string? Comment { get; init; }
}
