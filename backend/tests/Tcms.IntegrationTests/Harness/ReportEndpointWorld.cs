namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the report endpoint tests stand on (plan 031 Q3): Acme with two projects and their runs, Umbra with one project, and
/// four Acme members — a Manager on both Acme projects, a Member and an Automation Service (both on <see cref="Project"/>),
/// and one with no grant.
/// </summary>
public sealed record ReportEndpointWorld(
    Guid Acme,
    Guid Project,
    Guid Sibling,
    Guid UmbraProject,
    Guid Run,
    Guid SiblingRun,
    Guid Lead,
    Guid Member,
    Guid Reader,
    Guid NoGrant)
{
    public Guid RunOf(Guid projectId) => projectId == Sibling ? SiblingRun : Run;
}
