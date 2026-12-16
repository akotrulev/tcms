using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// A role from <c>GET /roles</c>, its name, scope and permission keys read as the strings on the wire, so a test asserts
/// the literal names the roles spec §A3 uses rather than the generated enums' member names.
/// </summary>
public sealed record RoleDto
{
    [JsonPropertyName("id")]
    public Guid Id { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("scope")]
    public string Scope { get; init; } = string.Empty;

    [JsonPropertyName("builtIn")]
    public bool BuiltIn { get; init; }

    [JsonPropertyName("assignable")]
    public bool Assignable { get; init; }

    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;

    [JsonPropertyName("permissions")]
    public IReadOnlyList<string> Permissions { get; init; } = [];
}
