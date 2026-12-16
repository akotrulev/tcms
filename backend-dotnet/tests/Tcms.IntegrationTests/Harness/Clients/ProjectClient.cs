using RestSharp;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}</c>, the project-scoped read, as the bearer of <paramref name="token"/>.</summary>
public sealed class ProjectClient(ApiClient api, string token)
{
    public Task<RestResponse> GetRawAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}");
        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    /// <summary>Reads the project <paramref name="times"/> times and returns every answer, in order.</summary>
    public async Task<IReadOnlyList<RestResponse>> GetRawRepeatedlyAsync(Guid projectId, int times, CancellationToken cancellationToken)
    {
        var responses = new List<RestResponse>();
        foreach (var _ in Enumerable.Range(0, times))
        {
            responses.Add(await GetRawAsync(projectId, cancellationToken));
        }

        return responses;
    }
}
