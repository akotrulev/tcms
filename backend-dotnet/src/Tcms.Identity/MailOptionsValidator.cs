using Microsoft.Extensions.Options;

namespace Tcms.Identity;

internal sealed class MailOptionsValidator : IValidateOptions<MailOptions>
{
    public ValidateOptionsResult Validate(string? name, MailOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.Port is < 1 or > 65535
            ? ValidateOptionsResult.Fail($"{MailOptions.SectionName}:Port must be a TCP port (1–65535), was {options.Port}.")
            : ValidateOptionsResult.Success;
    }
}
