using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;

namespace Tcms.Integration.Notifications;

/// <summary>
/// A project's notification channels — the Java <c>NotificationChannelController</c>. The gate is the service's
/// (<see cref="ProjectScope"/>): a bodiless 404 for a project the caller cannot see, 403 naming the action.
/// </summary>
public static class NotificationChannelEndpoints
{
    private const string Channels = "/projects/{projectId:guid}/notification-channels";
    private const string Channel = Channels + "/{channelId:guid}";

    public static RouteGroupBuilder MapNotificationChannelEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet(Channels, ListAsync);
        api.MapPost(Channels, CreateAsync);
        api.MapGet(Channel, GetAsync);
        api.MapPut(Channel, UpdateAsync);
        api.MapDelete(Channel, DeleteAsync);
        api.MapGet(Channel + "/deliveries", DeliveriesAsync);
        return api;
    }

    internal static async Task<IResult> ListAsync(
        Guid projectId, HttpContext http, NotificationChannelService channels, CancellationToken cancellationToken) =>
        Read(await channels.ListAsync(http.User.UserId(), projectId, cancellationToken));

    internal static async Task<IResult> GetAsync(
        Guid projectId, Guid channelId, HttpContext http, NotificationChannelService channels, CancellationToken cancellationToken) =>
        Read(await channels.FindAsync(http.User.UserId(), projectId, channelId, cancellationToken));

    internal static async Task<IResult> DeliveriesAsync(
        Guid projectId, Guid channelId, HttpContext http, NotificationChannelService channels, CancellationToken cancellationToken) =>
        Read(await channels.HistoryAsync(http.User.UserId(), projectId, channelId, cancellationToken));

    internal static async Task<IResult> CreateAsync(
        Guid projectId, NotificationChannelBody body, HttpContext http, NotificationChannelService channels,
        CancellationToken cancellationToken) =>
        await channels.CreateAsync(http.User.UserId(), projectId, body, cancellationToken) switch
        {
            NotificationChannelWrite.Saved saved => Results.Created(
                $"/api/v1/projects/{projectId:D}/notification-channels/{saved.View.Id:D}", saved.View),
            var other => Render(other),
        };

    /// <summary><c>If-Match</c> carries the <c>lockVersion</c> the client read; without one the write is last-write-wins.</summary>
    internal static async Task<IResult> UpdateAsync(
        Guid projectId,
        Guid channelId,
        NotificationChannelBody body,
        HttpContext http,
        NotificationChannelService channels,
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
                    ["If-Match"] = ["Send the channel's lockVersion as the If-Match header, or omit the header."],
                });
            }

            expected = version;
        }

        return Render(await channels.UpdateAsync(http.User.UserId(), projectId, channelId, expected, body, cancellationToken));
    }

    internal static async Task<IResult> DeleteAsync(
        Guid projectId, Guid channelId, HttpContext http, NotificationChannelService channels, CancellationToken cancellationToken) =>
        Render(await channels.DeleteAsync(http.User.UserId(), projectId, channelId, cancellationToken));

    internal static IResult Read<T>(GatedRead<T> read)
        where T : class =>
        read.Gate switch
        {
            ProjectScope.Gate.Unreachable => Results.NotFound(),
            ProjectScope.Gate.Denied => ProblemResults.Forbidden(
                "You do not have permission to see this project's notification channels."),
            _ => read.Value is { } value ? Results.Ok(value) : Results.NotFound(),
        };

    internal static IResult Render(NotificationChannelWrite outcome) => outcome switch
    {
        NotificationChannelWrite.Saved saved => Results.Ok(saved.View),
        NotificationChannelWrite.Deleted => Results.NoContent(),
        NotificationChannelWrite.NotFound => Results.NotFound(),
        NotificationChannelWrite.Forbidden => ProblemResults.Forbidden(
            "You do not have permission to change this project's notification channels."),
        NotificationChannelWrite.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        NotificationChannelWrite.Conflict => ProblemResults.Stale("notification channel"),
        _ => throw new InvalidOperationException($"An unmapped channel outcome: {outcome.GetType().Name}."),
    };
}
