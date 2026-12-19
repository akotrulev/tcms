using System.Globalization;
using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary><c>/api/v1/projects/{projectId}/analytics</c>: burn-up, cycle time and cumulative flow (plan 031 B5 ports them).</summary>
public sealed class AnalyticsClient(ApiClient api, string token)
{
    public Task<RestResponse> BurnUpRawAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken) =>
        GetAsync($"{Analytics(projectId)}/burn-up?releaseId={releaseId:D}", cancellationToken);

    public async Task<BurnUpReport> BurnUpAsync(Guid projectId, Guid releaseId, CancellationToken cancellationToken) =>
        await ReadAsync<BurnUpReport>($"{Analytics(projectId)}/burn-up?releaseId={releaseId:D}", cancellationToken);

    /// <summary><paramref name="days"/> null sends no window.</summary>
    public Task<RestResponse> CycleTimeRawAsync(Guid projectId, int? days, CancellationToken cancellationToken) =>
        GetAsync(Windowed($"{Analytics(projectId)}/cycle-time", "days", days), cancellationToken);

    public async Task<CycleTimeReport> CycleTimeAsync(Guid projectId, int? days, CancellationToken cancellationToken) =>
        await ReadAsync<CycleTimeReport>(Windowed($"{Analytics(projectId)}/cycle-time", "days", days), cancellationToken);

    /// <summary><paramref name="weeks"/> null sends no window.</summary>
    public Task<RestResponse> FlowRawAsync(Guid projectId, int? weeks, CancellationToken cancellationToken) =>
        GetAsync(Windowed($"{Analytics(projectId)}/flow", "weeks", weeks), cancellationToken);

    public async Task<CumulativeFlowReport> FlowAsync(Guid projectId, int? weeks, CancellationToken cancellationToken) =>
        await ReadAsync<CumulativeFlowReport>(Windowed($"{Analytics(projectId)}/flow", "weeks", weeks), cancellationToken);

    private static string Analytics(Guid projectId) => $"/api/v1/projects/{projectId:D}/analytics";

    private static string Windowed(string path, string name, int? window) =>
        window is { } value ? $"{path}?{name}={value.ToString(CultureInfo.InvariantCulture)}" : path;

    private Task<RestResponse> GetAsync(string path, CancellationToken cancellationToken)
    {
        var request = new RestRequest(path);
        return api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);
    }

    private async Task<T> ReadAsync<T>(string path, CancellationToken cancellationToken)
    {
        var response = await GetAsync(path, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {path}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }
}
