using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/reviews</c>: a subject's reviews, and the four writes on one review — a peer verdict,
/// a comment and its resolution, a reviewer asked and withdrawn — as the bearer of <paramref name="token"/> (plan 026 Q6).
/// Every write answers the whole review.
/// </summary>
public sealed class ReviewClient(ApiClient api, string token)
{
    /// <summary><c>GET …/reviews?subjectType=&amp;subjectId=</c> with <paramref name="subjectType"/> as written (<c>RUN</c> included).</summary>
    public Task<RestResponse> ListRawAsync(Guid projectId, string subjectType, Guid subjectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/reviews")
                .AddQueryParameter("subjectType", subjectType)
                .AddQueryParameter("subjectId", subjectId.ToString("D"))),
            cancellationToken);

    /// <summary>The subject's reviews, newest first; an empty list is the ordinary answer.</summary>
    public async Task<IReadOnlyList<Review>> ListAsync(
        Guid projectId, ReviewSubjectType subjectType, Guid subjectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, subjectType.ToString(), subjectId, cancellationToken);
        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.OK),
            $"GET /api/v1/projects/{projectId}/reviews?subjectType={subjectType}&subjectId={subjectId}: {response.Content}");
        return ApiClient.Deserialize<List<Review>>(response);
    }

    public Task<RestResponse> ParticipateRawAsync(Guid projectId, Guid reviewId, ReviewVerdictDto input, CancellationToken cancellationToken) =>
        PostAsync($"/api/v1/projects/{projectId:D}/reviews/{reviewId:D}/participations", input, cancellationToken);

    public async Task<Review> ParticipateAsync(
        Guid projectId, Guid reviewId, ReviewVerdictDto input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ParticipateRawAsync(projectId, reviewId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST …/reviews/{reviewId}/participations {input.Verdict}: {response.Content}");
        return ApiClient.Deserialize<Review>(response);
    }

    public Task<RestResponse> CommentRawAsync(Guid projectId, Guid reviewId, ReviewCommentInput input, CancellationToken cancellationToken) =>
        PostAsync($"/api/v1/projects/{projectId:D}/reviews/{reviewId:D}/comments", input, cancellationToken);

    public async Task<Review> CommentAsync(
        Guid projectId, Guid reviewId, ReviewCommentInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await CommentRawAsync(projectId, reviewId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST …/reviews/{reviewId}/comments: {response.Content}");
        return ApiClient.Deserialize<Review>(response);
    }

    public Task<RestResponse> ResolveRawAsync(
        Guid projectId, Guid reviewId, Guid commentId, ReviewCommentResolutionInput input, CancellationToken cancellationToken) =>
        ResolveRawAsync(projectId, reviewId, commentId, JsonSerializer.Serialize(input, TcmsJson.Options), cancellationToken);

    /// <summary><c>PUT …/comments/{commentId}/resolution</c> with <paramref name="jsonBody"/> as written (<c>{}</c> has no <c>resolved</c>).</summary>
    public Task<RestResponse> ResolveRawAsync(Guid projectId, Guid reviewId, Guid commentId, string jsonBody, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/reviews/{reviewId:D}/comments/{commentId:D}/resolution", Method.Put)
                .AddStringBody(jsonBody, ContentType.Json)),
            cancellationToken);

    public async Task<Review> ResolveAsync(
        Guid projectId, Guid reviewId, Guid commentId, ReviewCommentResolutionInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await ResolveRawAsync(projectId, reviewId, commentId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"PUT …/comments/{commentId}/resolution {input.Resolved}: {response.Content}");
        return ApiClient.Deserialize<Review>(response);
    }

    public Task<RestResponse> AssignRawAsync(Guid projectId, Guid reviewId, ReviewAssignmentInput input, CancellationToken cancellationToken) =>
        PostAsync($"/api/v1/projects/{projectId:D}/reviews/{reviewId:D}/assignees", input, cancellationToken);

    public async Task<Review> AssignAsync(
        Guid projectId, Guid reviewId, ReviewAssignmentInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await AssignRawAsync(projectId, reviewId, input, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST …/reviews/{reviewId}/assignees: {response.Content}");
        return ApiClient.Deserialize<Review>(response);
    }

    public Task<RestResponse> UnassignRawAsync(Guid projectId, Guid reviewId, Guid assignmentId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/reviews/{reviewId:D}/assignees/{assignmentId:D}", Method.Delete)),
            cancellationToken);

    public async Task<Review> UnassignAsync(
        Guid projectId, Guid reviewId, Guid assignmentId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UnassignRawAsync(projectId, reviewId, assignmentId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"DELETE …/reviews/{reviewId}/assignees/{assignmentId}: {response.Content}");
        return ApiClient.Deserialize<Review>(response);
    }

    private Task<RestResponse> PostAsync<T>(string path, T body, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest(path, Method.Post).AddStringBody(JsonSerializer.Serialize(body, TcmsJson.Options), ContentType.Json)),
            cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
