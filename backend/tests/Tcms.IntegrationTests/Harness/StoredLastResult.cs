namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The last-result columns of one <c>case_health</c> row with <c>never_executed</c> beside them, read raw rather than through the
/// entity: this is what the statement wrote, so a mapping bug and a derivation bug cannot cancel each other out.
/// </summary>
public sealed record StoredLastResult(
    string? Kind, DateTimeOffset? ExecutedAt, string? ReleaseVersion, string? ConfigurationName, bool NeverExecuted)
{
    /// <summary>A case nothing has run: no result at all, and <c>never_executed</c>.</summary>
    public static StoredLastResult None { get; } = new(null, null, null, null, true);
}
