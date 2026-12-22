using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Workflow;

namespace Tcms.Tracker.Issues;

/// <summary>
/// <c>/issues</c> — the Java <c>IssueController</c>. An issue is addressed by its key; the gate is applied to the project the row
/// names, and an issue in an unreachable project answers like a key that names nothing.
/// </summary>
public static class IssueEndpoints
{
    private const string Issues = "/issues";
    private const string Issue = Issues + "/{key}";
    private const string Release = Issue + "/release";

    public static RouteGroupBuilder MapIssueEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Issues, ListAsync);
        api.MapPost(Issues, CreateAsync);
        api.MapGet(Issue, GetAsync);
        api.MapPatch(Issue, UpdateAsync);
        api.MapDelete(Issue, DeleteAsync);
        api.MapPost(Release + "/include", IncludeAsync);
        api.MapPost(Release + "/exclude", ExcludeAsync);
        api.MapPost(Issue + "/block", BlockAsync);
        api.MapPost(Issue + "/unblock", UnblockAsync);
        return api;
    }

    /// <summary>404 means the project is not reachable; a reachable project with nothing in it is <c>[]</c>.</summary>
    internal static async Task<IResult> ListAsync(
        [AsParameters] IssueListParameters query, HttpContext http, IssueService issues, CancellationToken cancellationToken)
    {
        var level = LevelNamed(query.Level);
        if (level is null && query.Level is not null)
        {
            return ProblemResults.BadRequest(UnknownLevel(query.Level));
        }

        var filter = new IssueFilter(
            level, query.EpicKey, query.ParentKey, query.StatusId ?? [], query.AssigneeId ?? [], query.Unparented ?? false,
            query.AgentEligible, query.Sort, query.ReleaseId, query.Blocked);
        return await issues.ListAsync(http.User.UserId(), query.ProjectId, filter, cancellationToken) is { } rows
            ? Results.Ok(rows)
            : Results.NotFound();
    }

    /// <summary>The level a query names, in any case; null for none and for an unknown one.</summary>
    internal static IssueLevel? LevelNamed(string? level) => level?.Trim().ToUpperInvariant() switch
    {
        "EPIC" => IssueLevel.EPIC,
        "STORY" => IssueLevel.STORY,
        "TASK" => IssueLevel.TASK,
        _ => null,
    };

    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> UnknownLevel(string level) =>
        FieldErrors.One("level", $"'{level}' is not a level. Valid values: EPIC, STORY, TASK.");

    internal static async Task<IResult> GetAsync(
        string key, HttpContext http, IssueService issues, CancellationToken cancellationToken) =>
        await issues.FindAsync(http.User.UserId(), key, cancellationToken) is { } issue ? Results.Ok(issue) : Results.NotFound();

    /// <summary>A replayed <c>Idempotency-Key</c> answers 200 with the issue it made, and no <c>Location</c>: nothing was created.</summary>
    internal static async Task<IResult> CreateAsync(
        IssueBody body, HttpContext http, IssueWriteService writes, CancellationToken cancellationToken)
    {
        var key = http.Request.Headers["Idempotency-Key"].ToString();
        return await writes.CreateAsync(http.User.UserId(), body, key.Length == 0 ? null : key, cancellationToken) switch
        {
            IssueWrite.Created created => Results.Created($"/api/v1/issues/{created.View.Key}", created.View),
            IssueWrite.Replayed replayed => Results.Ok(replayed.View),
            var refused => Refusal(refused, "create issues in this project"),
        };
    }

    /// <summary>The body is read twice: as the record, and as a node that says which members were sent.</summary>
    internal static async Task<IResult> UpdateAsync(
        string key, JsonElement body, HttpContext http, IssueWriteService writes, CancellationToken cancellationToken)
    {
        var patch = new PatchBody(body);
        IssueUpdateBody request;
        try
        {
            request = patch.As<IssueUpdateBody>();
        }
        catch (MalformedBodyException)
        {
            return ProblemResults.BadRequest(FieldErrors.One("body", "The request body could not be read as an issue."));
        }

        return await writes.UpdateAsync(http.User.UserId(), key, request, patch, cancellationToken) switch
        {
            IssueWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "edit issues in this project"),
        };
    }

    internal static async Task<IResult> IncludeAsync(
        string key, HttpContext http, IssueWriteService writes, CancellationToken cancellationToken) =>
        await writes.IncludeAsync(http.User.UserId(), key, cancellationToken) switch
        {
            IssueWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "move issues into a release in this project"),
        };

    internal static async Task<IResult> ExcludeAsync(
        string key, HttpContext http, IssueWriteService writes, CancellationToken cancellationToken) =>
        await writes.ExcludeAsync(http.User.UserId(), key, cancellationToken) switch
        {
            IssueWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "move issues out of a release in this project"),
        };

    /// <summary>The body is the contract's own record: a reason left out arrives null and is named in a field error.</summary>
    internal static async Task<IResult> BlockAsync(
        string key, BlockInput? body, HttpContext http, IssueBlockService blocks, CancellationToken cancellationToken) =>
        await blocks.BlockAsync(http.User.UserId(), key, body?.Reason, cancellationToken) switch
        {
            IssueWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "block issues in this project"),
        };

    internal static async Task<IResult> UnblockAsync(
        string key, HttpContext http, IssueBlockService blocks, CancellationToken cancellationToken) =>
        await blocks.UnblockAsync(http.User.UserId(), key, cancellationToken) switch
        {
            IssueWrite.Updated updated => Results.Ok(updated.View),
            var refused => Refusal(refused, "unblock issues in this project"),
        };

    internal static async Task<IResult> DeleteAsync(
        string key, HttpContext http, IssueWriteService writes, CancellationToken cancellationToken) =>
        await writes.DeleteAsync(http.User.UserId(), key, cancellationToken) switch
        {
            IssueWrite.Deleted => Results.NoContent(),
            var refused => Refusal(refused, "delete issues in this project"),
        };

    /// <summary>The failure half of every issue write. A success reaching it is a call site that routed wrongly.</summary>
    internal static IResult Refusal(IssueWrite outcome, string action) => outcome switch
    {
        IssueWrite.NotFound => Results.NotFound(),
        IssueWrite.Forbidden => ProblemResults.Forbidden($"You do not have permission to {action}."),
        IssueWrite.PersonRequired => ProblemResults.PersonRequired(),
        IssueWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        IssueWrite.Stale => ProblemResults.Stale("issue"),
        IssueWrite.Refused { Type: IssueReleaseRules.ReleaseFrozen } frozen => ProblemResults.ReleaseFrozen(frozen.Detail),
        IssueWrite.Refused { Type: IssueBlockService.IssueDoneType } done => ProblemResults.IssueDone(done.Detail),
        IssueWrite.Refused { Type: IssueWriteService.StatusNotAllowedType } refused => ProblemResults.StatusNotAllowed(refused.Detail),
        IssueWrite.Refused refused => ProblemResults.PlacementRefused(refused.Type, refused.Detail),
        IssueWrite.NotMoved moved => TransitionEndpoints.Answer(moved.Refusal),
        IssueWrite.HasChildren children => ProblemResults.Conflict(
            "This issue has children",
            $"It holds {children.Count} other {(children.Count == 1 ? "issue" : "issues")}. Move or delete them first — deleting "
            + "this one would either take them with it or leave them without a parent, and neither is what anybody asked for."),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} was mapped as a problem."),
    };
}
