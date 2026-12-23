namespace Tcms.Assist;

/// <summary>A save that passed <see cref="Validate"/>. <see cref="ApiKey"/> is null to keep the stored key.</summary>
internal sealed record ServerAgentEdit(string Provider, string Model, string? ApiKey, bool Enabled, long MonthlyTokenBudget)
{
    internal const int MinimumKeyLength = 8;
    internal const int MaximumKeyLength = 500;
    internal const long MinimumBudget = 1_000;
    internal const long MaximumBudget = 1_000_000_000;

    /// <summary>Null keeps the stored switch.</summary>
    public bool? DailyDigest { get; init; }

    /// <summary>Every field error at once, or the edit. No message repeats the key.</summary>
    /// <param name="storedProvider">The saved agent's provider, or null when none is saved: a key is required then, and
    /// when the provider changes, because a key belongs to its vendor.</param>
    public static (ServerAgentEdit? Edit, IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) Validate(
        ServerAgentBody body, IReadOnlyCollection<AssistModelOption> models, string? storedProvider)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(models);
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var apiKey = body.ApiKey?.Trim();
        var providerKnown = body.Provider is { } provider && AssistProviders.All.Contains(provider, StringComparer.Ordinal);
        if (!providerKnown)
        {
            errors["provider"] = [$"Choose one of {string.Join(", ", AssistProviders.All)}."];
        }
        else if (!models.Any(model => model.Provider == body.Provider && model.Id == body.Model))
        {
            errors["model"] = ["Choose a model this instance offers for that provider."];
        }

        if (apiKey is null)
        {
            if (providerKnown && body.Provider != storedProvider)
            {
                errors["apiKey"] = ["Enter the provider's API key."];
            }
        }
        else if (apiKey.Length is < MinimumKeyLength or > MaximumKeyLength)
        {
            errors["apiKey"] = [$"An API key is {MinimumKeyLength} to {MaximumKeyLength} characters."];
        }

        if (body.Enabled is null)
        {
            errors["enabled"] = ["Say whether the server agent is switched on."];
        }

        if (body.MonthlyTokenBudget is not (>= MinimumBudget and <= MaximumBudget))
        {
            errors["monthlyTokenBudget"] = ["The monthly budget is between 1000 and 1000000000 tokens."];
        }

        return errors.Count == 0
               && body is { Provider: { } chosen, Model: { } picked, Enabled: { } enabled, MonthlyTokenBudget: { } budget }
            ? (new ServerAgentEdit(chosen, picked, apiKey, enabled, budget) { DailyDigest = body.DailyDigest }, errors)
            : (null, errors);
    }
}
