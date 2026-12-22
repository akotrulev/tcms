namespace Tcms.Tracker.Releases.Packs;

/// <summary><c>PackWriteInput</c> as bound: every member optional.</summary>
internal sealed record PackWriteBody(Guid? AreaId, int? Part, IReadOnlyList<string?>? Keys, bool? Redraft);
