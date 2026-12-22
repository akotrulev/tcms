using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Cut;

/// <summary>What a refused write must answer, asserted with the body as the evidence.</summary>
public static class AreaRefusal
{
    public static void AssertProblem(RestResponse response, HttpStatusCode status, string type)
    {
        ArgumentNullException.ThrowIfNull(response);
        Assert.That(response.StatusCode, Is.EqualTo(status), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo(type), response.Content);
    }

    /// <summary>A <c>400</c> that files its message under <paramref name="field"/>.</summary>
    public static void AssertInvalid(RestResponse response, string field)
    {
        ArgumentNullException.ThrowIfNull(response);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { field }), response.Content);
    }
}
