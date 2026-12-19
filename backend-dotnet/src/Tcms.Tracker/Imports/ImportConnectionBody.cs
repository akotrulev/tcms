using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The connection as sent, every member nullable so that an absent one is a named <c>400</c>. A class and not a record: a
/// generated <c>ToString()</c> would print the token.
/// </summary>
internal sealed class ImportConnectionBody
{
    private const string Incomplete =
        "Name the provider, the site address and an API token. The token is used for this import and is not stored afterwards.";

    public string? Provider { get; init; }

    public string? SiteUrl { get; init; }

    public string? AccountEmail { get; init; }

    public string? ApiToken { get; init; }

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Errors => FieldErrors.One("connection", Incomplete);

    /// <summary>
    /// The connection, or null when it names no provider or no usable token; a line break in a token cannot go into a header.
    /// An absent site is left to the URL guard, which words that refusal.
    /// </summary>
    public ImportConnection? Read() =>
        ProviderNamed() is { } provider && !string.IsNullOrWhiteSpace(ApiToken) && !ApiToken.Any(char.IsControl)
            ? new ImportConnection(AccountEmail, ApiToken, provider, SiteUrl ?? string.Empty)
            : null;

    private ImportProvider? ProviderNamed() =>
        Enum.GetValues<ImportProvider>().Cast<ImportProvider?>().FirstOrDefault(provider => provider.ToString() == Provider);
}
