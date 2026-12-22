using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Tenancy;

namespace Tcms.Staffing;

/// <summary><c>/staffing</c> — the Java <c>StaffingController</c>: the company-scope half of the module.</summary>
public static class StaffingEndpoints
{
    private const string Person = "/staffing/people/{userId:guid}";
    private const string Absences = Person + "/absences";
    private const string Skills = "/staffing/skills";

    public static RouteGroupBuilder MapStaffingEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        var module = api.MapGroup(string.Empty).RequireModule(CompanyModule.Staffing);
        module.MapGet("/staffing/people", PeopleAsync);
        module.MapGet(Person, PersonAsync);
        module.MapPut(Person + "/profile", PutProfileAsync);
        module.MapPut(Person + "/skills", PutSkillsAsync);
        module.MapGet(Absences, ListAbsencesAsync);
        module.MapPost(Absences, CreateAbsenceAsync);
        module.MapDelete(Absences + "/{absenceId:guid}", DeleteAbsenceAsync);
        module.MapGet(Skills, ListSkillsAsync);
        module.MapPost(Skills, CreateSkillAsync);
        module.MapGet("/staffing/capacity", CapacityAsync);
        module.MapGet("/staffing/capacity/me", MyCapacityAsync);
        return api;
    }

    internal static async Task<IResult> PeopleAsync(
        HttpContext http,
        StaffingService staffing,
        string? from,
        string? to,
        [FromQuery] string[]? skill,
        string? freeFrom,
        CancellationToken cancellationToken) =>
        StaffingQuery.TryDate(from, out var first) && StaffingQuery.TryDate(to, out var last)
            && StaffingQuery.TryIds(skill, out var skills) && StaffingQuery.TryDate(freeFrom, out var free)
            ? StaffingResults.Answer(
                await staffing.DirectoryAsync(http.User.UserId(), first, last, skills, free, cancellationToken),
                "You do not have permission to see this company's skills directory.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> PersonAsync(
        Guid userId, HttpContext http, StaffingService staffing, string? from, string? to, CancellationToken cancellationToken) =>
        StaffingQuery.TryDate(from, out var first) && StaffingQuery.TryDate(to, out var last)
            ? StaffingResults.Answer(
                await staffing.PersonAsync(http.User.UserId(), userId, first, last, cancellationToken),
                "You do not have permission to read somebody else's staffing.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> PutProfileAsync(
        Guid userId, PersonProfileBody body, HttpContext http, ProfileService profiles, CancellationToken cancellationToken) =>
        StaffingResults.Answer(
            await profiles.PutProfileAsync(http.User.UserId(), userId, body, cancellationToken),
            "You do not have permission to maintain staffing profiles.");

    internal static async Task<IResult> PutSkillsAsync(
        Guid userId, PersonSkillsBody body, HttpContext http, ProfileService profiles, CancellationToken cancellationToken) =>
        StaffingResults.Answer(
            await profiles.PutSkillsAsync(http.User.UserId(), userId, body, cancellationToken),
            "You do not have permission to maintain people's skills.");

    internal static async Task<IResult> ListAbsencesAsync(
        Guid userId, HttpContext http, AbsenceService absences, string? from, string? to, CancellationToken cancellationToken) =>
        StaffingQuery.TryDate(from, out var first) && StaffingQuery.TryDate(to, out var last)
            ? StaffingResults.Answer(
                await absences.ListAsync(http.User.UserId(), userId, first, last, cancellationToken),
                "You do not have permission to read somebody else's absences.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> CreateAbsenceAsync(
        Guid userId, AbsenceBody body, HttpContext http, AbsenceService absences, CancellationToken cancellationToken) =>
        body.HasReadableKind()
            ? StaffingResults.Answer(
                await absences.CreateAsync(http.User.UserId(), userId, body, cancellationToken),
                "You do not have permission to record absence on somebody else's behalf.",
                StatusCodes.Status201Created)
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> DeleteAbsenceAsync(
        Guid userId, Guid absenceId, HttpContext http, AbsenceService absences, CancellationToken cancellationToken) =>
        StaffingResults.Answer(
            await absences.DeleteAsync(http.User.UserId(), userId, absenceId, cancellationToken),
            "You do not have permission to remove somebody else's absence.");

    internal static async Task<IResult> ListSkillsAsync(
        HttpContext http, ProfileService profiles, CancellationToken cancellationToken) =>
        StaffingResults.Answer(
            await profiles.ListSkillsAsync(http.User.UserId(), cancellationToken),
            "You do not have permission to see this company's skills.");

    internal static async Task<IResult> CreateSkillAsync(
        SkillBody body, HttpContext http, ProfileService profiles, CancellationToken cancellationToken) =>
        StaffingResults.Answer(
            await profiles.CreateSkillAsync(http.User.UserId(), body, cancellationToken),
            "You do not have permission to add to this company's skill vocabulary.",
            StatusCodes.Status201Created);

    internal static async Task<IResult> CapacityAsync(
        HttpContext http, StaffingService staffing, string? from, string? to, CancellationToken cancellationToken) =>
        StaffingQuery.TryDate(from, out var first) && StaffingQuery.TryDate(to, out var last)
            ? StaffingResults.Answer(
                await staffing.CapacityAsync(http.User.UserId(), first, last, cancellationToken),
                "You do not have permission to see this company's capacity.")
            : ContainerProblems.For(StatusCodes.Status400BadRequest);

    internal static async Task<IResult> MyCapacityAsync(
        HttpContext http, StaffingService staffing, string? from, string? to, CancellationToken cancellationToken)
    {
        if (!StaffingQuery.TryDate(from, out var first) || !StaffingQuery.TryDate(to, out var last)
            || first is not { } start || last is not { } end)
        {
            return ContainerProblems.For(StatusCodes.Status400BadRequest);
        }

        return end < start
            ? StaffingResults.Refused("to", "The end of the window cannot be before its start.")
            : Results.Json(await staffing.MineAsync(http.User.UserId(), start, end, cancellationToken));
    }
}
