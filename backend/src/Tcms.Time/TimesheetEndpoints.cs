using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Time;

/// <summary><c>/timesheets/periods</c> and the approval queue — the Java <c>TimesheetController</c>.</summary>
public static class TimesheetEndpoints
{
    private const string Period = "/timesheets/periods/{periodId:guid}";
    private const string NotLog = "You do not have permission to log time.";

    public static RouteGroupBuilder MapTimesheetEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Time);
        module.MapGet("/timesheets/periods/current", CurrentAsync);
        module.MapGet("/timesheets/periods", ListAsync);
        module.MapGet(Period, ReadAsync);
        module.MapGet("/timesheets/approvals", QueueAsync);
        module.MapPost(Period + "/submit", SubmitAsync);
        module.MapPost(Period + "/decision", DecideAsync);
        return api;
    }

    internal static async Task<IResult> CurrentAsync(
        HttpContext http, TimesheetService timesheets, string? on, CancellationToken cancellationToken) =>
        TimeQuery.TryDate(on, out var date)
            ? TimeResults.Answer(await timesheets.CurrentAsync(http.User.UserId(), date, cancellationToken), NotLog)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> ListAsync(
        HttpContext http, TimesheetService timesheets, string? limit, CancellationToken cancellationToken) =>
        TimeQuery.TryNumber(limit, out var wanted)
            ? TimeResults.Answer(await timesheets.ListAsync(http.User.UserId(), wanted, cancellationToken), NotLog)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> ReadAsync(
        Guid periodId, HttpContext http, TimesheetService timesheets, CancellationToken cancellationToken) =>
        TimeResults.Answer(
            await timesheets.ReadAsync(http.User.UserId(), periodId, cancellationToken),
            "You do not have permission to read somebody else's timesheet.");

    internal static async Task<IResult> QueueAsync(
        HttpContext http, TimesheetService timesheets, string? on, CancellationToken cancellationToken) =>
        TimeQuery.TryDate(on, out var date)
            ? TimeResults.Answer(
                await timesheets.QueueAsync(http.User.UserId(), date, cancellationToken),
                "You do not have permission to approve timesheets on any project.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> SubmitAsync(
        Guid periodId, HttpContext http, TimesheetService timesheets, CancellationToken cancellationToken) =>
        TimeResults.Answer(
            await timesheets.SubmitAsync(http.User.UserId(), periodId, cancellationToken),
            "You can only submit your own timesheet.");

    internal static async Task<IResult> DecideAsync(
        Guid periodId,
        TimesheetDecisionBody body,
        HttpContext http,
        TimesheetService timesheets,
        CancellationToken cancellationToken) =>
        TimeResults.Answer(
            await timesheets.DecideAsync(http.User.UserId(), periodId, body, cancellationToken),
            "You do not have permission to approve this timesheet.");
}
