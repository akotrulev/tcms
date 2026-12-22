using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// <c>PUT /company/modules</c>, and any module operation with its body as written, as the bearer of
/// <paramref name="token"/> (<c>string.Empty</c> for anonymous).
/// </summary>
public sealed class ModulesClient(ApiClient api, string token)
{
    public Task<RestResponse> SetRawAsync(CompanyModules modules, CancellationToken cancellationToken) =>
        SendRawAsync(Method.Put, "/company/modules", JsonSerializer.Serialize(modules, TcmsJson.Options), cancellationToken);

    public async Task<CompanyModules> SetAsync(CompanyModules modules, CancellationToken cancellationToken)
    {
        var response = await SetRawAsync(modules, cancellationToken);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"PUT /api/v1/company/modules {modules}: {response.Content}");
        return ApiClient.Deserialize<CompanyModules>(response);
    }

    /// <summary><paramref name="path"/> is under <c>/api/v1</c> and may carry its query string.</summary>
    public Task<RestResponse> SendRawAsync(Method method, string path, string? json, CancellationToken cancellationToken)
    {
        var request = new RestRequest($"/api/v1{path}", method);
        if (json is not null)
        {
            request.AddStringBody(json, ContentType.Json);
        }

        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }
}
