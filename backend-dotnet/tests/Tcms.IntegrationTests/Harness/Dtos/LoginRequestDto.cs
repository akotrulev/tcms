using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary><c>POST /auth/login</c>'s body, declared inline in the contract and so not generated.</summary>
public sealed record LoginRequestDto
{
    [JsonPropertyName("email")]
    public string Email { get; init; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; init; } = string.Empty;

    [JsonPropertyName("rememberMe")]
    public bool RememberMe { get; init; }
}
