using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>Timesheet periods, their entries and their approval (plan 032 Q1), as the bearer of <paramref name="token"/>.</summary>
public sealed class TimesheetClient(ApiClient api, string token)
{
    public Task<RestResponse> CurrentRawAsync(DateOnly on, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest("/api/v1/timesheets/periods/current").AddQueryParameter("on", CalendarDay.Iso(on)), cancellationToken);

    public async Task<TimesheetPeriod> CurrentAsync(DateOnly on, CancellationToken cancellationToken) =>
        Read<TimesheetPeriod>(await CurrentRawAsync(on, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> GetRawAsync(Guid periodId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/timesheets/periods/{periodId:D}"), cancellationToken);

    public async Task<TimesheetPeriod> GetAsync(Guid periodId, CancellationToken cancellationToken) =>
        Read<TimesheetPeriod>(await GetRawAsync(periodId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> LogRawAsync(TimeEntryInput entry, CancellationToken cancellationToken) =>
        SendAsync(Json("/api/v1/timesheets/entries", Method.Post, entry), cancellationToken);

    public async Task<TimeEntry> LogAsync(TimeEntryInput entry, CancellationToken cancellationToken) =>
        Read<TimeEntry>(await LogRawAsync(entry, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> AmendRawAsync(Guid entryId, TimeEntryInput entry, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/timesheets/entries/{entryId:D}", Method.Patch, entry), cancellationToken);

    public async Task<TimeEntry> AmendAsync(Guid entryId, TimeEntryInput entry, CancellationToken cancellationToken) =>
        Read<TimeEntry>(await AmendRawAsync(entryId, entry, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> ListRawAsync(int? limit, CancellationToken cancellationToken)
    {
        var request = new RestRequest("/api/v1/timesheets/periods");
        return SendAsync(limit is { } wanted ? request.AddQueryParameter("limit", wanted) : request, cancellationToken);
    }

    public async Task<List<TimesheetPeriod>> ListAsync(int? limit, CancellationToken cancellationToken) =>
        Read<List<TimesheetPeriod>>(await ListRawAsync(limit, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DeleteEntryRawAsync(Guid entryId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/timesheets/entries/{entryId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> QueueRawAsync(DateOnly on, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest("/api/v1/timesheets/approvals").AddQueryParameter("on", CalendarDay.Iso(on)), cancellationToken);

    public async Task<List<TimesheetQueueEntry>> QueueAsync(DateOnly on, CancellationToken cancellationToken) =>
        Read<List<TimesheetQueueEntry>>(await QueueRawAsync(on, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> SubmitRawAsync(Guid periodId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/timesheets/periods/{periodId:D}/submit", Method.Post), cancellationToken);

    public async Task<TimesheetPeriod> SubmitAsync(Guid periodId, CancellationToken cancellationToken) =>
        Read<TimesheetPeriod>(await SubmitRawAsync(periodId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DecideRawAsync(Guid periodId, TimesheetDecisionInput decision, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/timesheets/periods/{periodId:D}/decision", Method.Post, decision), cancellationToken);

    public async Task<TimesheetPeriod> DecideAsync(Guid periodId, TimesheetDecisionInput decision, CancellationToken cancellationToken) =>
        Read<TimesheetPeriod>(await DecideRawAsync(periodId, decision, cancellationToken), HttpStatusCode.OK);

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
