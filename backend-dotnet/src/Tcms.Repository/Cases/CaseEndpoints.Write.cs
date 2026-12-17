using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Repository.Suites;

namespace Tcms.Repository.Cases;

public static partial class CaseEndpoints
{
    private const string IdempotencyKey = "Idempotency-Key";

    private static void MapWrites(RouteGroupBuilder api)
    {
        api.MapPost(Cases, CreateAsync);
        api.MapPatch(Cases + "/{caseId:guid}", UpdateAsync);
        api.MapDelete(Cases + "/{caseId:guid}", DeleteAsync);
        api.MapPut(Cases + "/{caseId:guid}/status", SetStatusAsync);
    }

    /// <summary>
    /// <c>Idempotency-Key</c> identifies one <em>intent</em>, not one attempt: a replay answers 200 with the case that intent made and no
    /// <c>Location</c>, since a client that followed one would read it as having made something. No <c>If-Match</c>: a create has no prior
    /// state to be stale against.
    /// </summary>
    internal static async Task<IResult> CreateAsync(
        Guid projectId, JsonElement body, HttpContext http, CaseCreateService creation, CancellationToken cancellationToken)
    {
        if (!TryRead(body, out var request, out _))
        {
            return Unreadable();
        }

        return await creation.CreateAsync(http.User.UserId(), projectId, request, TrimToNull(http.Request.Headers[IdempotencyKey]), cancellationToken) switch
        {
            CaseWrite.Created created => Results.Created($"/api/v1/projects/{projectId:D}/cases/{created.View.Id:D}", created.View),
            CaseWrite.Replayed replayed => Results.Ok(replayed.View),
            var refused => Refusal(refused, "create test cases in this project"),
        };
    }

    /// <summary>
    /// Bound as a node beside the record, so the service can ask what was SENT: a record gives an absent member and an explicit <c>null</c>
    /// the same value, which once made <c>{"title":"x"}</c> a rename that emptied four columns. <c>If-Match</c> carries the
    /// <c>lockVersion</c> the client read; a header that is not a version is a 400, not a 409, which would send the client into a
    /// reload-and-retry loop that cannot succeed.
    /// </summary>
    internal static async Task<IResult> UpdateAsync(
        Guid projectId, Guid caseId, JsonElement body, HttpContext http, CaseUpdateService updates, CancellationToken cancellationToken)
    {
        if (!TryRead(body, out var request, out var patch))
        {
            return Unreadable();
        }

        if (!SuiteEndpoints.TryParseIfMatch(http.Request.Headers.IfMatch.ToString(), out var expected))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["If-Match"] = ["Send the case's lockVersion as the If-Match header, or omit the header."],
            });
        }

        return await updates.UpdateAsync(http.User.UserId(), projectId, caseId, request, patch, expected, cancellationToken) switch
        {
            CaseWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "edit test cases in this project"),
        };
    }

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid caseId, HttpContext http, CaseDeleteService deletion, CancellationToken cancellationToken) =>
        await deletion.DeleteAsync(http.User.UserId(), projectId, caseId, cancellationToken) switch
        {
            CaseWrite.Deleted => Results.NoContent(),
            var refused => Refusal(refused, "delete test cases in this project"),
        };

    /// <summary><c>PUT</c>, not <c>PATCH</c>: the body names an absolute target state, so there is no lost update to protect and no <c>If-Match</c>.</summary>
    internal static async Task<IResult> SetStatusAsync(
        Guid projectId, Guid caseId, CaseStatusBody? body, HttpContext http, CaseStatusService statuses, CancellationToken cancellationToken) =>
        await statuses.SetStatusAsync(http.User.UserId(), projectId, caseId, body, cancellationToken) switch
        {
            CaseWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "make this change to test cases in this project"),
        };

    /// <summary>The failure half of every case write, mapped once so a create and an edit cannot answer one refusal two ways. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(CaseWrite outcome, string action) => outcome switch
    {
        CaseWrite.NotFound => Results.NotFound(),
        CaseWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        CaseWrite.NotTheAuthor => ProblemResults.Forbidden("You can only delete test cases you created. Ask a test lead to delete this one."),
        CaseWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        CaseWrite.Stale => ProblemResults.Stale("case"),
        // 409 rather than 400: the payload is well-formed and the permission is held; the case's state or the review policy refuses.
        CaseWrite.Refused refused => ProblemResults.Conflict("Status change refused", refused.Message),
        _ => throw new InvalidOperationException($"A {outcome.Name} case write was mapped as a problem."),
    };

    private static bool TryRead(JsonElement body, out CaseRequest request, out PatchBody patch)
    {
        patch = new PatchBody(body);
        try
        {
            request = patch.As<CaseRequest>();
            return true;
        }
        catch (MalformedBodyException)
        {
            request = null!;
            return false;
        }
    }

    /// <summary>A 400 in this API's own envelope: a body whose shape is another is one no client parses.</summary>
    private static IResult Unreadable() =>
        ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["body"] = ["The request body could not be read as a test case."],
        });

    private static string? TrimToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
