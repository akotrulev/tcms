using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// <c>POST /auth/invitations/{token}/accept</c>'s body, declared inline in the contract and so not generated. With no
/// <see cref="Password"/> the body is <c>{}</c> — what redeeming into an account that already has one sends.
/// </summary>
public sealed record InvitationAcceptDto
{
    [JsonPropertyName("password")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Password { get; init; }
}
