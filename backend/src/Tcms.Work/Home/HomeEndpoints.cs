using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Work.Home;

/// <summary>
/// The reads of Home (spec 049) and the write of a project's digest. A read is any signed-in user's or token's: a project
/// they cannot read is left out, so there is no permission to require on the route. The digest's gates are its service's,
/// since the credential is asked before the permission.
/// </summary>
public static class HomeEndpoints
{
    public static RouteGroupBuilder MapHomeEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/home/today", TodayAsync);
        api.MapGet("/home/needs-you", NeedsYouAsync);
        api.MapGet("/home/activity", ActivityAsync);
        api.MapGet("/home/ai-share", AiShareAsync);
        api.MapPut("/projects/{projectId:guid}/digest", WriteDigestAsync);
        return api;
    }

    private static async Task<IResult> TodayAsync(
        Guid? projectId, HttpContext http, TodayService today, CancellationToken cancellationToken) =>
        await today.ReadAsync(http.User.UserId(), projectId, cancellationToken) is { } read
            ? Results.Ok(read)
            : ProblemResults.NoSuchProject();

    private static async Task<IResult> NeedsYouAsync(
        Guid? projectId, HttpContext http, NeedsYouService needsYou, CancellationToken cancellationToken) =>
        await needsYou.ReadAsync(http.User.UserId(), projectId, cancellationToken) is { } list
            ? Results.Ok(list)
            : ProblemResults.NoSuchProject();

    private static async Task<IResult> AiShareAsync(
        Guid? projectId, HttpContext http, AiShareService share, CancellationToken cancellationToken) =>
        await share.ReadAsync(http.User.UserId(), projectId, cancellationToken) is { } read
            ? Results.Ok(read)
            : ProblemResults.NoSuchProject();

    private static async Task<IResult> WriteDigestAsync(
        Guid projectId, DigestBody? body, HttpContext http, DigestService digests, CancellationToken cancellationToken) =>
        await digests.WriteAsync(http.User.UserId(), projectId, body, cancellationToken) switch
        {
            DigestOutcome.Written written => Results.Ok(written.Digest),
            DigestOutcome.NotAnAiCredential => ProblemResults.AiCredentialRequired(),
            DigestOutcome.NoProject => ProblemResults.NoSuchProject(),
            DigestOutcome.NotAllowed => ProblemResults.Forbidden(
                "You do not have permission to write this project's digest.", DigestService.Permission, ProblemScope.PROJECT),
            DigestOutcome.Refused refused => ProblemResults.BadRequest(refused.Errors),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        };

    private static async Task<IResult> ActivityAsync(
        Guid? projectId, string? since, HttpContext http, ActivityService activity, CancellationToken cancellationToken)
    {
        if (HomeRules.PeriodOf(since) is not { } period)
        {
            return ProblemResults.BadRequest(
                new Dictionary<string, IReadOnlyList<string>> { ["since"] = ["The period must be 1d, 7d or 30d."] });
        }

        return await activity.ReadAsync(http.User.UserId(), projectId, period, cancellationToken) is { } read
            ? Results.Ok(read)
            : ProblemResults.NoSuchProject();
    }
}
