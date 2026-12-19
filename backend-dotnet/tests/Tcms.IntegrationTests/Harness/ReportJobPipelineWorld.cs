namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What the report pipeline tests stand on (plan 031 Q3): two companies, each with a project, a run with results and a Test
/// Lead to ask for reports; and an Acme member with no grant.
/// </summary>
public sealed record ReportJobPipelineWorld(
    ReportingProject Acme,
    ReportingProject Umbra,
    Guid Run,
    Guid UmbraRun,
    Guid Lead,
    Guid NoGrant,
    Guid UmbraLead)
{
    public ReportingProject ProjectOf(Guid projectId) => projectId == Umbra.Project ? Umbra : Acme;

    public Guid RunOf(Guid projectId) => projectId == Umbra.Project ? UmbraRun : Run;
}
