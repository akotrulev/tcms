using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Work;

/// <summary>
/// <c>PUT /board/annotations/{sourceType}/{sourceId}</c> — the Java <c>AnnotationController</c>. A source id that is not a
/// UUID names nothing: 404, as an unknown one would.
/// </summary>
public static class AnnotationEndpoints
{
    public static RouteGroupBuilder MapAnnotationEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut("/board/annotations/{sourceType}/{sourceId}", PutAsync);
        return api;
    }

    /// <summary>The body is read twice: as the record, and as a node that says which members were sent.</summary>
    internal static async Task<IResult> PutAsync(
        string sourceType, string sourceId, JsonElement body, HttpContext http, AnnotationService annotations,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParseExact(sourceId, "D", out var id))
        {
            return Results.NotFound();
        }

        var patch = new PatchBody(body);
        AnnotationBody request;
        try
        {
            request = patch.As<AnnotationBody>();
        }
        catch (MalformedBodyException)
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["body"] = ["The request body could not be read as an annotation."],
            });
        }

        return Results.Ok(await annotations.PutAsync(http.User.UserId(), sourceType, id, request, patch.Has, cancellationToken));
    }
}
