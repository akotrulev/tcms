using System.Diagnostics;
using Tcms.Http.Telemetry;

namespace Tcms.Provisioning;

/// <summary>
/// <c>Tcms.Provisioning</c>'s source (plan 026 §4, B9): one span per verb run, carrying the company and user ids it acted
/// on and its exit code. Never a slug, an address, a name or an activation link.
/// </summary>
internal static class ProvisioningTelemetry
{
    public const string ProvisionCompanySpan = "provisioning.provision_company";

    public const string GrantInstanceAdminSpan = "provisioning.grant_instance_admin";

    public const string IssueInvitationSpan = "provisioning.issue_invitation";

    public const string ExportCompanySpan = "provisioning.export_company";

    /// <summary>The OpenTelemetry process convention's attribute for an exit status.</summary>
    public const string ExitCode = "process.exit.code";

    public static readonly ActivitySource Source = TcmsTelemetry.For("Provisioning").Source;
}
