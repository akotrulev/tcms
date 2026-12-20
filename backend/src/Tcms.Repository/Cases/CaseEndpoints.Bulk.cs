using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Repository.Bulk;

namespace Tcms.Repository.Cases;

public static partial class CaseEndpoints
{
    private static void MapBulk(RouteGroupBuilder api) => api.MapPost(Cases + "/bulk", BulkAsync);

    /// <summary>
    /// A mass edit over a selection, previewed before it is committed. 200 for both: a preview is not a creation and has nothing to locate, and a
    /// commit's result — which cases changed — is the body and not a resource at a new URL. The refusal is mapped here: a 403 carries the sentence the
    /// service chose for what this caller can do, and never a permission key.
    /// </summary>
    internal static async Task<IResult> BulkAsync(
        Guid projectId, JsonElement body, HttpContext http, CaseBulkService bulk, CancellationToken cancellationToken)
    {
        BulkOperationBody? request;
        try
        {
            request = new PatchBody(body).As<BulkOperationBody>();
        }
        catch (MalformedBodyException)
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["body"] = ["The request body could not be read as a bulk operation."],
            });
        }

        return await bulk.RunAsync(http.User.UserId(), projectId, request, cancellationToken) switch
        {
            BulkOutcome.Done done => Results.Ok(done.Result),
            BulkOutcome.NotFound => Results.NotFound(),
            BulkOutcome.Forbidden forbidden => ProblemResults.Forbidden(forbidden.Detail),
            BulkOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            BulkOutcome.Stale => ProblemResults.Stale("case"),
            _ => throw new InvalidOperationException("Unmapped bulk outcome."),
        };
    }
}
