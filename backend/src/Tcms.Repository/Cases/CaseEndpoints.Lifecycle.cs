using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Repository.Lifecycle;

namespace Tcms.Repository.Cases;

public static partial class CaseEndpoints
{
    private static void MapLifecycle(RouteGroupBuilder api)
    {
        api.MapPut(Cases + "/{caseId:guid}/quarantine", QuarantineAsync);
        api.MapPost(Cases + "/{caseId:guid}/clone", CloneAsync);
        api.MapGet(Cases + "/{caseId:guid}/draft", FindDraftAsync);
        api.MapPut(Cases + "/{caseId:guid}/draft", SaveDraftAsync);
        api.MapDelete(Cases + "/{caseId:guid}/draft", DiscardDraftAsync);
    }

    /// <summary>
    /// <c>PUT</c> because the body names an absolute state. An absent <c>quarantined</c> is a 400 and never a release, so a client that forgot
    /// the field cannot lift a quarantine it never mentioned.
    /// </summary>
    internal static async Task<IResult> QuarantineAsync(
        Guid projectId, Guid caseId, CaseQuarantineBody? body, HttpContext http, CaseQuarantineService quarantine, CancellationToken cancellationToken)
    {
        if (body?.Quarantined is not { } quarantined)
        {
            return Invalid("quarantined", "Say whether to quarantine or release.");
        }

        return await quarantine.SetAsync(http.User.UserId(), projectId, caseId, quarantined, body.Reason, cancellationToken) switch
        {
            QuarantineWrite.Done done => Results.Ok(done.Flake),
            QuarantineWrite.Invalid invalid => Invalid(invalid.Field, invalid.Message),
            QuarantineWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to change test cases in this project."),
            _ => Results.NotFound(),
        };
    }

    /// <summary>The same three answers a create gives, for the same reasons: 201 with a <c>Location</c> for a new case, 200 and none for a replay of an intent that already cloned.</summary>
    internal static async Task<IResult> CloneAsync(
        Guid projectId, Guid caseId, CloneBody? body, HttpContext http, CaseCloneService clones, CancellationToken cancellationToken) =>
        await clones.CloneAsync(
            http.User.UserId(), projectId, caseId, body ?? new CloneBody(null, null), TrimToNull(http.Request.Headers[IdempotencyKey]), cancellationToken) switch
        {
            CaseWrite.Created created => Results.Created($"/api/v1/projects/{projectId:D}/cases/{created.View.Id:D}", created.View),
            CaseWrite.Replayed replayed => Results.Ok(replayed.View),
            var refused => Refusal(refused, "create test cases in this project"),
        };

    internal static async Task<IResult> FindDraftAsync(
        Guid projectId, Guid caseId, HttpContext http, CaseDraftService drafts, CancellationToken cancellationToken) =>
        DraftResult(await drafts.FindAsync(http.User.UserId(), projectId, caseId, cancellationToken));

    /// <summary>200 with the stored draft rather than 204: the editor shows "saved a moment ago" from the server's clock. No <c>If-Match</c>, since an autosave that answered 409 is one nobody could resolve.</summary>
    internal static async Task<IResult> SaveDraftAsync(
        Guid projectId, Guid caseId, CaseDraftBody? body, HttpContext http, CaseDraftService drafts, CancellationToken cancellationToken) =>
        DraftResult(await drafts.SaveAsync(http.User.UserId(), projectId, caseId, body, cancellationToken));

    internal static async Task<IResult> DiscardDraftAsync(
        Guid projectId, Guid caseId, HttpContext http, CaseDraftService drafts, CancellationToken cancellationToken) =>
        DraftResult(await drafts.DiscardAsync(http.User.UserId(), projectId, caseId, cancellationToken));

    internal static IResult DraftResult(DraftWrite outcome) => outcome switch
    {
        DraftWrite.Found found => Results.Ok(found.Draft),
        DraftWrite.Empty or DraftWrite.Discarded => Results.NoContent(),
        DraftWrite.Invalid invalid => Invalid(invalid.Field, invalid.Message),
        DraftWrite.Forbidden => ProblemResults.Forbidden("You do not have permission to edit test cases in this project."),
        _ => Results.NotFound(),
    };

    private static IResult Invalid(string field, string message) =>
        ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });
}
