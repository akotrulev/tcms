using System.Net;
using System.Text.Json;
using RestSharp;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>Clients, their contacts, a project's client and a client's billing (plan 032 Q1), as the bearer of <paramref name="token"/>.</summary>
public sealed class CrmClient(ApiClient api, string token)
{
    public Task<RestResponse> ListRawAsync(CancellationToken cancellationToken) =>
        SendAsync(new RestRequest("/api/v1/clients"), cancellationToken);

    public async Task<List<Client>> ListAsync(CancellationToken cancellationToken) =>
        Read<List<Client>>(await ListRawAsync(cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> GetRawAsync(Guid clientId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/clients/{clientId:D}"), cancellationToken);

    public async Task<ClientDetail> GetAsync(Guid clientId, CancellationToken cancellationToken) =>
        Read<ClientDetail>(await GetRawAsync(clientId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> CreateRawAsync(ClientInput client, CancellationToken cancellationToken) =>
        SendAsync(Json("/api/v1/clients", Method.Post, client), cancellationToken);

    public async Task<Client> CreateAsync(ClientInput client, CancellationToken cancellationToken) =>
        Read<Client>(await CreateRawAsync(client, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> UpdateRawAsync(Guid clientId, ClientInput client, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/clients/{clientId:D}", Method.Put, client), cancellationToken);

    public async Task<Client> UpdateAsync(Guid clientId, ClientInput client, CancellationToken cancellationToken) =>
        Read<Client>(await UpdateRawAsync(clientId, client, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> DeleteRawAsync(Guid clientId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/clients/{clientId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> AddContactRawAsync(Guid clientId, ClientContactInput contact, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/clients/{clientId:D}/contacts", Method.Post, contact), cancellationToken);

    public async Task<ClientContact> AddContactAsync(Guid clientId, ClientContactInput contact, CancellationToken cancellationToken) =>
        Read<ClientContact>(await AddContactRawAsync(clientId, contact, cancellationToken), HttpStatusCode.Created);

    public Task<RestResponse> UpdateContactRawAsync(Guid clientId, Guid contactId, ClientContactInput contact, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/clients/{clientId:D}/contacts/{contactId:D}", Method.Put, contact), cancellationToken);

    public Task<RestResponse> DeleteContactRawAsync(Guid clientId, Guid contactId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/clients/{clientId:D}/contacts/{contactId:D}", Method.Delete), cancellationToken);

    public Task<RestResponse> AttachRawAsync(Guid projectId, ProjectClientInput client, CancellationToken cancellationToken) =>
        SendAsync(Json($"/api/v1/projects/{projectId:D}/client", Method.Put, client), cancellationToken);

    public async Task<Tcms.Http.Contract.Project> AttachAsync(Guid projectId, ProjectClientInput client, CancellationToken cancellationToken) =>
        Read<Tcms.Http.Contract.Project>(await AttachRawAsync(projectId, client, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> OptionsRawAsync(Guid projectId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/projects/{projectId:D}/settings/client-options"), cancellationToken);

    public async Task<List<ClientRef>> OptionsAsync(Guid projectId, CancellationToken cancellationToken) =>
        Read<List<ClientRef>>(await OptionsRawAsync(projectId, cancellationToken), HttpStatusCode.OK);

    public Task<RestResponse> BillingRawAsync(Guid clientId, CancellationToken cancellationToken) =>
        SendAsync(new RestRequest($"/api/v1/clients/{clientId:D}/billing"), cancellationToken);

    public async Task<ClientBillingSummary> BillingAsync(Guid clientId, CancellationToken cancellationToken) =>
        Read<ClientBillingSummary>(await BillingRawAsync(clientId, cancellationToken), HttpStatusCode.OK);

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
