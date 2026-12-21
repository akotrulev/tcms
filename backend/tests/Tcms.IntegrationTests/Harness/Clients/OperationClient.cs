using System.Text.RegularExpressions;
using RestSharp;
using Tcms.Server;

namespace Tcms.IntegrationTests.Harness.Clients;

/// <summary>
/// Any method on any path, raw — for the tests whose subject is the container rather than a resource: a sweep of
/// every contract operation, a wrong method, an unmapped path. Sends <paramref name="token"/> as the bearer when
/// there is one (<c>string.Empty</c> is anonymous).
/// </summary>
public sealed class OperationClient(ApiClient api, string token)
{
    public Task<RestResponse> SendRawAsync(Method method, string path, CancellationToken cancellationToken)
    {
        var request = new RestRequest(path, method).AddHeader("Accept", "application/json");
        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    /// <summary><see cref="SendRawAsync"/> with <paramref name="json"/> as the body of a <c>PUT</c> or a <c>POST</c>.</summary>
    public Task<RestResponse> SendJsonRawAsync(Method method, string path, string json, CancellationToken cancellationToken)
    {
        var request = new RestRequest(path, method).AddHeader("Accept", "application/json");
        if (method is Method.Put or Method.Post)
        {
            request.AddStringBody(json, ContentType.Json);
        }

        if (token.Length > 0)
        {
            request.AddHeader("Authorization", $"Bearer {token}");
        }

        return api.ExecuteAsync(request, cancellationToken);
    }

    /// <summary>
    /// Asks every one of <paramref name="operations"/> under <c>/api/v1</c>, each path variable replaced by
    /// <c>x</c> — the value never reaches a handler when the refusal comes first — and returns every answer.
    /// </summary>
    public async Task<IReadOnlyList<OperationAnswer>> SweepAsync(
        IEnumerable<ContractOperation> operations, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operations);
        var answers = new List<OperationAnswer>();
        foreach (var operation in operations)
        {
            var path = "/api/v1" + Regex.Replace(operation.Path, "\\{[^}]+}", "x");
            var response = await SendRawAsync(Enum.Parse<Method>(operation.Method, ignoreCase: true), path, cancellationToken);
            answers.Add(new OperationAnswer(operation, response.StatusCode, response.Content ?? string.Empty));
        }

        return answers;
    }
}
