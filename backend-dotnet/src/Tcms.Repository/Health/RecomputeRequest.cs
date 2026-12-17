namespace Tcms.Repository.Health;

/// <summary>
/// What the two events that ask for a recompute carry: nothing. Both are coalesced — one pending row per company however many writes asked — so the payload
/// is <c>{}</c>, and the handlers read it into this module's own type rather than the producer's (plan 025 D8).
/// </summary>
internal sealed record RecomputeRequest;
