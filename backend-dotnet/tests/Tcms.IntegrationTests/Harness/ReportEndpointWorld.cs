namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the report endpoint tests stand on (plan 031 Q3): Acme with two projects and their runs, Umbra with one project, and
/// four Acme members — a Test Lead on both Acme projects, one holding <c>report:view</c> only and one holding neither report
/// key (both on <see cref="Project"/>, by custom roles), and one with no grant.
/// </summary>
public sealed record ReportEndpointWorld(
    Guid Acme,
    Guid Project,
    Guid Sibling,
    Guid UmbraProject,
    Guid Run,
    Guid SiblingRun,
    Guid Lead,
    Guid ScreenOnly,
    Guid ReportBlind,
    Guid NoGrant,
    Guid ScreenOnlyRole,
    Guid ReportBlindRole)
{
    public Guid RunOf(Guid projectId) => projectId == Sibling ? SiblingRun : Run;
}
