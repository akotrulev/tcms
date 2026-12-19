using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Suites;

namespace Tcms.Repository.Conditions;

/// <summary>
/// <c>/projects/{projectId}/conditions</c> — the reusable pre/post condition library, read and written (the Java <c>ConditionController</c>). The
/// caller is the session's subject and the company the session's, never a parameter. A project the caller cannot see answers a bodiless 404, never a
/// 403 (§6t): a 403 would confirm the id names something real. The gate is the service's and its 403 names no key.
/// </summary>
public static class ConditionEndpoints
{
    private const string Conditions = "/projects/{projectId:guid}/conditions";

    public static RouteGroupBuilder MapConditionEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Conditions, LibraryAsync);
        api.MapPost(Conditions, CreateAsync);
        api.MapPut(Conditions + "/{conditionId:guid}", UpdateAsync);
        return api;
    }

    /// <summary>
    /// <c>type</c> is read as the enum, so a value outside <c>PRE|POST|BOTH</c> is a 400 and not a silently ignored filter: a dropped filter
    /// offers postconditions in a precondition picker, and every one of them looks like a plausible answer.
    /// </summary>
    internal static async Task<IResult> LibraryAsync(
        Guid projectId, string? q, string? type, HttpContext http, ConditionService conditions, CancellationToken cancellationToken)
    {
        ConditionType? role = null;
        if (!string.IsNullOrEmpty(type))
        {
            role = ConditionEdit.ParseType(type);
            if (role is null)
            {
                return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["type"] = ["Choose PRE, POST or BOTH."],
                });
            }
        }

        return await conditions.FindLibraryAsync(http.User.UserId(), projectId, new ConditionQuery(q, role), cancellationToken) is { } library
            ? Results.Ok(library)
            : Results.NotFound();
    }

    internal static async Task<IResult> CreateAsync(
        Guid projectId, ConditionBody? body, HttpContext http, ConditionService conditions, CancellationToken cancellationToken) =>
        Rendered(await conditions.CreateAsync(http.User.UserId(), projectId, body ?? new ConditionBody(null, null, null), cancellationToken), projectId);

    /// <summary>
    /// <c>If-Match</c> is parsed rather than skipped when malformed: a header that is not a version is a 400, and its absence is the
    /// documented last-write-wins path.
    /// </summary>
    internal static async Task<IResult> UpdateAsync(
        Guid projectId, Guid conditionId, ConditionBody? body, HttpContext http, ConditionService conditions, CancellationToken cancellationToken)
    {
        if (!SuiteEndpoints.TryParseIfMatch(http.Request.Headers.IfMatch.ToString(), out var expected))
        {
            return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["If-Match"] = ["Send the condition's lockVersion as the If-Match header, or omit the header."],
            });
        }

        return Rendered(
            await conditions.UpdateAsync(http.User.UserId(), projectId, conditionId, expected, body ?? new ConditionBody(null, null, null), cancellationToken),
            projectId);
    }

    /// <summary>
    /// One mapping for both writers: they answer the same six outcomes and differ only in which success arm they can reach. The 409 is a lost
    /// update, so "reload and reapply" is exactly the advice.
    /// </summary>
    internal static IResult Rendered(ConditionWrite outcome, Guid projectId) => outcome switch
    {
        // The list and not /{conditionId}: that path serves PUT and no GET, and a Location a client follows must answer.
        ConditionWrite.Created created => Results.Created($"/api/v1/projects/{projectId:D}/conditions?created={created.View.Id:D}", created.View),
        ConditionWrite.Updated updated => Results.Ok(updated.View),
        ConditionWrite.NotFound => Results.NotFound(),
        ConditionWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to maintain the condition library in this project."),
        ConditionWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        ConditionWrite.Stale => ProblemResults.Stale("condition"),
        _ => throw new InvalidOperationException("Unmapped condition write."),
    };
}
