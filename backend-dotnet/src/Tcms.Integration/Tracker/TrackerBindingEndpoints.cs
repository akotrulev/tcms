using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>
/// A project's tracker settings — the Java <c>TrackerBindingController</c>. The gate is the service's (<see cref="ProjectScope"/>):
/// 404 for a project the caller cannot see, 403 naming the action and <c>integration:manage</c>.
/// </summary>
public static class TrackerBindingEndpoints
{
    private const string Tracker = "/projects/{projectId:guid}/tracker";
    private const string Bindings = Tracker + "/bindings";
    private const string Binding = Bindings + "/{bindingId:guid}";

    public static RouteGroupBuilder MapTrackerBindingEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Bindings, ListAsync);
        api.MapPost(Bindings, CreateAsync);
        api.MapGet(Binding, GetAsync);
        api.MapPatch(Binding, UpdateAsync);
        api.MapDelete(Binding, DeleteAsync);
        api.MapGet(Tracker + "/connected-members", ConnectedMembersAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, TrackerBindingService bindings, CancellationToken cancellationToken) =>
        Read(await bindings.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> GetAsync(
        Guid projectId, Guid bindingId, HttpContext http, TrackerBindingService bindings, CancellationToken cancellationToken) =>
        Read(await bindings.FindAsync(http.User.UserId(), projectId, bindingId, cancellationToken));

    internal static async Task<IResult> ConnectedMembersAsync(
        Guid projectId, HttpContext http, TrackerBindingService bindings, CancellationToken cancellationToken) =>
        Read(await bindings.ConnectedMembersAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> CreateAsync(
        Guid projectId, TrackerBindingBody body, HttpContext http, TrackerBindingService bindings,
        CancellationToken cancellationToken) =>
        await bindings.CreateAsync(http.User.UserId(), projectId, body, cancellationToken) switch
        {
            TrackerBindingWrite.Saved saved => Results.Created(
                $"/api/v1/projects/{projectId:D}/tracker/bindings/{saved.View.Id:D}", saved.View),
            var other => Render(other),
        };

    /// <summary><c>If-Match</c> carries the <c>lockVersion</c> the client read; without one the write is last-write-wins.</summary>
    internal static async Task<IResult> UpdateAsync(
        Guid projectId,
        Guid bindingId,
        TrackerBindingPatchBody body,
        HttpContext http,
        TrackerBindingService bindings,
        CancellationToken cancellationToken)
    {
        var header = http.Request.Headers.IfMatch.ToString().Trim();
        long? expected = null;
        if (header.Length > 0)
        {
            if (!long.TryParse(header, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var version))
            {
                return ProblemResults.BadRequest(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
                {
                    ["If-Match"] = ["Send the binding's lockVersion as the If-Match header, or omit the header."],
                });
            }

            expected = version;
        }

        return Render(await bindings.UpdateAsync(http.User.UserId(), projectId, bindingId, expected, body, cancellationToken));
    }

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid bindingId, HttpContext http, TrackerBindingService bindings, CancellationToken cancellationToken) =>
        Render(await bindings.DeleteAsync(http.User.UserId(), projectId, bindingId, cancellationToken));

    internal static IResult Read<T>(GatedRead<T> read)
        where T : class =>
        read.Gate switch
        {
            ProjectScope.Gate.Unreachable => Results.NotFound(),
            ProjectScope.Gate.Denied => ProblemResults.Forbidden(
                "You do not have permission to see this project's tracker settings.",
                TrackerBindingService.Manage,
                ProblemScope.PROJECT),
            _ => read.Value is { } value ? Results.Ok(value) : Results.NotFound(),
        };

    internal static IResult Render(TrackerBindingWrite outcome) => outcome switch
    {
        TrackerBindingWrite.Saved saved => Results.Ok(saved.View),
        TrackerBindingWrite.Deleted => Results.NoContent(),
        TrackerBindingWrite.NotFound => Results.NotFound(),
        TrackerBindingWrite.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to change this project's tracker settings.",
            TrackerBindingService.Manage,
            ProblemScope.PROJECT),
        TrackerBindingWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        TrackerBindingWrite.Stale => ProblemResults.Stale("tracker binding"),
        TrackerBindingWrite.Duplicate => ProblemResults.Conflict(
            "Already bound", "This project is already bound to that tracker project on that host."),
        _ => throw new InvalidOperationException($"An unmapped binding outcome: {outcome.GetType().Name}."),
    };
}
