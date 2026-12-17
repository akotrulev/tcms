using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>GET /api/v1/projects/{projectId}/step-suggestions</c>: the step corpus the editor completes from, most used first
/// (plan 027 Q4). Plan 027 B3 ports it.
/// </summary>
public sealed class StepSuggestionClient(ApiClient api, string token)
{
    /// <summary>The corpus, narrowed by <paramref name="fragment"/> when there is one; the client encodes it, so <c>100%</c> goes out as <c>100%25</c>.</summary>
    public Task<RestResponse> ListRawAsync(Guid projectId, string? fragment, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}/step-suggestions");
        if (fragment is not null)
        {
            request.AddQueryParameter("q", fragment);
        }

        return api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
    }

    public async Task<IReadOnlyList<StepSuggestion>> ListAsync(
        Guid projectId, string? fragment, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, fragment, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/projects/{projectId}/step-suggestions: {response.Content}");
        return ApiClient.Deserialize<List<StepSuggestion>>(response);
    }
}
