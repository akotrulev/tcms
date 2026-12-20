using RestSharp;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>The six stack operations that need <c>project:settings</c>, each as one call a test can name (plan 036 Q1).</summary>
public static class StackActions
{
    public static readonly string[] Names = ["add", "rename", "reorder", "archive", "unarchive", "delete"];

    /// <summary>What an action needs: the project, a stack to rename or archive or delete, an archived one to unarchive, and the whole active order.</summary>
    public sealed record Targets(Guid Project, Guid Active, Guid Archived, IReadOnlyList<Guid> Order);

    public static Task<RestResponse> AskAsync(StackClient stacks, string action, Targets targets, CancellationToken cancellationToken) =>
        action switch
        {
            "add" => stacks.CreateRawAsync(targets.Project, new CaseBody().With("name", "Mobile"), null, cancellationToken),
            "rename" => stacks.UpdateRawAsync(targets.Active, new CaseBody().With("name", "Server"), cancellationToken),
            "reorder" => stacks.ReorderRawAsync(targets.Project, targets.Order, cancellationToken),
            "archive" => stacks.ArchiveRawAsync(targets.Active, cancellationToken),
            "unarchive" => stacks.UnarchiveRawAsync(targets.Archived, cancellationToken),
            "delete" => stacks.DeleteRawAsync(targets.Active, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "No such stack action."),
        };
}
