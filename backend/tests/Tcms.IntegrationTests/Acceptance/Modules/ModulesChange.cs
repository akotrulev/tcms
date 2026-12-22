using System.Text.Json;
using System.Text.Json.Serialization;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// The <c>changes</c> document of a <c>company.modules_changed</c> event: <c>before</c> and <c>after</c>, each the four
/// switches as <c>CompanyModules</c> writes them (plan 050 D15).
/// </summary>
public sealed record ModulesChange
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    [JsonPropertyName("before")]
    public CompanyModules? Before { get; init; }

    [JsonPropertyName("after")]
    public CompanyModules? After { get; init; }

    public static ModulesChange Of(AuditEvent recorded)
    {
        ArgumentNullException.ThrowIfNull(recorded);
        try
        {
            return JsonSerializer.Deserialize<ModulesChange>(recorded.Changes ?? "null", Options)
                ?? throw new JsonException("The event has no changes.");
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException(
                $"changes do not read as before/after switches at {exception.Path ?? "$"}: {recorded.Changes}", exception);
        }
    }
}
