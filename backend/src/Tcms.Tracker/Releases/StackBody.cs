namespace Tcms.Tracker.Releases;

/// <summary>
/// <c>StackInput</c> as bound: every member nullable, so an absent name is a field error naming it and not a framework <c>400</c>.
/// </summary>
internal sealed record StackBody(string? Name, string? FirstVersion);

/// <summary>
/// <c>StackUpdate</c> as bound. An absent <c>testProcedure</c> and a <c>null</c> one bind alike, so the endpoint also says
/// whether the member was sent.
/// </summary>
internal sealed record StackNameBody(string? Name, string? TestProcedure);

/// <summary><c>StackOrder</c> as bound.</summary>
internal sealed record StackOrderBody(IReadOnlyList<Guid>? StackIds);
