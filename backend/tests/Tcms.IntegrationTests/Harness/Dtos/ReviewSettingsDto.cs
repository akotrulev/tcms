using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// The review half of <c>ProjectSettingsUpdate</c>, every field sent, with <c>editAfterApproval</c> as a string so a
/// value outside the enum can be. The defaults are §6g's: review off everywhere, no peer minimum, the author may not
/// approve their own work, <c>RETAIN</c>.
/// </summary>
public sealed record ReviewSettingsDto
{
    [JsonPropertyName("reviewEnabledCase")]
    public bool ReviewEnabledCase { get; init; }

    [JsonPropertyName("reviewEnabledSuite")]
    public bool ReviewEnabledSuite { get; init; }

    [JsonPropertyName("reviewEnabledPlan")]
    public bool ReviewEnabledPlan { get; init; }

    [JsonPropertyName("reviewEnabledDoc")]
    public bool ReviewEnabledDoc { get; init; }

    [JsonPropertyName("requiredPeerReviews")]
    public int RequiredPeerReviews { get; init; }

    [JsonPropertyName("authorMayApproveOwnWork")]
    public bool AuthorMayApproveOwnWork { get; init; }

    [JsonPropertyName("editAfterApproval")]
    public string EditAfterApproval { get; init; } = "RETAIN";

    [JsonPropertyName("requireApprovedCaseForRun")]
    public bool RequireApprovedCaseForRun { get; init; }
}
