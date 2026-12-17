namespace Tcms.Auth.Social;

/// <summary>Who GitHub says signed in: the numeric account id as the subject (a login can be renamed and reused).</summary>
internal sealed record GithubIdentity(string Subject, string? Name, string? Email, bool EmailVerified);
