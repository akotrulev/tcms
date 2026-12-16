using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary><c>POST /auth/invitations/{token}/accept</c>'s body, declared inline in the contract and so not generated.</summary>
public sealed record InvitationAcceptDto
{
    [JsonPropertyName("password")]
    public string Password { get; init; } = string.Empty;
}
