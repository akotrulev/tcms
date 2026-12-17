using Microsoft.Extensions.Options;

namespace Tcms.Auth;

/// <summary>
/// The Java <c>JwtProperties</c> constraints, all reported at once: present, at least 32 characters (HS256's block size;
/// a shorter key is padded, not strengthened), and not usable-looking residue — the key the Java shipped on (§108), or a
/// value beginning <c>?</c> or <c>-</c>, which is what a shell <c>${VAR:?…}</c> / <c>${VAR:-…}</c> form becomes when a
/// configuration system that does not implement it takes the text after the colon. A generated key (base64) cannot
/// begin with either.
/// </summary>
internal sealed class JwtOptionsValidator : IValidateOptions<JwtOptions>
{
    public const int MinimumSecretLength = 32;

    /// <summary>
    /// The key the Java signed every session with from §18 until 2026-08-06, published in its repository — refused so a
    /// restored backup or a value pasted out of the repository cannot start a server signing forgeable sessions.
    /// </summary>
    public const string PublishedKey = "?a JWT signing secret of at least 32 characters is required";

    private const string Remedy = "Generate one with `openssl rand -base64 48` and supply it as Tcms__Auth__Jwt__Secret.";

    public ValidateOptionsResult Validate(string? name, JwtOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Secret))
        {
            failures.Add($"{JwtOptions.SectionName}:Secret is required and has no default. {Remedy}");
        }
        else if (options.Secret.Length < MinimumSecretLength)
        {
            failures.Add($"{JwtOptions.SectionName}:Secret must be at least {MinimumSecretLength} characters — HS256 keys shorter "
                         + $"than the hash block size are padded, not strengthened. {Remedy}");
        }
        else if (!IsUsable(options.Secret))
        {
            failures.Add($"{JwtOptions.SectionName}:Secret must not be the signing key published in the repository, or a "
                         + "`${VAR:?…}` / `${VAR:-…}` shell default resolved into a literal — such a key begins with `?` or `-`. "
                         + $"This is the §108 defect, which signed every session with a key anyone could read. {Remedy}");
        }

        if (string.IsNullOrWhiteSpace(options.Issuer))
        {
            failures.Add($"{JwtOptions.SectionName}:Issuer must not be blank.");
        }

        if (options.Ttl <= TimeSpan.Zero || options.RememberMeTtl <= TimeSpan.Zero)
        {
            failures.Add($"{JwtOptions.SectionName}:Ttl and RememberMeTtl must be positive.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsUsable(string secret) =>
        !string.Equals(secret, PublishedKey, StringComparison.Ordinal)
        && !secret.StartsWith('?')
        && !secret.StartsWith('-');
}
