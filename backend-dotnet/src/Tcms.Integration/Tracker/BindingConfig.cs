using System.Text.Json;
using Tcms.Http;

namespace Tcms.Integration.Tracker;

/// <summary>A binding's <c>config</c> column: a JSON object whose keys are the adapter's, never renamed on the way.</summary>
internal static class BindingConfig
{
    public static string Write(IReadOnlyDictionary<string, JsonElement>? config) =>
        JsonSerializer.Serialize(config ?? new Dictionary<string, JsonElement>(), TcmsJson.Options);

    public static IReadOnlyDictionary<string, JsonElement> Read(string stored) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(stored, TcmsJson.Options)
        ?? new Dictionary<string, JsonElement>();
}
