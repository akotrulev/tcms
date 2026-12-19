using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Documentation.Persistence;
using Tcms.Http;

namespace Tcms.Documentation.Artifacts;

/// <summary>
/// The artifact register — the Java <c>ArtifactController</c>. 404, never 403, for a project the caller cannot see. A 403 is bodiless,
/// except the one refusal the caller can act on: the key held, and not at the row's scope.
/// </summary>
public static class ArtifactEndpoints
{
    private const string Register = "/projects/{projectId:guid}/artifacts";
    private const string Entry = Register + "/{artifactId:guid}";

    private const string Inherited = "Project artifacts are inherited by every plan, so a Test Lead owns them.";

    public static RouteGroupBuilder MapArtifactEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Register, ListAsync);
        api.MapPost(Register, CreateAsync);
        api.MapPatch(Entry, EditAsync);
        api.MapPut(Entry + "/status", SetStatusAsync);
        api.MapDelete(Entry, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, string? scope, Guid? planId, HttpContext http, ArtifactService register, CancellationToken cancellationToken)
    {
        var requested = string.IsNullOrEmpty(scope) ? ArtifactScopes.Project : scope;
        return await register.RegisterAsync(http.User.UserId(), projectId, requested, planId, cancellationToken) switch
        {
            ArtifactRead.Register read => Results.Ok(read.Rows),
            ArtifactRead.Invalid invalid => Invalid("The artifact could not be registered.", invalid.Errors),
            _ => Results.NotFound(),
        };
    }

    internal static async Task<IResult> CreateAsync(
        Guid projectId, ArtifactBody body, HttpContext http, ArtifactWriteService writes, CancellationToken cancellationToken) =>
        Registered(
            projectId,
            await writes.CreateAsync(http.User.UserId(), projectId, body, KeyOf(http.Request), cancellationToken),
            "The artifact could not be registered.");

    internal static async Task<IResult> EditAsync(
        Guid projectId,
        Guid artifactId,
        ArtifactEditBody body,
        HttpContext http,
        ArtifactWriteService writes,
        CancellationToken cancellationToken) =>
        await writes.EditAsync(http.User.UserId(), projectId, artifactId, body, cancellationToken) switch
        {
            ArtifactWrite.Updated updated => Results.Ok(updated.View),
            ArtifactWrite.Invalid invalid => Invalid("The artifact could not be changed.", invalid.Errors),
            ArtifactWrite.ForbiddenAtScope => ForbiddenAtScope(
                "Your role can correct a plan's artifacts, but not the project's.",
                $"Your role can correct a plan's artifacts, but not the project's. {Inherited}"),
            ArtifactWrite.Unchangeable refused => ProblemResults.Conflict("This artifact cannot be changed", refused.Message),
            var refused => Refusal(refused),
        };

    internal static async Task<IResult> SetStatusAsync(
        Guid projectId,
        Guid artifactId,
        ArtifactStatusBody body,
        HttpContext http,
        ArtifactWriteService writes,
        CancellationToken cancellationToken) =>
        await writes.SetStatusAsync(http.User.UserId(), projectId, artifactId, body, cancellationToken) switch
        {
            ArtifactWrite.Updated updated => Results.Ok(updated.View),
            ArtifactWrite.Invalid invalid => Invalid("The artifact's status could not be changed.", invalid.Errors),
            ArtifactWrite.ForbiddenAtScope => ForbiddenAtScope(
                "Your role can change a plan's artifacts, but not the project's.",
                $"Your role can change a plan's artifacts, but not the project's. {Inherited}"),
            ArtifactWrite.Unchangeable refused => ProblemResults.Conflict("This artifact's status cannot be changed", refused.Message),
            var refused => Refusal(refused),
        };

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid artifactId, HttpContext http, ArtifactWriteService writes, CancellationToken cancellationToken) =>
        await writes.DeleteAsync(http.User.UserId(), projectId, artifactId, cancellationToken) switch
        {
            ArtifactWrite.Deleted => Results.NoContent(),
            ArtifactWrite.Undeletable refused => ProblemResults.Conflict("This artifact cannot be removed", refused.Message),
            var refused => Refusal(refused),
        };

    /// <summary>The trimmed <c>Idempotency-Key</c> of either register, or null: a blank one reserves nothing.</summary>
    internal static string? KeyOf(HttpRequest request)
    {
        var key = request.Headers["Idempotency-Key"].ToString().Trim();
        return key.Length == 0 ? null : key;
    }

    /// <summary>Both creates' answer: 201, or 200 with no <c>Location</c> for a replayed key, since nothing was created.</summary>
    internal static IResult Registered(Guid projectId, ArtifactWrite outcome, string invalidDetail) => outcome switch
    {
        ArtifactWrite.Created created =>
            Results.Created($"/api/v1/projects/{projectId:D}/artifacts#{created.View.Id:D}", created.View),
        ArtifactWrite.Replayed replayed => Results.Ok(replayed.View),
        ArtifactWrite.Invalid invalid => Invalid(invalidDetail, invalid.Errors),
        ArtifactWrite.ForbiddenAtScope => ForbiddenAtScope(
            "Your role can add artifacts to a plan, but not to the project.",
            $"Your role can add artifacts to a plan, but not to the project as a whole. {Inherited}"),
        _ => Refusal(outcome),
    };

    internal static ProblemResult Invalid(string detail, IReadOnlyDictionary<string, IReadOnlyList<string>> errors) =>
        ProblemResults.BadRequest("Invalid artifact", detail, errors);

    private static ProblemResult ForbiddenAtScope(string detail, string explanation) =>
        ProblemResults.Forbidden(
            "Not allowed at this scope",
            detail,
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["scope"] = [explanation] });

    /// <summary>The refusals every write words the same way. Anything else reaching it is a call site that routed wrongly.</summary>
    private static IResult Refusal(ArtifactWrite outcome) => outcome switch
    {
        ArtifactWrite.NotFound => Results.NotFound(),
        ArtifactWrite.Forbidden => Results.StatusCode(StatusCodes.Status403Forbidden),
        ArtifactWrite.Stale => ProblemResults.Stale("artifact"),
        _ => throw new InvalidOperationException($"A {outcome.Name} artifact write was mapped as a problem."),
    };
}
