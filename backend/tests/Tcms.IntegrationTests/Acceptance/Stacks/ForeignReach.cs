using RestSharp;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// The fourteen operations that name Acme's stack, release, project or issue, asked by a caller who may not see them (plan 036 Q1): one name
/// each, so a test is one cell of the actor-by-operation table.
/// </summary>
public sealed class ForeignReach(ApiClient api, StacksWorld world, string issueKey, CancellationToken cancellationToken)
{
    /// <summary>The stack and release operations, then the two issue operations.</summary>
    public static readonly string[] StackAndReleaseOperations =
    [
        "listStacks", "createStack", "reorderStacks", "updateStack", "archiveStack", "unarchiveStack", "deleteStack",
        "listReleases", "getRelease", "updateRelease", "getReleaseReadiness", "getRoadmap",
    ];

    public static readonly string[] IssueOperations = ["includeInRelease", "excludeFromRelease"];

    public Task<RestResponse> AskAsync(string operation, string token)
    {
        var stacks = api.Stacks(token);
        var releases = api.Releases(token);
        var issues = api.Issues(token);
        return operation switch
        {
            "listStacks" => stacks.ListRawAsync(world.Project, false, cancellationToken),
            "createStack" => stacks.CreateRawAsync(world.Project, new CaseBody().With("name", "Backend"), null, cancellationToken),
            "reorderStacks" => stacks.ReorderRawAsync(world.Project, [world.Main], cancellationToken),
            "updateStack" => stacks.UpdateRawAsync(world.Main, new CaseBody().With("name", "Core"), cancellationToken),
            "archiveStack" => stacks.ArchiveRawAsync(world.Main, cancellationToken),
            "unarchiveStack" => stacks.UnarchiveRawAsync(world.Main, cancellationToken),
            "deleteStack" => stacks.DeleteRawAsync(world.Main, cancellationToken),
            "listReleases" => releases.ListRawAsync(world.Project, cancellationToken),
            "getRelease" => releases.GetRawAsync(world.MainRelease, cancellationToken),
            "updateRelease" => releases.UpdateRawAsync(world.MainRelease, new CaseBody().With("description", "Edited"), cancellationToken),
            "getReleaseReadiness" => releases.ReadinessRawAsync(world.MainRelease, cancellationToken),
            "getRoadmap" => releases.RoadmapRawAsync(world.Project, cancellationToken),
            "includeInRelease" => issues.IncludeRawAsync(issueKey, cancellationToken),
            "excludeFromRelease" => issues.ExcludeRawAsync(issueKey, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "No such operation."),
        };
    }
}
