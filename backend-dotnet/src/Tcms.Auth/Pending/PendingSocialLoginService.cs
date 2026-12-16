using Tcms.Identity;

namespace Tcms.Auth.Pending;

/// <summary>Plan 026 Q2's stand-in for B4's social sign-in.</summary>
internal sealed class PendingSocialLoginService : ISocialLoginService
{
    public Task<string?> AuthorizeAsync(SocialProviderKey provider, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<string?> BeginLinkAsync(SocialProviderKey provider, Guid userId, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public Task<SocialLoginOutcome> CallbackAsync(string? state, string? code, CancellationToken cancellationToken) =>
        throw new NotImplementedException("B4");

    public string FailureUrl() => throw new NotImplementedException("B4");

    public string LinkedUrl(SocialProviderKey provider) => throw new NotImplementedException("B4");
}
