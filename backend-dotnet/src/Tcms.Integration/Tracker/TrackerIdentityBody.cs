namespace Tcms.Integration.Tracker;

/// <summary>
/// A connection as sent. <c>AuthMethod</c> and <c>Provider</c> are strings, as in the Java: a word the contract's enum does not
/// have is a field error, not an unreadable body, and is never quietly stored as a PAT.
/// </summary>
internal sealed record TrackerIdentityBody(
    string? Provider,
    string? BaseUrl,
    string? AuthMethod,
    string? Secret,
    string? AccountId,
    DateTimeOffset? ExpiresAt)
{
    public override string ToString() => $"TrackerIdentityBody[provider={Provider}, baseUrl={BaseUrl}, secret=***]";
}
