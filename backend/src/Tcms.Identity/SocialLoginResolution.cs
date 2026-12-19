namespace Tcms.Identity;

/// <summary>The answer to "who is this social subject?" — the Java <c>SocialIdentityService.LoginResolution</c>.</summary>
public abstract record SocialLoginResolution
{
    private SocialLoginResolution()
    {
    }

    /// <summary>A linked subject on an ACTIVE account.</summary>
    public sealed record Resolved(Guid UserId) : SocialLoginResolution;

    /// <summary>Every other case, one refusal: unknown subject, blank subject, an account not ACTIVE.</summary>
    public sealed record Refused : SocialLoginResolution;
}
