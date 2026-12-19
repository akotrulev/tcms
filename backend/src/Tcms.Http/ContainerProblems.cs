using System.Collections.Frozen;
using Microsoft.AspNetCore.WebUtilities;

namespace Tcms.Http;

/// <summary>
/// The body a failure the <em>framework</em> resolved answers with — an unmapped path, a wrong method,
/// an unreadable body — so it is shaped like one an endpoint refused. The port of the Java
/// <c>ProblemErrorAttributes</c>.
/// </summary>
/// <remarks>
/// The detail is a fixed sentence per status, never an exception's message, which is how a caller ends
/// up holding a parser message naming an internal class. A status this table does not know answers its
/// reason phrase and a terse detail: a new failure mode reads as terse, never as a stack trace.
/// </remarks>
public static class ContainerProblems
{
    private static readonly FrozenDictionary<int, (string Title, string Detail)> Known = new Dictionary<int, (string Title, string Detail)>
    {
        [400] = ("The request could not be read",
            "The body is not valid JSON, or a field holds a value of the wrong type. Check the request "
            + "against the schema in the API contract."),
        [404] = ("No such endpoint",
            "There is no operation at this path. Check the method and the path against the API contract."),
        [405] = ("Method not allowed",
            "That HTTP method is not supported at this path. Check the API contract for the one this "
            + "operation uses."),
        [406] = ("Not acceptable", "This API answers application/json. Adjust the Accept header."),
        [415] = ("Unsupported content type",
            "This operation reads application/json — except the upload endpoints, which read "
            + "multipart/form-data. Set Content-Type accordingly."),
        [500] = ("Something went wrong",
            "The request failed on the server and nothing about it is actionable from here. If it "
            + "repeats, the server log for this timestamp has the detail."),
    }.ToFrozenDictionary();

    public static ProblemResult For(int status)
    {
        if (Known.TryGetValue(status, out var known))
        {
            return ProblemResults.Create(status, known.Title, known.Detail);
        }

        var phrase = ReasonPhrases.GetReasonPhrase(status);
        return ProblemResults.Create(
            status, phrase.Length > 0 ? phrase : "Request failed", "The request was refused.");
    }
}
