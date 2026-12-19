using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>People, skills, absences and capacity (plan 032 Q1), as the bearer of <paramref name="token"/>.</summary>
public sealed class StaffingClient(ApiClient api, string token)
{
    /// <summary>The directory over the window, narrowed to everybody holding all of <paramref name="skillIds"/> and free from <paramref name="freeFrom"/>.</summary>
    public Task<RestResponse> PeopleRawAsync(
        DateOnly from, DateOnly to, IReadOnlyList<Guid> skillIds, DateOnly? freeFrom, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(skillIds);
        var request = Windowed("/api/v1/staffing/people", from, to);
        foreach (var skillId in skillIds)
        {
            request.AddQueryParameter("skill", skillId.ToString("D"));
        }

        return SendAsync(
            freeFrom is { } free ? request.AddQueryParameter("freeFrom", CalendarDay.Iso(free)) : request, cancellationToken);
    }

    public async Task<List<PersonCapacity>> PeopleAsync(
        DateOnly from, DateOnly to, IReadOnlyList<Guid> skillIds, DateOnly? freeFrom, CancellationToken cancellationToken) =>
        Read<List<PersonCapacity>>(await PeopleRawAsync(from, to, skillIds, freeFrom, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> PersonRawAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        SendAsync(Windowed($"/api/v1/staffing/people/{userId:D}", from, to), cancellationToken);

    public async Task<PersonCapacity> PersonAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Read<PersonCapacity>(await PersonRawAsync(userId, from, to, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> PutSkillsRawAsync(Guid userId, PersonSkillsInput skills, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/staffing/people/{userId:D}/skills", Method.Put, skills), cancellationToken);

    public async Task<List<Skill>> PutSkillsAsync(Guid userId, PersonSkillsInput skills, CancellationToken cancellationToken) =>
        Read<List<Skill>>(await PutSkillsRawAsync(userId, skills, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> CreateSkillRawAsync(SkillInput skill, CancellationToken cancellationToken) =>
        SendAsync(Json("/api/v1/staffing/skills", Method.Post, skill), cancellationToken);

    public async Task<Skill> CreateSkillAsync(SkillInput skill, CancellationToken cancellationToken) =>
        Read<Skill>(await CreateSkillRawAsync(skill, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> CreateAbsenceRawAsync(Guid userId, AbsenceInput absence, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/staffing/people/{userId:D}/absences", Method.Post, absence), cancellationToken);

    public async Task<Absence> CreateAbsenceAsync(Guid userId, AbsenceInput absence, CancellationToken cancellationToken) =>
        Read<Absence>(await CreateAbsenceRawAsync(userId, absence, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> CapacityRawAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        SendAsync(Windowed("/api/v1/staffing/capacity", from, to), cancellationToken);

    public async Task<StaffingCapacityView> CapacityAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Read<StaffingCapacityView>(await CapacityRawAsync(from, to, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> MyCapacityRawAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        SendAsync(Windowed("/api/v1/staffing/capacity/me", from, to), cancellationToken);

    public async Task<SelfCapacity> MyCapacityAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        Read<SelfCapacity>(await MyCapacityRawAsync(from, to, cancellationToken), HttpStatusCode.OK);

    /// <summary>Any <c>/staffing</c> call with its body as typed, for what the generated types cannot send (plan 032 B4).</summary>
    public Task<RestResponse> SendRawAsync(Method method, string path, string? json, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1/staffing{path}", method);
        return SendAsync(json is null ? request : request.AddStringBody(json, ContentType.Json), cancellationToken);
    }

    private static RestRequest Windowed(string path, DateOnly from, DateOnly to) =>
        new RestRequest(path).AddQueryParameter("from", CalendarDay.Iso(from)).AddQueryParameter("to", CalendarDay.Iso(to));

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
