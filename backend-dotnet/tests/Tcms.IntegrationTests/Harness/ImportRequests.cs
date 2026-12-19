using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The import request bodies (plan 030 Q3).</summary>
public static class ImportRequests
{
    /// <summary>A Jira Cloud connection whose site is public, so the URL guard allows it.</summary>
    public static ImportConnection Connection() => ConnectionTo("https://northwind.atlassian.net");

    public static ImportConnection ConnectionTo(string siteUrl) =>
        new("ops@northwind.test", "not-a-real-token", ImportProvider.JIRA_CLOUD, siteUrl);

    public static ImportPreviewInput Preview(Guid projectId) => new(Connection(), projectId, "PROJ");

    /// <summary>
    /// A run of <c>PROJ</c> with every status of <see cref="SourceSnapshots"/> mapped onto <paramref name="targetStatusId"/>:
    /// the server checks the mapping's coverage, not which target was chosen.
    /// </summary>
    public static ImportInput Run(Guid projectId, Guid targetStatusId, ImportOptions options) =>
        new(
            Connection(),
            options,
            projectId,
            "PROJ",
            [new StatusMappingEntry("New", targetStatusId), new StatusMappingEntry("Awaiting Triage", targetStatusId)]);

    /// <summary>The Java <c>ImportOptions.defaults()</c>: no label per sprint, the backlog order kept.</summary>
    public static ImportOptions Defaults() => new(false, true);

    /// <summary>
    /// The setting a private-host refusal names, spelled as the target's operator sets it: the Java's property, or the .NET
    /// configuration key (plan 030 §5).
    /// </summary>
    public static string PrivateHostsSetting(Target target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.IsDotnet ? "Tcms:Tracker:Imports:AllowPrivateHosts" : "tcms.tracker.imports.allow-private-hosts";
    }
}
