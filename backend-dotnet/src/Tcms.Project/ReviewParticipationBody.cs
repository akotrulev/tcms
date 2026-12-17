namespace Tcms.Project;

/// <summary>
/// A peer verdict's body, every member nullable: the contract's <c>ReviewParticipationInput</c> binds its verdict as an enum,
/// and <c>APPROVED</c> or a missing verdict must be a field error naming it, not a framework 400.
/// </summary>
internal sealed record ReviewParticipationBody(string? Verdict, string? Comment);
