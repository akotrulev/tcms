namespace Tcms.Identity;

/// <summary>
/// What an issue attempt did — the Java <c>InvitationService.IssueOutcome</c>. <see cref="AcceptUrl"/> is present only
/// when this call minted the token; an outstanding secret is unrecoverable by design.
/// </summary>
public sealed record InvitationIssue(string? AcceptUrl, DateTimeOffset? ExpiresAt, bool Issued);
