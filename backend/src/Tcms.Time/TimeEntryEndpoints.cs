using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Time;

/// <summary>
/// <c>/timesheets/entries</c> — the Java <c>TimeEntryController</c>. The contract's <c>Idempotency-Key</c> is not honoured, as the
/// Java does not: <c>time_entry</c> has no column for it, so a retried create logs the hour twice.
/// </summary>
public static class TimeEntryEndpoints
{
    private const string Entries = "/timesheets/entries";
    private const string Entry = Entries + "/{entryId:guid}";

    public static RouteGroupBuilder MapTimeEntryEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Time);
        module.MapPost(Entries, LogAsync);
        module.MapPatch(Entry, AmendAsync);
        module.MapDelete(Entry, DeleteAsync);
        return api;
    }

    internal static async Task<IResult> LogAsync(
        TimeEntryBody body, HttpContext http, TimeEntryService entries, CancellationToken cancellationToken) =>
        body.HasReadableSubjectType()
            ? TimeResults.Answer(
                await entries.LogAsync(http.User.UserId(), body, cancellationToken),
                "You do not have permission to log time against this project.",
                StatusCodes.Status201Created)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> AmendAsync(
        Guid entryId, TimeEntryBody body, HttpContext http, TimeEntryService entries, CancellationToken cancellationToken) =>
        body.HasReadableSubjectType()
            ? TimeResults.Answer(
                await entries.AmendAsync(http.User.UserId(), entryId, body, cancellationToken),
                "You do not have permission to amend this entry.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> DeleteAsync(
        Guid entryId, HttpContext http, TimeEntryService entries, CancellationToken cancellationToken) =>
        TimeResults.Answer(
            await entries.DeleteAsync(http.User.UserId(), entryId, cancellationToken),
            "You do not have permission to remove this entry.");
}
