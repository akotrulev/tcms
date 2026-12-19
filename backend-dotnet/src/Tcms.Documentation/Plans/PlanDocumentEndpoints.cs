using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Documentation.Plans;

/// <summary>
/// <c>/plans/{planId}/document</c> — the Java <c>PlanDocumentController</c>. Under a plan's path and in this module, which owns the
/// page it answers with. No verb touches content.
/// </summary>
public static class PlanDocumentEndpoints
{
    private const string Document = "/projects/{projectId:guid}/plans/{planId:guid}/document";

    public static RouteGroupBuilder MapPlanDocumentEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Document, FindAsync);
        api.MapPut(Document, LinkAsync);
        api.MapDelete(Document, UnlinkAsync);
        return api;
    }

    internal static async Task<IResult> FindAsync(
        Guid projectId, Guid planId, HttpContext http, PlanDocumentService documents, CancellationToken cancellationToken) =>
        await documents.FindAsync(http.User.UserId(), projectId, planId, cancellationToken) is { } page
            ? Results.Ok(page)
            : Results.NotFound();

    /// <summary>200 and no <c>Location</c>: nothing was created. No body at all is the same 400 as one naming no page.</summary>
    internal static async Task<IResult> LinkAsync(
        Guid projectId,
        Guid planId,
        PlanDocumentBody? body,
        HttpContext http,
        PlanDocumentService documents,
        CancellationToken cancellationToken) =>
        await documents.LinkAsync(http.User.UserId(), projectId, planId, body?.PageId, cancellationToken) switch
        {
            PlanDocumentWrite.Linked linked => Results.Ok(linked.View),
            var refused => Refusal(refused),
        };

    internal static async Task<IResult> UnlinkAsync(
        Guid projectId, Guid planId, HttpContext http, PlanDocumentService documents, CancellationToken cancellationToken) =>
        await documents.UnlinkAsync(http.User.UserId(), projectId, planId, cancellationToken) switch
        {
            PlanDocumentWrite.Unlinked => Results.NoContent(),
            var refused => Refusal(refused),
        };

    internal static IResult Refusal(PlanDocumentWrite outcome) => outcome switch
    {
        PlanDocumentWrite.NotFound => Results.NotFound(),
        PlanDocumentWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to write documentation in this project."),
        PlanDocumentWrite.Stale => ProblemResults.Stale("page"),
        PlanDocumentWrite.Invalid => ProblemResults.BadRequest(
            "Check the details",
            "Some of what was sent could not be accepted.",
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["pageId"] = ["Choose a page to link."] }),
        PlanDocumentWrite.AlreadyExists existing => Conflict(new PlanHasDocumentProblem(
            ProblemResults.BlankType,
            "This plan already has a document",
            StatusCodes.Status409Conflict,
            $"This plan's document is {existing.Key}. Unlink it first if you mean to point this plan at a different page — swapping "
            + "it silently is how a plan comes to document a different release than its reader believes.",
            existing.PageId)),
        PlanDocumentWrite.TakenByAnotherPlan taken => Conflict(new PageTakenProblem(
            ProblemResults.BlankType,
            "That page is already another plan's document",
            StatusCodes.Status409Conflict,
            taken.PlanKey is null
                ? "That page is already the document of another plan. Unlink it there first."
                : $"That page is already {taken.PlanKey}'s document. Unlink it there first — one page cannot be two plans' requirements.",
            taken.PlanId)),
        _ => throw new InvalidOperationException($"A {outcome.Name} plan document write was mapped as a problem."),
    };

    /// <summary>
    /// The two 409s carry a member the contract's <c>Problem</c> does not declare, as the Java's do (plan 029 D16), so they are
    /// written from records of their own.
    /// </summary>
    private static IResult Conflict<TProblem>(TProblem problem) =>
        Results.Json(problem, TcmsJson.Options, ProblemResult.MediaType, StatusCodes.Status409Conflict);
}

/// <summary><c>PlanDocumentLinkInput</c> as it is read: nullable, so an absent page is a named field error.</summary>
internal sealed record PlanDocumentBody(Guid? PageId);

/// <summary>A 409 of a plan that already has a document, naming the page.</summary>
internal sealed record PlanHasDocumentProblem(string Type, string Title, int Status, string Detail, Guid PageId);

/// <summary>A 409 of a page that is another plan's document, naming the plan.</summary>
internal sealed record PageTakenProblem(string Type, string Title, int Status, string Detail, Guid PlanId);
