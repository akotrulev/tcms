using System.Text.Json.Serialization;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>One held permission of <see cref="EffectivePermissionsDto"/>.</summary>
public sealed record HeldPermissionDto
{
    [JsonPropertyName("key")]
    public string Key { get; init; } = string.Empty;

    [JsonPropertyName("qualifier")]
    public string Qualifier { get; init; } = string.Empty;
}
