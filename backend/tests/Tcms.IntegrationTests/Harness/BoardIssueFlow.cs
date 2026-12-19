using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Issues filed with an assignee and walked along the seeded line through the endpoints, for the composition tests.</summary>
public sealed class BoardIssueFlow(IssueClient issues, TrackerProbe rows, Guid companyId, CancellationToken cancellationToken)
{
    private static readonly string[] ToInReview = ["Refining", "Ready to develop", "In progress", "In review"];

    /// <summary>Files an issue of <paramref name="typeName"/> assigned to <paramref name="assigneeId"/> and answers its key.</summary>
    public async Task<string> FiledAsync(Guid projectId, string typeName, string title, Guid assigneeId)
    {
        var body = await Flow(projectId).BodyAsync(typeName, title);
        return (await issues.CreateAsync(body.With("assigneeId", assigneeId), cancellationToken)).Key;
    }

    public Task WalkToInReviewAsync(Guid projectId, string key) => Flow(projectId).MoveThroughAsync(key, ToInReview);

    public Task WalkToDoneAsync(Guid projectId, string key) => Flow(projectId).WalkToDoneAsync(key);

    private IssueFlow Flow(Guid projectId) => new(issues, rows, companyId, projectId, cancellationToken);
}
