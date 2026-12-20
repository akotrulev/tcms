using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Imports;

/// <summary>
/// <c>/imports</c> — the Java <c>ImportController</c>. Its two preview-side operations, here, are <c>POST</c> because the body
/// carries a credential; neither writes anything. The three run operations are in <c>ImportEndpoints.Runs.cs</c>.
/// </summary>
public static partial class ImportEndpoints
{
    private const string MayNotImportAtAll = "You do not have permission to import from an external tracker.";

    private const string MayNotImportHere = "You do not have permission to import into this project.";

    private const string Contribute = "project:contribute";

    public static RouteGroupBuilder MapImportEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPost("/imports/source-projects", SourceProjectsAsync);
        api.MapPost("/imports/preview", PreviewAsync);
        MapRuns(api);
        return api;
    }

    internal static Task<IResult> SourceProjectsAsync(
        ImportConnectionBody body, HttpContext http, ImportPreviewService previews, CancellationToken cancellationToken) =>
        AnsweringTheSourceAsync(async () =>
            Answer(await previews.SourceProjectsAsync(http.User.UserId(), body, cancellationToken), MayNotImportAtAll));

    internal static Task<IResult> PreviewAsync(
        ImportPreviewBody body, HttpContext http, ImportPreviewService previews, CancellationToken cancellationToken) =>
        AnsweringTheSourceAsync(async () =>
            Answer(await previews.PreviewAsync(http.User.UserId(), body, cancellationToken), MayNotImportHere));

    /// <summary>
    /// The two refusals that are different answers to different people: a refused address is a <c>400</c> its typist can fix,
    /// a source that did not co-operate is a <c>502</c>.
    /// </summary>
    private static async Task<IResult> AnsweringTheSourceAsync(Func<Task<IResult>> answer)
    {
        try
        {
            return await answer();
        }
        catch (ImportUrlRefusedException refused)
        {
            return ProblemResults.ImportUrlRefused(refused.Message);
        }
        catch (ImportSourceUnavailableException unavailable)
        {
            return ProblemResults.ImportSourceUnavailable(unavailable.Message);
        }
    }

    private static IResult Answer<T>(TrackerGate<ImportRead<T>> gate, string refusal) => gate switch
    {
        TrackerGate<ImportRead<T>>.Allowed { Value: ImportRead<T>.Answered answered } => Results.Ok(answered.Value),
        TrackerGate<ImportRead<T>>.Allowed { Value: ImportRead<T>.Invalid invalid } => ProblemResults.BadRequest(invalid.Errors),
        TrackerGate<ImportRead<T>>.Denied => ProblemResults.Forbidden(refusal, Contribute, ProblemScope.PROJECT),
        _ => Results.NotFound(),
    };
}
