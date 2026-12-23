using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Releases.Cases;

/// <summary><c>/issues/{key}/case-suggestions</c> (plan 047): the list, the write, the two decisions and the material.</summary>
public static class CaseSuggestionEndpoints
{
    private const string OfIssue = "/issues/{key}/case-suggestions";
    private const string MayNotRead = "You do not have permission to read this project's issues.";
    private const string MayNotEdit = "You do not have permission to edit issues in this project.";
    private const string MayNotContribute = "You do not have permission to contribute to this project.";

    public static RouteGroupBuilder MapCaseSuggestionEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(OfIssue, ListAsync);
        api.MapPost(OfIssue, SuggestAsync);
        api.MapPost(OfIssue + "/{suggestionId}/accept", AcceptAsync);
        api.MapPost(OfIssue + "/{suggestionId}/reject", RejectAsync);
        api.MapGet(OfIssue + "/material", MaterialAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        string key, HttpContext http, CaseSuggestionService suggestions, CancellationToken cancellationToken) =>
        Answer(await suggestions.ListAsync(http.User.UserId(), key, cancellationToken), MayNotRead);

    internal static async Task<IResult> SuggestAsync(
        string key,
        CaseSuggestionsBody? body,
        HttpContext http,
        CaseSuggestionService suggestions,
        CancellationToken cancellationToken) =>
        Answer(await suggestions.SuggestAsync(http.User.UserId(), key, body, cancellationToken), MayNotEdit);

    internal static async Task<IResult> AcceptAsync(
        string key,
        Guid suggestionId,
        HttpContext http,
        CaseSuggestionService suggestions,
        CancellationToken cancellationToken) =>
        Answer(
            await suggestions.DecideAsync(http.User.UserId(), key, suggestionId, accept: true, cancellationToken),
            MayNotEdit);

    internal static async Task<IResult> RejectAsync(
        string key,
        Guid suggestionId,
        HttpContext http,
        CaseSuggestionService suggestions,
        CancellationToken cancellationToken) =>
        Answer(
            await suggestions.DecideAsync(http.User.UserId(), key, suggestionId, accept: false, cancellationToken),
            MayNotEdit);

    internal static async Task<IResult> MaterialAsync(
        string key, HttpContext http, CaseSuggestionService suggestions, CancellationToken cancellationToken) =>
        Answer(await suggestions.MaterialAsync(http.User.UserId(), key, cancellationToken), MayNotContribute);

    /// <summary>The one mapping of the suggestions' outcomes; <paramref name="denied"/> names the key that was missing.</summary>
    internal static IResult Answer(TrackerGate<CaseSuggestionOutcome> gate, string denied) => gate switch
    {
        TrackerGate<CaseSuggestionOutcome>.Allowed allowed => allowed.Value switch
        {
            CaseSuggestionOutcome.Listed listed => Results.Ok(listed.Waiting),
            CaseSuggestionOutcome.Suggested suggested => Results.Ok(suggested.Result),
            CaseSuggestionOutcome.Decided decided => Results.Ok(decided.Linked),
            CaseSuggestionOutcome.Material material => Results.Ok(material.Issue),
            CaseSuggestionOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            CaseSuggestionOutcome.PersonRequired => ProblemResults.PersonRequired(),
            CaseSuggestionOutcome.AlreadyDecided => ProblemResults.SuggestionAlreadyDecided(),
            CaseSuggestionOutcome.Stale => ProblemResults.Stale("issue"),
            CaseSuggestionOutcome.NotFound => Results.NotFound(),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<CaseSuggestionOutcome>.Denied => ProblemResults.Forbidden(denied),
        _ => Results.NotFound(),
    };
}
