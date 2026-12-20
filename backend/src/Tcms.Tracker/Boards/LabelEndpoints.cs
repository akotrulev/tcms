using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>
/// <c>/projects/{projectId}/labels</c>, <c>/labels/{labelId}</c> and <c>/issues/{key}/labels</c> — the Java
/// <c>LabelController</c>. Configuring labels and putting one on an issue are two permissions, so two forbidden sentences.
/// </summary>
public static class LabelEndpoints
{
    private const string Labels = "/projects/{projectId}/labels";
    private const string OneLabel = "/labels/{labelId}";
    private const string MayNotConfigure = "You do not have permission to configure this project's labels.";

    public static RouteGroupBuilder MapLabelEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Labels, ListAsync);
        api.MapPost(Labels, CreateAsync);
        api.MapPatch(OneLabel, UpdateAsync);
        api.MapDelete(OneLabel, DeleteAsync);
        api.MapPut("/issues/{key}/labels", PutIssueLabelsAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, ILabelService labels, CancellationToken cancellationToken) =>
        await labels.ListAsync(http.User.UserId(), projectId, cancellationToken) is { } views
            ? Results.Ok(views)
            : Results.NotFound();

    internal static async Task<IResult> CreateAsync(
        Guid projectId, LabelInput input, HttpContext http, ILabelService labels, CancellationToken cancellationToken) =>
        Answer(
            await labels.CreateAsync(http.User.UserId(), projectId, input, cancellationToken),
            StatusCodes.Status201Created,
            MayNotConfigure);

    internal static async Task<IResult> UpdateAsync(
        Guid labelId, LabelInput input, HttpContext http, ILabelService labels, CancellationToken cancellationToken) =>
        Answer(
            await labels.UpdateAsync(http.User.UserId(), labelId, input, cancellationToken),
            StatusCodes.Status200OK,
            MayNotConfigure);

    internal static async Task<IResult> DeleteAsync(
        Guid labelId, HttpContext http, ILabelService labels, CancellationToken cancellationToken) =>
        Answer(
            await labels.DeleteAsync(http.User.UserId(), labelId, cancellationToken),
            StatusCodes.Status200OK,
            MayNotConfigure);

    internal static async Task<IResult> PutIssueLabelsAsync(
        string key, IssueLabelsInput input, HttpContext http, ILabelService labels, CancellationToken cancellationToken) =>
        Answer(
            await labels.PutIssueLabelsAsync(http.User.UserId(), key, input, cancellationToken),
            StatusCodes.Status200OK,
            "You do not have permission to edit issues in this project.");

    internal static IResult Answer(TrackerGate<LabelOutcome> gate, int written, string forbidden) => gate switch
    {
        TrackerGate<LabelOutcome>.Allowed allowed => Answer(allowed.Value, written),
        TrackerGate<LabelOutcome>.Denied => ProblemResults.Forbidden(forbidden),
        _ => Results.NotFound(),
    };

    private static IResult Answer(LabelOutcome outcome, int written) => outcome switch
    {
        LabelOutcome.Written stored => Results.Json(stored.View, statusCode: written),
        LabelOutcome.Deleted => Results.NoContent(),
        LabelOutcome.Replaced replaced => Results.Ok(replaced.Views),
        LabelOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        LabelOutcome.Duplicate taken => ProblemResults.Conflict(
            "That label already exists",
            $"This project already has a label called {taken.Name}. Labels are matched without regard to case, so two that "
            + "differ only in capitals would be one chip twice."),
        _ => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
    };
}
