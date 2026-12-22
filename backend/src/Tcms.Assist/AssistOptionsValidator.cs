using System.Globalization;
using Microsoft.Extensions.Options;

namespace Tcms.Assist;

/// <summary>
/// Refuses <see cref="AssistOptions"/> that are silently wrong. With AI off nothing is checked: an instance that never
/// turns it on must start without either secret.
/// </summary>
internal sealed class AssistOptionsValidator : IValidateOptions<AssistOptions>
{
    internal const int MinimumGatewaySecretLength = 32;
    internal const int SecretKeyBytes = 32;

    private const string Remedy = "Set it in the environment (Tcms__Assist__{0}); no value is committed.";

    public ValidateOptionsResult Validate(string? name, AssistOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!options.Enabled)
        {
            return ValidateOptionsResult.Success;
        }

        var failures = new List<string>();
        CheckGatewaySecret(options.GatewaySecret, failures);
        CheckSecretKey(options.SecretKey, failures);
        CheckModels(options.Models, failures);
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void CheckGatewaySecret(string? secret, List<string> failures)
    {
        const string Key = AssistOptions.SectionName + ":GatewaySecret";
        if (string.IsNullOrWhiteSpace(secret))
        {
            failures.Add($"{Key} is required when {AssistOptions.SectionName}:Enabled is true and has no default. {string.Format(CultureInfo.InvariantCulture, Remedy, "GatewaySecret")}");
        }
        else if (secret.Length < MinimumGatewaySecretLength)
        {
            failures.Add($"{Key} must be at least {MinimumGatewaySecretLength} characters. {string.Format(CultureInfo.InvariantCulture, Remedy, "GatewaySecret")}");
        }
        else if (secret.StartsWith('?') || secret.StartsWith('-'))
        {
            failures.Add($"{Key} starts with '?' or '-': that is a shell placeholder's residue, not a secret.");
        }
    }

    private static void CheckSecretKey(string? key, List<string> failures)
    {
        const string Name = AssistOptions.SectionName + ":SecretKey";
        if (string.IsNullOrWhiteSpace(key))
        {
            failures.Add($"{Name} is required when {AssistOptions.SectionName}:Enabled is true and has no default. {string.Format(CultureInfo.InvariantCulture, Remedy, "SecretKey")}");
            return;
        }

        var buffer = new byte[SecretKeyBytes + 3];
        if (!Convert.TryFromBase64String(key, buffer, out var written) || written != SecretKeyBytes)
        {
            failures.Add($"{Name} must be the base64 of exactly {SecretKeyBytes} bytes (a 256-bit key).");
        }
    }

    private static void CheckModels(List<AssistModelOption> models, List<string> failures)
    {
        const string Key = AssistOptions.SectionName + ":Models";
        if (models.Count == 0)
        {
            failures.Add($"{Key} must list at least one model when {AssistOptions.SectionName}:Enabled is true: a key could be saved against nothing.");
        }

        var seen = new HashSet<(string, string)>();
        for (var index = 0; index < models.Count; index++)
        {
            var model = models[index];
            if (!AssistProviders.All.Contains(model.Provider, StringComparer.Ordinal))
            {
                failures.Add($"{Key}:{index}:Provider must be one of {string.Join(", ", AssistProviders.All)}.");
            }

            if (string.IsNullOrWhiteSpace(model.Id) || string.IsNullOrWhiteSpace(model.Label))
            {
                failures.Add($"{Key}:{index} needs both an Id and a Label.");
            }
            else if (!seen.Add((model.Provider, model.Id)))
            {
                failures.Add($"{Key}:{index} repeats a provider and id that an earlier entry names.");
            }
        }
    }
}
