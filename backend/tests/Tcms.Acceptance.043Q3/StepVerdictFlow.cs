using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// One person testing one release: each record or clear first reads the release and replaces the verdict the contents show, a cleared
/// one included.
/// </summary>
public sealed class StepVerdictFlow(
    StepVerdictClient verdicts, CutClient cuts, Guid releaseId, CancellationToken cancellationToken)
{
    public async Task PassAsync(params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        foreach (var key in keys)
        {
            await verdicts.RecordAsync(releaseId, key, StepBodies.Passed("SCREEN", await CurrentAsync(key)), cancellationToken);
        }
    }

    public async Task PassApiOnlyAsync(string key) =>
        await verdicts.RecordAsync(releaseId, key, StepBodies.Passed("API_ONLY", await CurrentAsync(key)), cancellationToken);

    public async Task FailAsync(string key, string note, string checkedSurface = "SCREEN") =>
        await verdicts.RecordAsync(releaseId, key, StepBodies.Failed(checkedSurface, note, await CurrentAsync(key)), cancellationToken);

    public async Task NotTestedAsync(string key, string note) =>
        await verdicts.RecordAsync(releaseId, key, StepBodies.NotTested(note, await CurrentAsync(key)), cancellationToken);

    public async Task ClearAsync(string key) =>
        await verdicts.ClearAsync(releaseId, key, await CurrentAsync(key), cancellationToken);

    public async Task<Guid?> CurrentAsync(string key) =>
        (await cuts.ContentsAsync(releaseId, cancellationToken)).Issues.Single(issue => issue.Key == key).Verdict?.Id;
}
