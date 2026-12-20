using System.Text.Json;

namespace Tcms.Integration.Tracker;

/// <summary>A new binding as sent. Every member is nullable, so an absent flag is told from <c>false</c> and a bad provider is a field error.</summary>
internal sealed record TrackerBindingBody(
    string? Provider,
    string? BaseUrl,
    string? ExternalProject,
    IReadOnlyDictionary<string, JsonElement>? Config,
    bool? IsDefault,
    bool? Enabled);
