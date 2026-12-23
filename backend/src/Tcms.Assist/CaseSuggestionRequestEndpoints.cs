using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Identity;

namespace Tcms.Assist;

/// <summary>
/// <c>POST /issues/{key}/case-suggestions/request</c> (plan 047). Served here and not by the tracker, so the job exists when
/// the answer returns. With AI off it answers <c>409 assist-disabled</c> rather than disappearing.
/// </summary>
internal static class CaseSuggestionRequestEndpoints
{
    public static void MapCaseSuggestionRequestEndpoint(this RouteGroupBuilder api) =>
        api.MapPost("/issues/{key}/case-suggestions/request", RequestAsync);

    internal static async Task<IResult> RequestAsync(
        string key,
        HttpContext http,
        CaseSuggestionIssues issues,
        CaseSuggestionRequestService requests,
        CancellationToken cancellationToken) =>
        await issues.FindAsync(key, cancellationToken) is { } issue
            ? Answer(await requests.RequestAsync(http.User.UserId(), issue, cancellationToken))
            : Results.NotFound();

    internal static IResult Answer(CaseSuggestionRequestOutcome outcome) => outcome switch
    {
        CaseSuggestionRequestOutcome.Queued queued =>
            Results.Accepted((string?)null, new CaseSuggestionRequest(queued.JobId)),
        CaseSuggestionRequestOutcome.Unreachable => Results.NotFound(),
        CaseSuggestionRequestOutcome.PersonRequired => ProblemResults.PersonRequired(),
        CaseSuggestionRequestOutcome.Denied =>
            ProblemResults.Forbidden("You do not have permission to contribute to this project."),
        CaseSuggestionRequestOutcome.AssistDisabled => ProblemResults.CaseSuggestionAssistDisabled(),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
