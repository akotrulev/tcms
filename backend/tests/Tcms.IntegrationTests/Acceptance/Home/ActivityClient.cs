using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Home;

/// <summary><c>getActivity</c> as one bearer reads it.</summary>
public sealed class ActivityClient(ApiClient api, string token)
{
    private const string Activity = "/api/v1/home/activity";

    public Task<RestResponse> GetRawAsync(Guid? projectId, string? since, CancellationToken cancellationToken)
    {
        var request = new RestRequest(Activity).AddHeader("Authorization", $"Bearer {token}");
        if (projectId is { } id)
        {
            request.AddQueryParameter("projectId", id.ToString("D"));
        }

        if (since is not null)
        {
            request.AddQueryParameter("since", since);
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    public async Task<HomeActivity> GetAsync(Guid? projectId, string? since, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, since, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Activity}: {response.Content}");
        return ApiClient.Deserialize<HomeActivity>(response);
    }
}
