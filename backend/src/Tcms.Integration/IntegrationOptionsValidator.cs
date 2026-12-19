using Microsoft.Extensions.Options;

namespace Tcms.Integration;

/// <summary>
/// Refuses a missing, non-base64 or wrong-length <c>Tcms:Integration:SecretKey</c> at start. A short key is a valid AES key and
/// an unsafe one, so it is refused rather than padded.
/// </summary>
internal sealed class IntegrationOptionsValidator : IValidateOptions<IntegrationOptions>
{
    private const string Key = IntegrationOptions.SectionName + ":SecretKey";

    private const string Remedy =
        "Set TCMS_INTEGRATION_SECRET_KEY (Tcms__Integration__SecretKey) to the output of `openssl rand -base64 32`.";

    public ValidateOptionsResult Validate(string? name, IntegrationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.SecretKey))
        {
            return ValidateOptionsResult.Fail(
                $"{Key} is required and has no default: every integration credential in this instance is encrypted with it. {Remedy}");
        }

        var buffer = new byte[options.SecretKey.Length];
        if (!Convert.TryFromBase64String(options.SecretKey.Trim(), buffer, out var length))
        {
            return ValidateOptionsResult.Fail($"{Key} must be Base64. {Remedy}");
        }

        return length == IntegrationOptions.KeyLengthBytes
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{Key} must decode to exactly {IntegrationOptions.KeyLengthBytes} bytes, was {length}. {Remedy}");
    }
}
