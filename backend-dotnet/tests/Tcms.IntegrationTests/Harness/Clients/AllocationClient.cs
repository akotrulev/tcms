using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>A project's staffing and its allocations (plan 032 Q1), as the bearer of <paramref name="token"/>.</summary>
public sealed class AllocationClient(ApiClient api, string token)
{
    public Task<RestResponse> StaffingRawAsync(Guid projectId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/staffing").AddQueryParameter("from", CalendarDay.Iso(from)).AddQueryParameter("to", CalendarDay.Iso(to)), cancellationToken);

    public async Task<ProjectStaffingView> StaffingAsync(Guid projectId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Read<ProjectStaffingView>(await StaffingRawAsync(projectId, from, to, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> CreateRawAsync(Guid projectId, AllocationInput allocation, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/projects/{projectId:D}/allocations", Method.Post, allocation), cancellationToken);

    public async Task<Allocation> CreateAsync(Guid projectId, AllocationInput allocation, CancellationToken cancellationToken) =>
        Read<Allocation>(await CreateRawAsync(projectId, allocation, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> PatchRawAsync(Guid projectId, Guid allocationId, CaseBody patch, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/allocations/{allocationId:D}", Method.Patch).AddStringBody(patch.ToJson(), ContentType.Json), cancellationToken);

    public async Task<Allocation> PatchAsync(Guid projectId, Guid allocationId, CaseBody patch, CancellationToken cancellationToken) =>
        Read<Allocation>(await PatchRawAsync(projectId, allocationId, patch, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DeleteRawAsync(Guid projectId, Guid allocationId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/allocations/{allocationId:D}", Method.Delete), cancellationToken);

    /// <summary>Any call under one project with its body as typed, for what the generated types cannot send (plan 032 B4).</summary>
    public Task<RestResponse> SendRawAsync(
        Method method, Guid projectId, string path, string? json, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/projects/{projectId:D}{path}", method);
        return SendAsync(json is null ? request : request.AddStringBody(json, ContentType.Json), cancellationToken);
    }

    private Task<RestResponse> SendAsync(RestRequest request, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request, cancellationToken);

    private static RestRequest Json<T>(string path, Method method, T body) =>
        new RestRequest(path, method).AddStringBody(JsonSerializer.Serialize(body, TcmsJson.Options), ContentType.Json);

    private static T Read<T>(RestResponse response, HttpStatusCode expected)
    {
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"{response.Request.Method} {response.Request.Resource}: {response.Content}");
        return ApiClient.Deserialize<T>(response);
    }
}
