namespace Tcms.Identity;

/// <summary>The answer to unlinking a social identity — the Java <c>SocialIdentityService.UnlinkOutcome</c>.</summary>
public abstract record SocialUnlinkOutcome
{
    private SocialUnlinkOutcome()
    {
    }

    /// <summary>Gone, including when it was never there: the end state is the same.</summary>
    public sealed record Unlinked : SocialUnlinkOutcome;

    /// <summary>A passwordless account's only identity: removing it would leave no way to sign in.</summary>
    public sealed record LastCredential : SocialUnlinkOutcome;
}
