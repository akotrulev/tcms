namespace Tcms.Tracker.Imports;

/// <summary>
/// The Java <c>ImportUrlRefusedException</c>: <see cref="ImportUrlGuard"/> refused the site before it was dialled, answered
/// <c>400</c> with this message. The message names the host and never the path, so it cannot echo something somebody pasted.
/// </summary>
internal sealed class ImportUrlRefusedException : Exception
{
    public ImportUrlRefusedException()
    {
    }

    public ImportUrlRefusedException(string message)
        : base(message)
    {
    }

    public ImportUrlRefusedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <param name="url">The refused address; only its host is repeated.</param>
    /// <param name="verdict">The rule that refused it, never <see cref="ImportUrlGuard.Verdict.Allowed"/>.</param>
    public static ImportUrlRefusedException ForUrl(string url, ImportUrlGuard.Verdict verdict)
    {
        var host = Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Host.Length > 0 ? parsed.Host : "that address";
        return new ImportUrlRefusedException(verdict switch
        {
            ImportUrlGuard.Verdict.Malformed =>
                "That is not a site address this product can read. It should look like https://your-company.atlassian.net.",
            ImportUrlGuard.Verdict.NotHttps =>
                "The site address must start with https://. A token sent over plain http is already spent by the time anything "
                + "redirects to TLS.",
            ImportUrlGuard.Verdict.Unresolvable => $"No server answers to {host}. Check the spelling of the site address.",
            ImportUrlGuard.Verdict.PrivateDestination =>
                $"This instance will not connect to {host}, which resolves inside its own network. A self-hosted source on a "
                + $"private network needs an operator to set {ImportSettings.SectionName}:{nameof(ImportSettings.AllowPrivateHosts)}.",
            _ => throw new ArgumentOutOfRangeException(nameof(verdict), verdict, "Only a refusal has a sentence."),
        });
    }
}
