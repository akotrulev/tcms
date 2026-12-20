namespace Tcms.Identity;

/// <summary>The answer to linking a social subject to an account — the Java <c>SocialIdentityService.LinkOutcome</c>.</summary>
public abstract record SocialLinkOutcome
{
    private SocialLinkOutcome()
    {
    }

    /// <summary>Linked now, or already linked to this same account (idempotent).</summary>
    public sealed record Linked : SocialLinkOutcome;

    /// <summary>The subject is another account's, or this account already has an identity from the provider.</summary>
    public sealed record Refused : SocialLinkOutcome;
}
