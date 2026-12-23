using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Refinement;

/// <summary><c>/issues/{key}/refinement</c> (plan 048): the read, the material, filing, accepting and rejecting.</summary>
public static class RefinementEndpoints
{
    private const string OfIssue = "/issues/{key}/refinement";
    private const string MayNotWrite = "You do not have permission to propose or decide on this project's issues.";

    public static RouteGroupBuilder MapRefinementEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(OfIssue, ReadAsync);
        api.MapPost(OfIssue, ProposeAsync);
        api.MapPost(OfIssue + "/accept", AcceptAsync);
        api.MapPost(OfIssue + "/reject", RejectAsync);
        api.MapGet(OfIssue + "/material", MaterialAsync);
        return api;
    }

    internal static async Task<IResult> ReadAsync(
        string key, HttpContext http, RefinementService refinements, CancellationToken cancellationToken) =>
        Answer(await refinements.ReadAsync(http.User.UserId(), key, cancellationToken));

    internal static async Task<IResult> ProposeAsync(
        string key,
        RefinementInput? body,
        HttpContext http,
        RefinementService refinements,
        CancellationToken cancellationToken) =>
        Answer(await refinements.ProposeAsync(http.User.UserId(), key, body, cancellationToken));

    /// <summary>The body is read by hand: an item's <c>stackId</c> left out and sent as null say different things.</summary>
    internal static async Task<IResult> AcceptAsync(
        string key,
        JsonElement body,
        HttpContext http,
        RefinementAcceptService accepting,
        CancellationToken cancellationToken)
    {
        RefinementAcceptInput input;
        try
        {
            input = new PatchBody(body).As<RefinementAcceptInput>();
        }
        catch (MalformedBodyException)
        {
            return ProblemResults.BadRequest(FieldErrors.One("body", "The request body could not be read as an accept."));
        }

        return Answer(await accepting.AcceptAsync(http.User.UserId(), key, input, body, cancellationToken));
    }

    internal static async Task<IResult> RejectAsync(
        string key,
        RefinementRejectInput? body,
        HttpContext http,
        RefinementService refinements,
        CancellationToken cancellationToken) =>
        Answer(await refinements.RejectAsync(http.User.UserId(), key, body, cancellationToken));

    internal static async Task<IResult> MaterialAsync(
        string key, HttpContext http, RefinementService refinements, CancellationToken cancellationToken) =>
        Answer(await refinements.MaterialAsync(http.User.UserId(), key, cancellationToken));

    /// <summary>The one mapping of the refinement's replies.</summary>
    internal static IResult Answer(RefinementReply reply) => reply switch
    {
        RefinementReply.Read read => Results.Ok(read.Refinement),
        RefinementReply.Material material => Results.Ok(material.Content),
        RefinementReply.Filed filed => Results.Ok(filed.Outcome),
        RefinementReply.Accepted accepted => Results.Ok(accepted.Result),
        RefinementReply.Stale => ProblemResults.Stale("issue"),
        RefinementReply.NotFound => Results.NotFound(),
        RefinementReply.Forbidden => ProblemResults.Forbidden(MayNotWrite),
        RefinementReply.PersonRequired => ProblemResults.PersonRequired(),
        RefinementReply.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        RefinementReply.Superseded => ProblemResults.ProposalSuperseded(),
        RefinementReply.AlreadyDecided => ProblemResults.AlreadyDecided(),
        RefinementReply.Blocked { Why: RefinementBlocker.NOT_REFINABLE } blocked => ProblemResults.NotRefinable(blocked.Detail),
        RefinementReply.Blocked { Why: RefinementBlocker.DONE } blocked => ProblemResults.IssueDone(blocked.Detail),
        RefinementReply.Blocked blocked => ProblemResults.ReleaseFrozen(blocked.Detail),
        _ => throw new InvalidOperationException($"{reply.GetType().Name} has no answer."),
    };
}
