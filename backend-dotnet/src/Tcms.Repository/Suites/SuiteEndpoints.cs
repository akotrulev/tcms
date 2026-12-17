using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Repository.Suites;

/// <summary>
/// The suite tree and its writes — the Java <c>SuiteController</c>. The caller is the session's subject and the company the
/// session's, never a parameter. Every gate is the service's (<see cref="ProjectScope"/> over <c>IProjectAccess</c>): its 403
/// says "you do not have permission to create suites" and names no key, so the endpoint filter that names it is not used.
/// </summary>
/// <remarks>
/// 404, never 403, for a project the caller cannot see: a 403 would confirm that the id names something real. The refusals of
/// the three writes are mapped once, in <see cref="Refusal"/>, because three copies of one switch are three places a status
/// code can drift apart — and the drift that matters is a create answering 403 where a rename answers 404 for the same
/// unreachable project, which turns the pair into an oracle.
/// </remarks>
public static class SuiteEndpoints
{
    private const string Suites = "/projects/{projectId:guid}/suites";
    private const string IdempotencyKey = "Idempotency-Key";

    public static RouteGroupBuilder MapSuiteEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Suites, TreeAsync);
        api.MapPost(Suites, CreateAsync);
        api.MapGet(Suites + "/{suiteId:guid}", DetailAsync);
        api.MapPatch(Suites + "/{suiteId:guid}", RenameAsync);
        api.MapDelete(Suites + "/{suiteId:guid}", DeleteAsync);
        api.MapPut(Suites + "/{suiteId:guid}/status", SetStatusAsync);
        return api;
    }

    /// <summary><c>[]</c> is a valid answer: the state of every freshly provisioned project, which seeds no folder.</summary>
    internal static async Task<IResult> TreeAsync(Guid projectId, HttpContext http, SuiteService suites, CancellationToken cancellationToken) =>
        await suites.FindTreeAsync(http.User.UserId(), projectId, cancellationToken) is { } tree
            ? Results.Ok(tree)
            : Results.NotFound();

    internal static async Task<IResult> DetailAsync(
        Guid projectId, Guid suiteId, HttpContext http, SuiteService suites, CancellationToken cancellationToken) =>
        await suites.FindOneAsync(http.User.UserId(), projectId, suiteId, cancellationToken) is { } suite
            ? Results.Ok(suite)
            : Results.NotFound();

    /// <summary>
    /// <c>Idempotency-Key</c> identifies one <em>intent</em>, not one attempt: a replay answers 200 with the suite that intent
    /// made, and no <c>Location</c>, since a client that followed one would read it as having made something.
    /// </summary>
    internal static async Task<IResult> CreateAsync(
        Guid projectId, SuiteBody body, HttpContext http, SuiteWriteService writes, CancellationToken cancellationToken) =>
        await writes.CreateAsync(http.User.UserId(), projectId, body, TrimToNull(http.Request.Headers[IdempotencyKey]), cancellationToken) switch
        {
            SuiteWrite.Created created => Results.Created($"/api/v1/projects/{projectId:D}/suites/{created.View.Id:D}", created.View),
            SuiteWrite.Replayed replayed => Results.Ok(replayed.View),
            var refused => Refusal(refused, "create suites in this project"),
        };

    /// <summary>
    /// <c>If-Match</c> carries the <c>lockVersion</c> the client read; a missing header is last-write-wins, which is right for
    /// an importer with no prior read. A header that is not a version is a 400, not a 409, which would send the client into a
    /// reload-and-retry loop that cannot succeed.
    /// </summary>
    internal static async Task<IResult> RenameAsync(
        Guid projectId, Guid suiteId, SuiteBody body, HttpContext http, SuiteWriteService writes, CancellationToken cancellationToken)
    {
        if (!TryParseIfMatch(http.Request.Headers.IfMatch.ToString(), out var expected))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["If-Match"] = ["Send the suite's lockVersion as the If-Match header, or omit the header."],
            });
        }

        return await writes.RenameAsync(http.User.UserId(), projectId, suiteId, body, expected, cancellationToken) switch
        {
            SuiteWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "rename suites in this project"),
        };
    }

    /// <summary>403 here is <c>suite:delete</c>, a different key from the other two writes'. 409 when the folder still holds filed cases.</summary>
    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid suiteId, HttpContext http, SuiteWriteService writes, CancellationToken cancellationToken) =>
        await writes.DeleteAsync(http.User.UserId(), projectId, suiteId, cancellationToken) switch
        {
            SuiteWrite.Deleted => Results.NoContent(),
            var refused => Refusal(refused, "delete suites in this project"),
        };

    /// <summary>
    /// <c>PUT</c>, not <c>PATCH</c>: the body names an absolute target state, so a repeated call is the same call. A separate
    /// endpoint from the rename because a status an ordinary edit can set is an approval anyone grants themselves by saving.
    /// </summary>
    internal static async Task<IResult> SetStatusAsync(
        Guid projectId, Guid suiteId, SuiteStatusBody? body, HttpContext http, SuiteStatusService statuses, CancellationToken cancellationToken) =>
        await statuses.SetStatusAsync(http.User.UserId(), projectId, suiteId, body, cancellationToken) switch
        {
            SuiteWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "make this change to suites in this project"),
        };

    /// <summary>
    /// Reads <c>If-Match</c>, tolerating the quoted form. Absent or blank is "no precondition" (true, null); anything that
    /// is not a whole number is false.
    /// </summary>
    internal static bool TryParseIfMatch(string? header, out long? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(header))
        {
            return true;
        }

        var value = header.Trim();
        if (value.Length > 1 && value[0] == '"' && value[^1] == '"')
        {
            value = value[1..^1];
        }

        if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        version = parsed;
        return true;
    }

    /// <summary>The failure half of every suite write. A success reaching it is a call site that routed wrongly, not a fallback.</summary>
    internal static IResult Refusal(SuiteWrite outcome, string action) => outcome switch
    {
        SuiteWrite.NotFound => Results.NotFound(),
        SuiteWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        SuiteWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        SuiteWrite.Stale => ProblemResults.Stale("suite"),
        SuiteWrite.NotEmpty notEmpty => ProblemResults.Conflict("Suite is not empty", DescribeHeld(notEmpty.Cases)),
        // 409 rather than 400: the payload is well-formed and the permission is held; the suite's current state refuses.
        SuiteWrite.Refused refused => ProblemResults.Conflict("Status change refused", refused.Message),
        _ => throw new InvalidOperationException($"A {outcome.Name} suite write was mapped as a problem."),
    };

    /// <summary>The count rather than "not empty": "move or delete them first" is only actionable once the user knows there are four.</summary>
    internal static string DescribeHeld(long cases) =>
        $"This suite still holds {cases}{(cases == 1 ? " case" : " cases")}. Move or delete them first.";

    private static string? TrimToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
