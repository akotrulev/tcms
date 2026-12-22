using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Tracker.Releases.Packs;

/// <summary><c>/releases/{releaseId}</c>'s <c>pack</c>, its writing and <c>issues/{key}/sheet</c> (plan 044).</summary>
public static class PackEndpoints
{
    private const string OneRelease = "/releases/{releaseId}";
    private const string MayNotUse = "You do not have permission to work on this project's sheets.";

    public static RouteGroupBuilder MapPackEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(OneRelease + "/pack", ReadAsync);
        api.MapGet(OneRelease + "/pack/material", MaterialAsync);
        api.MapGet(OneRelease + "/pack/prompt", PromptAsync);
        api.MapPut(OneRelease + "/issues/{key}/sheet", SaveAsync);
        api.MapPut(OneRelease + "/pack/note", NoteAsync);
        api.MapPost(OneRelease + "/pack/write", WriteAsync);
        return api;
    }

    internal static async Task<IResult> ReadAsync(
        Guid releaseId, Guid? areaId, int part, HttpContext http, PackService packs, CancellationToken cancellationToken) =>
        Answer(await packs.PackAsync(http.User.UserId(), releaseId, areaId, part, cancellationToken));

    internal static async Task<IResult> MaterialAsync(
        Guid releaseId, Guid? areaId, int part, HttpContext http, PackService packs, CancellationToken cancellationToken) =>
        Answer(await packs.MaterialAsync(http.User.UserId(), releaseId, areaId, part, cancellationToken));

    internal static async Task<IResult> PromptAsync(
        Guid releaseId, Guid? areaId, int part, HttpContext http, PackService packs, CancellationToken cancellationToken) =>
        Answer(await packs.PromptAsync(http.User.UserId(), releaseId, areaId, part, cancellationToken));

    internal static async Task<IResult> SaveAsync(
        Guid releaseId,
        string key,
        PackEntryBody? body,
        HttpContext http,
        PackService packs,
        CancellationToken cancellationToken) =>
        Answer(await packs.SaveAsync(http.User.UserId(), releaseId, key, body, cancellationToken));

    internal static async Task<IResult> NoteAsync(
        Guid releaseId, PackNoteBody? body, HttpContext http, PackService packs, CancellationToken cancellationToken) =>
        Answer(await packs.NoteAsync(http.User.UserId(), releaseId, body, cancellationToken));

    internal static async Task<IResult> WriteAsync(
        Guid releaseId, PackWriteBody? body, HttpContext http, PackService packs, CancellationToken cancellationToken) =>
        Answer(await packs.RequestWriteAsync(http.User.UserId(), releaseId, body, cancellationToken));

    /// <summary>The one mapping of the sheet's outcomes.</summary>
    internal static IResult Answer(TrackerGate<PackOutcome> gate) => gate switch
    {
        TrackerGate<PackOutcome>.Allowed allowed => allowed.Value switch
        {
            PackOutcome.Read read => Results.Ok(read.Pack),
            PackOutcome.Material material => Results.Ok(material.Issues),
            PackOutcome.Saved saved => Results.Ok(saved.Issue),
            PackOutcome.Prompt prompt => Results.Ok(prompt.Built),
            PackOutcome.Asked asked => Results.Accepted((string?)null, asked.Result),
            PackOutcome.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
            PackOutcome.PersonRequired => ProblemResults.PersonRequired(),
            PackOutcome.NotCut => ProblemResults.ReleaseNotCut(),
            PackOutcome.Frozen frozen => ProblemResults.ReleaseFrozen(frozen.Detail),
            PackOutcome.NotAReleaseIssue => ProblemResults.NotAReleaseIssue(),
            PackOutcome.EntryHeld => ProblemResults.EntryHeld(),
            PackOutcome.EntryChanged => ProblemResults.EntryChanged(),
            PackOutcome.NotFound => Results.NotFound(),
            var outcome => throw new InvalidOperationException($"{outcome.GetType().Name} has no answer."),
        },
        TrackerGate<PackOutcome>.Denied => ProblemResults.Forbidden(MayNotUse),
        _ => Results.NotFound(),
    };
}
