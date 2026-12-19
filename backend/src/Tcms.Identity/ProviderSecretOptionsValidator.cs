using Microsoft.Extensions.Options;

namespace Tcms.Identity;

/// <summary>
/// Refuses a missing, non-base64 or wrong-length <c>Tcms:Auth:ProviderSecretKey</c> at start — the Java compact
/// constructor's three refusals. A short key is a valid AES key and an unsafe one, so it is refused rather than padded.
/// </summary>
internal sealed class ProviderSecretOptionsValidator : IValidateOptions<ProviderSecretOptions>
{
    private const string Key = ProviderSecretOptions.SectionName + ":ProviderSecretKey";

    private const string Remedy = "Generate one with `openssl rand -base64 32` and supply it as Tcms__Auth__ProviderSecretKey.";

    public ValidateOptionsResult Validate(string? name, ProviderSecretOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.ProviderSecretKey))
        {
            return ValidateOptionsResult.Fail(
                $"{Key} is required and has no default: every identity provider's secret is sealed with it. {Remedy}");
        }

        var buffer = new byte[options.ProviderSecretKey.Length];
        if (!Convert.TryFromBase64String(options.ProviderSecretKey.Trim(), buffer, out var length))
        {
            return ValidateOptionsResult.Fail($"{Key} must be base64. {Remedy}");
        }

        return length == ProviderSecretOptions.KeyLengthBytes
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{Key} must decode to exactly {ProviderSecretOptions.KeyLengthBytes} bytes, was {length}. {Remedy}");
    }
}
