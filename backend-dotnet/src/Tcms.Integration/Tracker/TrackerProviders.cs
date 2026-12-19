using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>A provider as a form sends it: the member's exact name, and nothing <c>Enum.TryParse</c> would also take.</summary>
internal static class TrackerProviders
{
    public const string Choose = "Choose Jira Cloud, Jira Data Center or Azure DevOps.";

    public static TrackerProvider? Parse(string? wire) => wire?.Trim() switch
    {
        nameof(TrackerProvider.JIRA_CLOUD) => TrackerProvider.JIRA_CLOUD,
        nameof(TrackerProvider.JIRA_DC) => TrackerProvider.JIRA_DC,
        nameof(TrackerProvider.AZURE_DEVOPS) => TrackerProvider.AZURE_DEVOPS,
        _ => null,
    };
}
