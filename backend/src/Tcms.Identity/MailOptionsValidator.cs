using MailKit.Security;
using Microsoft.Extensions.Options;

namespace Tcms.Identity;

/// <summary>
/// A port, and a login only over a connection that cannot stay plaintext: <c>StartTls</c> or <c>SslOnConnect</c>. <c>None</c>,
/// <c>StartTlsWhenAvailable</c> and <c>Auto</c> (which is <c>StartTlsWhenAvailable</c> on any port but 465) can send the
/// password in the clear, so the host refuses to start rather than leak it at the first mail.
/// </summary>
internal sealed class MailOptionsValidator : IValidateOptions<MailOptions>
{
    public ValidateOptionsResult Validate(string? name, MailOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Port is < 1 or > 65535)
        {
            return ValidateOptionsResult.Fail($"{MailOptions.SectionName}:Port must be a TCP port (1–65535), was {options.Port}.");
        }

        if (options.HasCredentials && string.IsNullOrEmpty(options.Password))
        {
            return ValidateOptionsResult.Fail($"{MailOptions.SectionName}:Username is set and {MailOptions.SectionName}:Password is not.");
        }

        return options.HasCredentials && options.Security is not (SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect)
            ? ValidateOptionsResult.Fail(
                $"{MailOptions.SectionName}:Username is set with {MailOptions.SectionName}:Security {options.Security}, which would "
                + "send the password in plaintext. Use StartTls or SslOnConnect.")
            : ValidateOptionsResult.Success;
    }
}
