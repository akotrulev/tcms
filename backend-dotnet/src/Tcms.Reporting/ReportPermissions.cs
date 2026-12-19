namespace Tcms.Reporting;

/// <summary>The permission keys reporting checks (roles spec §A5).</summary>
internal static class ReportPermissions
{
    /// <summary>Reading reports and analytics, and saving a definition of one's own.</summary>
    public const string View = "report:view";

    /// <summary>The one sentence a caller who sees the project and lacks <see cref="View"/> is refused with.</summary>
    public const string MayNotView = "You do not have permission to view reports in this project.";
}
