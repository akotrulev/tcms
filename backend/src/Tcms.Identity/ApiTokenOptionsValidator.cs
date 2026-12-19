using Microsoft.Extensions.Options;

namespace Tcms.Identity;

internal sealed class ApiTokenOptionsValidator : IValidateOptions<ApiTokenOptions>
{
    public ValidateOptionsResult Validate(string? name, ApiTokenOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.LastUsedResolution < TimeSpan.Zero
            ? ValidateOptionsResult.Fail($"{ApiTokenOptions.SectionName}:LastUsedResolution must not be negative, was {options.LastUsedResolution}.")
            : ValidateOptionsResult.Success;
    }
}
