using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>GET /api/v1/cases/search</c>: the one case read that spans projects (plan 027 Q2). Plan 027 B3 ports it.</summary>
public sealed class CaseSearchClient(ApiClient api, string token)
{
    private const string Path = "/api/v1/cases/search";

    public Task<RestResponse> SearchRawAsync(CaseQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var request = new RestRequest(Path);
        foreach (var pair in query.Pairs)
        {
            request.AddQueryParameter(pair.Key, pair.Value);
        }

        return api.ExecuteAsync(token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
    }

    public async Task<CaseSearchPageDto> SearchAsync(CaseQuery query, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await SearchRawAsync(query, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET {Path}: {response.Content}");
        return ApiClient.Deserialize<CaseSearchPageDto>(response);
    }
}
