using System.Text.Json;

namespace Tcms.Integration.Tracker;

/// <summary>A change to a binding. A null member is left as stored; the provider and address are not here, because identities are keyed to them.</summary>
internal sealed record TrackerBindingPatchBody(
    string? ExternalProject,
    IReadOnlyDictionary<string, JsonElement>? Config,
    bool? IsDefault,
    bool? Enabled);
