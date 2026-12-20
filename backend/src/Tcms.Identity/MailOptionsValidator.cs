using MailKit.Security;
using Microsoft.Extensions.Options;

namespace Tcms.Identity;

/// <summary>
/// A port, and a login only over a connection that cannot stay plaintext: <c>None</c> or <c>StartTlsWhenAvailable</c> with a
/// username would send the password in the clear, so the host refuses to start rather than leak it at the first mail.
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

        return options.HasCredentials && options.Security is SecureSocketOptions.None or SecureSocketOptions.StartTlsWhenAvailable
            ? ValidateOptionsResult.Fail(
                $"{MailOptions.SectionName}:Username is set with {MailOptions.SectionName}:Security {options.Security}, which would "
                + "send the password in plaintext. Use StartTls, SslOnConnect or Auto.")
            : ValidateOptionsResult.Success;
    }
}
