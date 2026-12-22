using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Dtos;

/// <summary>
/// <c>GET /me/permissions</c> with each key as its wire string (<c>case:read</c>), which is how the tests name them;
/// the generated <c>EffectivePermissions</c> carries them as the <c>PermissionKey</c> enum.
/// </summary>
public sealed record EffectivePermissionsDto
{
    [JsonPropertyName("projectId")]
    public Guid? ProjectId { get; init; }

    [JsonPropertyName("modules")]
    public CompanyModules? Modules { get; init; }

    [JsonPropertyName("permissions")]
    public IReadOnlyList<HeldPermissionDto> Permissions { get; init; } = [];
}
