using Microsoft.Extensions.Options;

namespace Tcms.Auth.Ldap;

/// <summary>Every invalid <c>Tcms:Auth:Ldap</c> key at once; a configured trust file that is not on disk fails start.</summary>
internal sealed class LdapOptionsValidator : IValidateOptions<LdapOptions>
{
    public ValidateOptionsResult Validate(string? name, LdapOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        if (options.ConnectTimeout <= TimeSpan.Zero || options.ReadTimeout <= TimeSpan.Zero || options.BindLockout <= TimeSpan.Zero)
        {
            failures.Add($"{LdapOptions.SectionName}: ConnectTimeout, ReadTimeout and BindLockout must be positive.");
        }

        if (options.MaxBindAttempts < 1)
        {
            failures.Add($"{LdapOptions.SectionName}:MaxBindAttempts must be at least 1, was {options.MaxBindAttempts}.");
        }

        if (!string.IsNullOrWhiteSpace(options.TrustedCaFile) && !File.Exists(options.TrustedCaFile))
        {
            failures.Add($"{LdapOptions.SectionName}:TrustedCaFile names '{options.TrustedCaFile}', which does not exist.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
