using Microsoft.Extensions.Options;

namespace Tcms.Auth.Social;

/// <summary>
/// Every <c>Tcms:Auth:Social</c> origin must be absolute, and the two OIDC issuers https — an issuer over http hands its
/// signing keys to anyone on the path. Client ids and secrets are optional: absent means off.
/// </summary>
internal sealed class SocialOptionsValidator : IValidateOptions<SocialOptions>
{
    public ValidateOptionsResult Validate(string? name, SocialOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        foreach (var (key, value) in new[]
                 {
                     ("Github:AuthorizeUrl", options.Github.AuthorizeUrl), ("Github:WebBaseUrl", options.Github.WebBaseUrl),
                     ("Github:ApiBaseUrl", options.Github.ApiBaseUrl),
                 })
        {
            if (value is not { IsAbsoluteUri: true })
            {
                failures.Add($"{SocialOptions.SectionName}:{key} must be an absolute URL.");
            }
        }

        foreach (var (key, value) in new[] { ("Gitlab:BaseUrl", options.Gitlab.BaseUrl), ("Google:Issuer", options.Google.Issuer) })
        {
            if (value is not { IsAbsoluteUri: true } || value.Scheme != Uri.UriSchemeHttps)
            {
                failures.Add($"{SocialOptions.SectionName}:{key} must be an https:// URL: it is an OpenID Connect issuer.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
