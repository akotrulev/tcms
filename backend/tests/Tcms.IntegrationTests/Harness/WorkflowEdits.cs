using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The edits a settings screen makes to the served workflow document before it sends the whole thing back (plan 030 Q1). Each returns a
/// new document; positions are left as served, so the server is the one renumbering them.
/// </summary>
public static class WorkflowEdits
{
    public static ProjectWorkflow WithoutStatus(this ProjectWorkflow workflow, string name)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with { Statuses = workflow.Statuses.Where(status => status.Name != name).ToList() };
    }

    public static ProjectWorkflow WithStatusRenamed(this ProjectWorkflow workflow, string from, string to)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with { Statuses = workflow.Statuses.Select(status => status.Name == from ? status with { Name = to } : status).ToList() };
    }

    public static ProjectWorkflow WithBlocking(this ProjectWorkflow workflow, string name, bool blocking)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with
        {
            Statuses = workflow.Statuses.Select(status => status.Name == name ? status with { Blocking = blocking } : status).ToList(),
        };
    }

    public static ProjectWorkflow WithFirstStatusLast(this ProjectWorkflow workflow)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with { Statuses = [.. workflow.Statuses.Skip(1), workflow.Statuses.First()] };
    }
}
