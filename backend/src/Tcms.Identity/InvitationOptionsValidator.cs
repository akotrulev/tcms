using Microsoft.Extensions.Options;

namespace Tcms.Identity;

/// <summary>A malformed link 404s for every invitee, and the cheapest place to find that out is start-up.</summary>
internal sealed class InvitationOptionsValidator : IValidateOptions<InvitationOptions>
{
    public ValidateOptionsResult Validate(string? name, InvitationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        if (options.BaseUrl is not { IsAbsoluteUri: true } baseUrl || (baseUrl.Scheme != Uri.UriSchemeHttp && baseUrl.Scheme != Uri.UriSchemeHttps))
        {
            failures.Add($"{InvitationOptions.SectionName}:BaseUrl must be an absolute http(s) URL, the SPA's public origin.");
        }

        if (string.IsNullOrWhiteSpace(options.AcceptPath) || !options.AcceptPath.StartsWith('/'))
        {
            failures.Add($"{InvitationOptions.SectionName}:AcceptPath must be a path starting with '/'.");
        }

        if (options.Validity <= TimeSpan.Zero)
        {
            failures.Add($"{InvitationOptions.SectionName}:Validity must be positive, was {options.Validity}.");
        }

        if (string.IsNullOrWhiteSpace(options.FromAddress))
        {
            failures.Add($"{InvitationOptions.SectionName}:FromAddress must not be blank.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
