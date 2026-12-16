using Tcms.Identity;

namespace Tcms.Auth;

/// <summary>What one social callback came to — the Java <c>SocialLoginService.Outcome</c>.</summary>
public abstract record SocialLoginOutcome
{
    private SocialLoginOutcome()
    {
    }

    /// <summary>Every refusal, one value: the causes are never told apart (§6r).</summary>
    public sealed record Failed : SocialLoginOutcome;

    /// <summary>A LOGIN attempt that resolved an account.</summary>
    public sealed record LoggedIn(SocialSignedIn SignedIn) : SocialLoginOutcome;

    /// <summary>A LINK attempt that linked the identity to the attempt's account.</summary>
    public sealed record Linked(SocialProviderKey Provider) : SocialLoginOutcome;
}
