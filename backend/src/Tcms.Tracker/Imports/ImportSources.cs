using Microsoft.Extensions.Logging;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The Java <c>ImportSources</c> and <c>ImportSites</c>: the one door to a source. It vets the site before a source is chosen
/// (a source that composes no URL, as the tests' fake, is vetted too), picks the first <see cref="IImportSource"/> claiming the
/// provider and counts the call. Nothing of the connection is logged.
/// </summary>
internal sealed partial class ImportSources(
    IEnumerable<IImportSource> sources, ImportUrlGuard guard, ILogger<ImportSources> logger)
{
    private const string Ok = "ok";
    private const string Refused = "refused";
    private const string Unavailable = "unavailable";
    private const string NotFound = "That project was not found, or this account cannot read it.";

    /// <exception cref="ImportUrlRefusedException">The site may not be dialled; no source was asked.</exception>
    /// <exception cref="ImportSourceUnavailableException">The source did not answer.</exception>
    public async Task<T> CallAsync<T>(
        ImportConnection connection, Func<IImportSource, Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            var verdict = await guard.CheckAsync(connection.SiteUrl, cancellationToken);
            if (verdict != ImportUrlGuard.Verdict.Allowed)
            {
                throw ImportUrlRefusedException.ForUrl(connection.SiteUrl, verdict);
            }

            var answer = await call(ForProvider(connection.Provider));
            Count(connection.Provider, Ok);
            return answer;
        }
        catch (ImportUrlRefusedException)
        {
            Failed(connection.Provider, Refused);
            throw;
        }
        catch (ImportSourceUnavailableException)
        {
            Failed(connection.Provider, Unavailable);
            throw;
        }
    }

    /// <summary>The source's own count of one project's issues, asked before a project too large to import is read whole.</summary>
    /// <exception cref="ImportSourceUnavailableException">The credential cannot see the project: one state for every
    /// source-side failure, so this is no oracle for what exists in the source.</exception>
    public async Task<int> IssueCountAsync(ImportConnection connection, string projectKey, CancellationToken cancellationToken)
    {
        var projects = await CallAsync(
            connection, source => source.ProjectsAsync(connection, cancellationToken), cancellationToken);
        return projects.FirstOrDefault(found => string.Equals(found.Key, projectKey, StringComparison.OrdinalIgnoreCase))?.IssueCount
            ?? throw new ImportSourceUnavailableException(NotFound);
    }

    private IImportSource ForProvider(ImportProvider provider) =>
        sources.FirstOrDefault(source => source.Supports(provider))
        ?? throw new InvalidOperationException($"No IImportSource claims {provider}: this build has no reader for it.");

    private void Failed(ImportProvider provider, string outcome)
    {
        Count(provider, outcome);
        LogFailedCall(TrackerTelemetry.ProviderName(provider), outcome);
    }

    private static void Count(ImportProvider provider, string outcome) =>
        TrackerTelemetry.ImportSourceCalls.Add(
            1,
            new KeyValuePair<string, object?>(TrackerTelemetry.ProviderTag, TrackerTelemetry.ProviderName(provider)),
            new KeyValuePair<string, object?>(Tcms.Http.Telemetry.TelemetryAttributes.Outcome, outcome));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Import source call failed for provider {Provider}: {Outcome}")]
    private partial void LogFailedCall(string provider, string outcome);
}
