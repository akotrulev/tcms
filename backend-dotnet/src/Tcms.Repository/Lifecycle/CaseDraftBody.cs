using System.Text.Json.Nodes;
using Tcms.Repository.Cases;

namespace Tcms.Repository.Lifecycle;

/// <summary>
/// An autosave as it arrives. <c>lockVersion</c> is nullable so its absence can be told from zero: every value it could default to is a
/// claim about which version the draft was written against. The content is a <see cref="CaseRequest"/> read leniently and never validated.
/// </summary>
internal sealed record CaseDraftBody(long? LockVersion, CaseRequest? Content);

/// <summary>
/// A stored draft beside the case it buffers. <c>Stale</c> is computed on the server from the case row, so the client does not derive it from
/// two numbers it happens to hold; <c>UpdatedAt</c> is the server's clock, the only honest one for "when was this work last safe".
/// </summary>
internal sealed record CaseDraftView(long LockVersion, bool Stale, DateTimeOffset UpdatedAt, JsonNode? Content);
