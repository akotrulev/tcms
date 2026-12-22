namespace Tcms.Tracker.Releases.Packs;

/// <summary>A request for writing that has been read.</summary>
/// <param name="Part">The one part asked for, or null for every part.</param>
/// <param name="Keys">Issues whose entries are redrafted, held ones included.</param>
/// <param name="Redraft">Redraft every entry of <paramref name="Part"/> that nobody holds.</param>
internal sealed record PackWriteAsk(PackWritePart? Part, IReadOnlySet<string> Keys, bool Redraft);
