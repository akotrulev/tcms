using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary><c>POST /auth/ldap/{providerId}/login</c>'s body, declared inline in the contract and so not generated.</summary>
public sealed record DirectoryLoginDto
{
    [JsonPropertyName("email")]
    public string Email { get; init; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; init; } = string.Empty;
}
