using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The review-to-close world of one project (plan 030 Q1): the lead turns <c>reviewEnabledIssue</c> on or off and files the issues,
/// the assignee walks them.
/// </summary>
public sealed class CloseGuardFlow(ApiClient api, string leadToken, Guid projectId, IssueFlow lead, IssueFlow assignee, CancellationToken cancellationToken)
{
    public async Task SetAsync(bool on)
    {
        var response = await api.Projects(leadToken).UpdateSettingsRawAsync(
            projectId,
            new ProjectSettingsUpdate(
                authorMayApproveOwnWork: false,
                editAfterApproval: EditAfterApproval.RETAIN,
                releaseAreaLimit: 9,
                requireApprovedCaseForRun: false,
                requiredPeerReviews: 0,
                reviewEnabledCase: false,
                reviewEnabledDoc: false,
                reviewEnabledIssue: on,
                reviewEnabledPlan: false,
                reviewEnabledSuite: false,
                trackTime: null),
            cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT …/settings: {response.Content}");
    }

    /// <summary>An issue the lead files, walked by the assignee's own session to the last status short of Done.</summary>
    public async Task<string> InReviewAsync(IssueClient leadIssues, string typeName, string title, Guid? assigneeId)
    {
        ArgumentNullException.ThrowIfNull(leadIssues);
        var body = await lead.BodyAsync(typeName, title);
        var created = await leadIssues.CreateAsync(body.With("assigneeId", assigneeId), cancellationToken);
        await assignee.WalkToInReviewAsync(created.Key);
        return created.Key;
    }

    /// <summary>The moves the issue's card offers on the project's first board, as the bearer of <paramref name="token"/>.</summary>
    public async Task<IReadOnlyList<string>> BoardCardMovesAsync(string token, string key)
    {
        var boards = await api.Boards(token).ListAsync(projectId, cancellationToken);
        var contents = await api.Boards(token).CardsAsync(boards[0].Id, cancellationToken);
        var card = contents.Lanes.SelectMany(lane => lane.Cards).Single(candidate => candidate.Key == key);
        return card.AllowedTransitions.Select(status => status.Name).ToList();
    }
}
