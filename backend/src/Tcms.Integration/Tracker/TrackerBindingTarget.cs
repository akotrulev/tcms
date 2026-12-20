using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>What an adapter needs of a binding.</summary>
internal sealed record TrackerBindingTarget(
    Guid BindingId,
    TrackerProvider Provider,
    string BaseUrl,
    string ExternalProject,
    IReadOnlyDictionary<string, JsonElement> Config)
{
    /// <summary>A per-provider setting as text, or null when absent.</summary>
    public string? Setting(string key) =>
        !Config.TryGetValue(key, out var value) || value.ValueKind == JsonValueKind.Null
            ? null
            : value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
}
