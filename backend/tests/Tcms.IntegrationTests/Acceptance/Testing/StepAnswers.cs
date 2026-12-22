using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>What a request was answered, as one comparable line, so a whole table of refusals is asserted at once.</summary>
public static class StepAnswers
{
    /// <summary>The status, with the problem's <c>type</c> after it on a <c>403</c>, a <c>409</c> and a <c>422</c>: <c>422 release-frozen</c>.</summary>
    public static string Of(RestResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var status = (int)response.StatusCode;
        return response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity
            ? $"{status} {ApiClient.Deserialize<Problem>(response).Type}"
            : $"{status}";
    }

    public static string Detail(RestResponse response) => ApiClient.Deserialize<Problem>(response).Detail ?? string.Empty;
}
