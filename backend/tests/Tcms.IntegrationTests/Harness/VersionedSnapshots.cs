using Tcms.Http.Contract;
using Tcms.Tracker.Imports;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A source project whose issues name fix versions, and the run that imports it (plan 036 Q1): <see cref="SourceSnapshots"/> carries one
/// unreleased version and nothing else, so it cannot say which versions shipped.
/// </summary>
public static class VersionedSnapshots
{
    private static readonly DateTimeOffset IssuedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// One <c>New</c> story per entry of <paramref name="fixVersionsPerIssue"/>, keyed <c>&lt;prefix&gt;-n</c> from 1, each naming the
    /// versions listed for it; <paramref name="versions"/> says which of them the source has released.
    /// </summary>
    public static SourceProjectSnapshot Of(string keyPrefix, IReadOnlyList<SourceVersion> versions, params string[][] fixVersionsPerIssue)
    {
        ArgumentNullException.ThrowIfNull(fixVersionsPerIssue);
        var count = fixVersionsPerIssue.Length;
        return new SourceProjectSnapshot(
            [.. fixVersionsPerIssue.Select((fixVersions, index) => Issue(keyPrefix, index + 1, fixVersions))],
            [new SourceStatus("New", "new", count)],
            [new SourceType("Story", false, count)],
            versions,
            [],
            [],
            0);
    }

    /// <summary>A run of <paramref name="sourceKey"/> into <paramref name="projectId"/> over <paramref name="provider"/>, <c>New</c> onto <paramref name="targetStatusId"/>.</summary>
    public static ImportInput Run(Guid projectId, Guid targetStatusId, string sourceKey, ImportProvider provider) =>
        new(
            new ImportConnection("ops@northwind.test", "not-a-real-token", provider, "https://northwind.atlassian.net"),
            ImportRequests.Defaults(),
            projectId,
            sourceKey,
            [new StatusMappingEntry("New", targetStatusId)]);

    private static SourceIssue Issue(string keyPrefix, int index, IReadOnlyList<string> fixVersions) =>
        new(
            $"{keyPrefix}-{index}",
            "Story",
            "New",
            $"Issue {index}",
            "As read from the source.",
            null,
            null,
            null,
            null,
            [],
            fixVersions,
            [],
            index,
            IssuedAt,
            []);
}
