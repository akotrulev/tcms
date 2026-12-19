using Microsoft.Extensions.Options;

namespace Tcms.Auth.Oidc;

/// <summary>Every invalid <c>Tcms:Auth:Oidc</c> key at once: positive bounds, absolute origins, a rooted callback path.</summary>
internal sealed class OidcOptionsValidator : IValidateOptions<OidcOptions>
{
    public ValidateOptionsResult Validate(string? name, OidcOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        foreach (var (key, value) in new[]
                 {
                     ("ConnectTimeout", options.ConnectTimeout), ("ReadTimeout", options.ReadTimeout),
                     ("DiscoveryTtl", options.DiscoveryTtl), ("AttemptValidity", options.AttemptValidity),
                 })
        {
            if (value <= TimeSpan.Zero)
            {
                failures.Add($"{OidcOptions.SectionName}:{key} must be positive, was {value}.");
            }
        }

        if (options.ApiBaseUrl is not { IsAbsoluteUri: true })
        {
            failures.Add($"{OidcOptions.SectionName}:ApiBaseUrl must be an absolute URL: the redirect_uri is built from it.");
        }

        if (options.SpaBaseUrl is not { IsAbsoluteUri: true })
        {
            failures.Add($"{OidcOptions.SpaBaseUrlKey} must be an absolute URL: every sign-in lands there.");
        }

        if (string.IsNullOrWhiteSpace(options.SpaCallbackPath) || !options.SpaCallbackPath.StartsWith('/'))
        {
            failures.Add($"{OidcOptions.SectionName}:SpaCallbackPath must start with '/'.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
