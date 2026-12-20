namespace Tcms.Reporting;

/// <summary>The permission keys reporting checks (roles spec §A5).</summary>
internal static class ReportPermissions
{
    /// <summary>Reading reports and analytics, and saving a definition of one's own.</summary>
    public const string View = "project:contribute";

    /// <summary>Asking for a report and downloading its file: what leaves the server.</summary>
    public const string Export = "project:contribute";

    /// <summary>The one sentence a caller who sees the project and lacks <see cref="View"/> is refused with.</summary>
    public const string MayNotView = "You do not have permission to view reports in this project.";

    /// <summary>The refusal of a request for a report from a caller who lacks <see cref="Export"/>.</summary>
    public const string MayNotGenerate = "You do not have permission to generate reports in this project.";
}
