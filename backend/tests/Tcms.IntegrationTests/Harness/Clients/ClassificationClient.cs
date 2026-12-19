using System.Net;
using RestSharp;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// <c>/api/v1/projects/{projectId}/classification</c>: a project's dimensions with their live values, and the value
/// writes, as the bearer of <paramref name="token"/> (plan 026 Q5).
/// </summary>
public sealed class ClassificationClient(ApiClient api, string token)
{
    public Task<RestResponse> DimensionsRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/classification")), cancellationToken);

    /// <summary>The project's dimensions, in the order served.</summary>
    public async Task<IReadOnlyList<ClassificationDimension>> DimensionsAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var response = await DimensionsRawAsync(projectId, cancellationToken);
        Assert.That(
            response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"GET /api/v1/projects/{projectId}/classification: {response.Content}");
        return ApiClient.Deserialize<List<ClassificationDimension>>(response);
    }

    /// <summary>The dimension keyed <paramref name="key"/>; fails the test when the project serves none.</summary>
    public async Task<ClassificationDimension> DimensionAsync(Guid projectId, string key, CancellationToken cancellationToken)
    {
        var dimensions = await DimensionsAsync(projectId, cancellationToken);
        return dimensions.SingleOrDefault(dimension => dimension.Key == key)
            ?? throw new AssertionException(
                $"no dimension keyed '{key}' on {projectId}; served {string.Join(", ", dimensions.Select(dimension => dimension.Key))}");
    }

    public Task<RestResponse> CreateValueRawAsync(Guid projectId, ClassificationValueInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/classification/values", Method.Post).AddJsonBody(input)),
            cancellationToken);

    public async Task<ClassificationValue> CreateValueAsync(
        Guid projectId, ClassificationValueInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var response = await CreateValueRawAsync(projectId, input, cancellationToken);
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"POST /api/v1/projects/{projectId}/classification/values '{input.Name}': {response.Content}");
        return ApiClient.Deserialize<ClassificationValue>(response);
    }

    public Task<RestResponse> UpdateValueRawAsync(
        Guid projectId, Guid valueId, ClassificationValueInput input, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/classification/values/{valueId:D}", Method.Put).AddJsonBody(input)),
            cancellationToken);

    public async Task<ClassificationValue> UpdateValueAsync(
        Guid projectId, Guid valueId, ClassificationValueInput input, HttpStatusCode expected, CancellationToken cancellationToken)
    {
        var response = await UpdateValueRawAsync(projectId, valueId, input, cancellationToken);
        Assert.That(
            response.StatusCode,
            Is.EqualTo(expected),
            $"PUT /api/v1/projects/{projectId}/classification/values/{valueId}: {response.Content}");
        return ApiClient.Deserialize<ClassificationValue>(response);
    }

    public Task<RestResponse> RetireValueRawAsync(Guid projectId, Guid valueId, CancellationToken cancellationToken) =>
        api.ExecuteAsync(
            Authorized(new RestRequest($"/api/v1/projects/{projectId:D}/classification/values/{valueId:D}", Method.Delete)),
            cancellationToken);

    private RestRequest Authorized(RestRequest request) =>
        token.Length > 0 ? request.AddHeader("Authorization", $"Bearer {token}") : request;
}
