using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/run-schedules</c>: list, read, create, replace and delete (plan 028 B9 ports them). Bodies go as
/// the test wrote them (<see cref="CaseBody"/>), because the <c>PUT</c> reads an omitted member as a clear.
/// </summary>
public sealed class RunScheduleClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest(Schedules(projectId))), cancellationToken);

    public async Task<IReadOnlyList<RunSchedule>> ListAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Schedules(projectId)}: {response.Content}");
        return ApiClient.Deserialize<List<RunSchedule>>(response);
    }

    public Task<RestResponse> GetRawAsync(Guid projectId, Guid scheduleId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Schedules(projectId)}/{scheduleId:D}")), cancellationToken);

    public async Task<RunSchedule> GetAsync(Guid projectId, Guid scheduleId, CancellationToken cancellationToken)
    {
        var response = await GetRawAsync(projectId, scheduleId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET {Schedules(projectId)}/{scheduleId}: {response.Content}");
        return ApiClient.Deserialize<RunSchedule>(response);
    }

    public Task<RestResponse> CreateRawAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest(Schedules(projectId), Method.Post).AddStringBody(body.ToJson(), ContentType.Json)), cancellationToken);
    }

    /// <summary>A create that must answer <c>201</c>.</summary>
    public async Task<RunSchedule> CreateAsync(Guid projectId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await CreateRawAsync(projectId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"POST {Schedules(projectId)} {body.ToJson()}: {response.Content}");
        return ApiClient.Deserialize<RunSchedule>(response);
    }

    public Task<RestResponse> ReplaceRawAsync(Guid projectId, Guid scheduleId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"{Schedules(projectId)}/{scheduleId:D}", Method.Put).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    /// <summary>A replacement that must answer <c>200</c>.</summary>
    public async Task<RunSchedule> ReplaceAsync(Guid projectId, Guid scheduleId, CaseBody body, CancellationToken cancellationToken)
    {
        var response = await ReplaceRawAsync(projectId, scheduleId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT {Schedules(projectId)}/{scheduleId}: {response.Content}");
        return ApiClient.Deserialize<RunSchedule>(response);
    }

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid scheduleId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"{Schedules(projectId)}/{scheduleId:D}", Method.Delete)), cancellationToken);

    private static string Schedules(Guid projectId) => $"/api/v1/projects/{projectId:D}/run-schedules";

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
