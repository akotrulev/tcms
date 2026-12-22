using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// One person testing one release: each record or clear first reads the release, and replaces the verdict the contents show,
/// a cleared one included.
/// </summary>
public sealed class ReadVerdictFlow(
    ReadVerdictClient verdicts, CutClient cuts, Guid releaseId, CancellationToken cancellationToken)
{
    public async Task<ReleaseIssue> PassAsync(string key, string checkedSurface = "SCREEN") =>
        await verdicts.RecordAsync(releaseId, key, ReadBodies.Pass(checkedSurface, await CurrentAsync(key)), cancellationToken);

    public async Task<ReleaseIssue> FailAsync(string key, string note, string checkedSurface = "SCREEN") =>
        await verdicts.RecordAsync(releaseId, key, ReadBodies.Fail(checkedSurface, note, await CurrentAsync(key)), cancellationToken);

    public async Task<ReleaseIssue> NotTestedAsync(string key, string note) =>
        await verdicts.RecordAsync(releaseId, key, ReadBodies.NotTested(note, await CurrentAsync(key)), cancellationToken);

    public async Task<ReleaseIssue> ClearAsync(string key) =>
        await verdicts.ClearAsync(releaseId, key, await CurrentAsync(key), cancellationToken);

    private async Task<Guid?> CurrentAsync(string key) =>
        (await cuts.ContentsAsync(releaseId, cancellationToken)).Issues.Single(issue => issue.Key == key).Verdict?.Id;
}
