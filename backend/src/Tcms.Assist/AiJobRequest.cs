using System.Text.Json.Nodes;

namespace Tcms.Assist;

/// <param name="ProjectId">The project the work belongs to.</param>
/// <param name="Kind">A registered <see cref="IAiJobKind.Name"/>.</param>
/// <param name="RequestedBy">The person who asked, or null for the product itself.</param>
/// <param name="Unattended">Whether the server agent may run it.</param>
/// <param name="DedupeKey">At most one open job per project, kind and key; null for no limit.</param>
/// <param name="Input">Ids and short values, at most 16 kB.</param>
public sealed record AiJobRequest(
    Guid ProjectId, string Kind, Guid? RequestedBy, bool Unattended, string? DedupeKey = null, JsonObject? Input = null);
