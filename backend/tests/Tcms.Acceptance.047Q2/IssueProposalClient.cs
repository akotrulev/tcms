using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.CaseMapping;

/// <summary>
/// What plan 047 adds around a proposal and the harness's clients do not send: the <c>issueKey</c> filter, an accept that carries a
/// case, the suggestion material and the adding write of an issue's linked cases.
/// </summary>
public sealed class IssueProposalClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(Guid projectId, string issueKey, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/ai-proposals").AddQueryParameter("issueKey", issueKey)),
            cancellationToken);

    public async Task<AiProposalPageDto> ListAsync(
        Guid projectId, string issueKey, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await ListRawAsync(projectId, issueKey, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET …/ai-proposals?issueKey={issueKey}: {response.Content}");
        return ApiClient.Deserialize<AiProposalPageDto>(response);
    }

    public async Task<IssueProposalDto> GetAsync(
        Guid projectId, Guid proposalId, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await api.AiProposals(token).GetRawAsync(projectId, proposalId, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET …/ai-proposals/{proposalId}: {response.Content}");
        return ApiClient.Deserialize<IssueProposalDto>(response);
    }

    public Task<RestResponse> AcceptRawAsync(Guid projectId, Guid proposalId, CaseBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/ai-proposals/{proposalId:D}/accept", Method.Post)
                .AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<TestCase> AcceptAsync(
        Guid projectId, Guid proposalId, CaseBody body, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await AcceptRawAsync(projectId, proposalId, body, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST …/ai-proposals/{proposalId}/accept: {response.Content}");
        return ApiClient.Deserialize<TestCase>(response);
    }

    public Task<RestResponse> MaterialRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/case-suggestions/material")), cancellationToken);

    public async Task<CaseSuggestionMaterial> MaterialAsync(string key, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await MaterialRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/issues/{key}/case-suggestions/material: {response.Content}");
        return ApiClient.Deserialize<CaseSuggestionMaterial>(response);
    }

    public Task<RestResponse> LinkedCasesRawAsync(string key, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/issues/{key}/test-cases")), cancellationToken);

    public async Task<IReadOnlyList<IssueTestCase>> LinkedCasesAsync(
        string key, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await LinkedCasesRawAsync(key, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"GET /api/v1/issues/{key}/test-cases: {response.Content}");
        return ApiClient.Deserialize<List<IssueTestCase>>(response);
    }

    public Task<RestResponse> AddLinkedCasesRawAsync(string key, IReadOnlyList<Guid> caseIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caseIds);
        var body = new CaseBody().With("caseIds", caseIds.Select(id => id.ToString("D")).ToArray());
        return api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/issues/{key}/test-cases", Method.Post).AddStringBody(body.ToJson(), ContentType.Json)),
            cancellationToken);
    }

    public async Task<IReadOnlyList<IssueTestCase>> AddLinkedCasesAsync(
        string key, IReadOnlyList<Guid> caseIds, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await AddLinkedCasesRawAsync(key, caseIds, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"POST /api/v1/issues/{key}/test-cases: {response.Content}");
        return ApiClient.Deserialize<List<IssueTestCase>>(response);
    }

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
