using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Repository.Cases;

/// <summary>Step wordings already used in a project — the Java <c>StepSuggestionController</c>.</summary>
public static class StepSuggestionEndpoints
{
    public static RouteGroupBuilder MapStepSuggestionEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/projects/{projectId:guid}/step-suggestions", SuggestionsAsync);
        return api;
    }

    internal static async Task<IResult> SuggestionsAsync(
        Guid projectId, string? q, HttpContext http, StepSuggestionService suggestions, CancellationToken cancellationToken) =>
        await suggestions.FindSuggestionsAsync(http.User.UserId(), projectId, q, cancellationToken) is { } found
            ? Results.Ok(found)
            : Results.NotFound();
}
