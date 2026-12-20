using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Repository.Proposals;

/// <summary>
/// <c>/projects/{projectId}/ai-proposals</c>: the review queue for generated cases. The <c>POST</c> is an agent's, everything else a person's; that
/// asymmetry is the resource, which is where a program's output waits for a human. An unreachable project and a proposal that is not in it are both
/// a bodiless 404, and a 403 is reached only after the read gate has passed.
/// </summary>
public static class AiProposalEndpoints
{
    private const string Route = "/projects/{projectId:guid}/ai-proposals";
    private const string IdempotencyKey = "Idempotency-Key";

    public static RouteGroupBuilder MapAiProposalEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Route, ListAsync);
        api.MapGet(Route + "/{proposalId:guid}", FindAsync);
        api.MapPost(Route, FileAsync);
        api.MapPost(Route + "/{proposalId:guid}/accept", AcceptAsync);
        api.MapPost(Route + "/{proposalId:guid}/reject", RejectAsync);
        return api;
    }

    /// <summary>The queue, defaulting to <c>PENDING</c>: a queue is a list of things waiting, and a first page mixing in every decided proposal is one nobody can work from.</summary>
    internal static async Task<IResult> ListAsync(
        Guid projectId, ProposalStatus? status, HttpContext http, AiProposalService proposals, CancellationToken cancellationToken, int page = 0, int size = 25) =>
        await proposals.ListAsync(http.User.UserId(), projectId, status?.ToString(), page, size, cancellationToken) switch
        {
            ProposalWrite.Listed listed => Results.Ok(listed.Page),
            _ => Results.NotFound(),
        };

    internal static async Task<IResult> FindAsync(
        Guid projectId, Guid proposalId, HttpContext http, AiProposalService proposals, CancellationToken cancellationToken) =>
        await proposals.FindAsync(http.User.UserId(), projectId, proposalId, cancellationToken) switch
        {
            ProposalWrite.Found found => Results.Ok(found.View),
            _ => Results.NotFound(),
        };

    /// <summary>201 with a <c>Location</c> for a new proposal, 200 with none for a replay: more than anywhere, because the caller is a program deciding whether to retry the rest of a batch.</summary>
    internal static async Task<IResult> FileAsync(
        Guid projectId, AiProposalBody? body, HttpContext http, AiProposalService proposals, CancellationToken cancellationToken) =>
        await proposals.FileAsync(http.User.UserId(), projectId, body, KeyOf(http), cancellationToken) switch
        {
            ProposalWrite.Filed filed => Results.Created($"/api/v1/projects/{projectId:D}/ai-proposals/{filed.View.Id:D}", filed.View),
            ProposalWrite.Replayed replayed => Results.Ok(replayed.View),
            ProposalWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to propose test cases in this project."),
            ProposalWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            _ => Results.NotFound(),
        };

    /// <summary>201 with a <c>Location</c> naming the case, not the proposal: what this request created is a case, and that is where the reviewer goes next.</summary>
    internal static async Task<IResult> AcceptAsync(
        Guid projectId, Guid proposalId, HttpContext http, AiProposalDecisionService decisions, CancellationToken cancellationToken) =>
        await decisions.AcceptAsync(http.User.UserId(), projectId, proposalId, cancellationToken) switch
        {
            ProposalWrite.Accepted accepted => Results.Created($"/api/v1/projects/{projectId:D}/cases/{accepted.Case.Id:D}", accepted.Case),
            ProposalWrite.AlreadyAccepted already => Results.Ok(already.Case),
            ProposalWrite.AlreadyDecided decided => ProblemResults.Conflict(
                "Already decided",
                decided.Status == "REJECTED"
                    ? "This proposal was rejected. Reload the queue."
                    : "This proposal was accepted into a case that has since been deleted."),
            ProposalWrite.CredentialRefused => ProblemResults.Forbidden(
                "Accepting a generated case is a person's decision, so it cannot be done with an API token. Sign in and review it."),
            ProposalWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to create test cases in this project."),
            ProposalWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            _ => Results.NotFound(),
        };

    internal static async Task<IResult> RejectAsync(
        Guid projectId, Guid proposalId, ProposalRejectionBody? body, HttpContext http, AiProposalDecisionService decisions, CancellationToken cancellationToken) =>
        await decisions.RejectAsync(http.User.UserId(), projectId, proposalId, body?.Note, cancellationToken) switch
        {
            ProposalWrite.Rejected rejected => Results.Ok(rejected.View),
            ProposalWrite.AlreadyDecided => ProblemResults.Conflict("Already accepted", "This proposal has already become a case. Reload the queue."),
            ProposalWrite.CredentialRefused => ProblemResults.Forbidden(
                "Rejecting a generated case is a person's decision, so it cannot be done with an API token. Sign in and review it."),
            ProposalWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to decide proposals in this project."),
            ProposalWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            _ => Results.NotFound(),
        };

    private static string? KeyOf(HttpContext http)
    {
        var trimmed = http.Request.Headers[IdempotencyKey].ToString().Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }
}
