using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PersonSkillRow = Tcms.Staffing.Persistence.PersonSkill;
using ProjectEntity = Tcms.Project.Persistence.Project;
using SkillRow = Tcms.Staffing.Persistence.Skill;
using SkillView = Tcms.Http.Contract.Skill;

namespace Tcms.Staffing;

/// <summary>
/// The company's view of its people — the Java <c>StaffingService</c>: the skills directory, one person, the company's capacity and
/// the caller's own. Every hours figure comes from <see cref="CapacityReader"/>, so the four cannot disagree.
/// </summary>
internal sealed class StaffingService(
    TcmsDbContext db,
    IProjectAccess access,
    IPeopleDirectory people,
    CapacityReader capacity,
    TimeFacts timeFacts,
    ICompanyModules modules,
    ICompanyContext companyContext,
    TimeProvider time)
{
    private const string Directory = "staffing:directory";
    private const string Answered = "answered";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    /// <param name="skillIds">A person must hold every one of them.</param>
    /// <param name="freeFrom">Keeps only people with a day under 100% on or after it.</param>
    public async Task<StaffingOutcome<IReadOnlyList<PersonCapacity>>> DirectoryAsync(
        Guid userId,
        DateOnly? from,
        DateOnly? to,
        IReadOnlyList<Guid> skillIds,
        DateOnly? freeFrom,
        CancellationToken cancellationToken)
    {
        using var activity = StaffingTelemetry.Start(StaffingTelemetry.CapacityReadSpan, CompanyId, userId);
        if (!await HoldsDirectoryAsync(userId, cancellationToken))
        {
            return activity.Tag(new StaffingOutcome<IReadOnlyList<PersonCapacity>>.Forbidden(), Answered);
        }

        var shown = await HoldingEveryOneAsync(
            await people.MembersOfAsync(CompanyId, cancellationToken), skillIds, cancellationToken);
        var views = await ViewsOfAsync(shown, Window(from, to), cancellationToken);
        return activity.Tag(
            new StaffingOutcome<IReadOnlyList<PersonCapacity>>.Written(
            [
                .. views.Where(person => freeFrom is not { } wanted
                    || (person.FreeFrom is { } free && free >= StaffingViews.Day(wanted))),
            ]),
            Answered);
    }

    /// <summary>Your own needs no key; anybody else's needs <c>staffing:directory</c>.</summary>
    public async Task<StaffingOutcome<PersonCapacity>> PersonAsync(
        Guid userId, Guid personId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        using var activity = StaffingTelemetry.Start(StaffingTelemetry.CapacityReadSpan, CompanyId, userId);
        if (personId != userId && !await HoldsDirectoryAsync(userId, cancellationToken))
        {
            return activity.Tag(new StaffingOutcome<PersonCapacity>.Forbidden(), Answered);
        }

        var members = await people.MembersOfAsync(CompanyId, cancellationToken);
        if (members.SingleOrDefault(member => member.Id == personId) is not { } person)
        {
            return activity.Tag(new StaffingOutcome<PersonCapacity>.Missing(), Answered);
        }

        var views = await ViewsOfAsync([person], Window(from, to), cancellationToken);
        return activity.Tag(new StaffingOutcome<PersonCapacity>.Written(views[0]), Answered);
    }

    public async Task<StaffingOutcome<StaffingCapacityView>> CapacityAsync(
        Guid userId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        using var activity = StaffingTelemetry.Start(StaffingTelemetry.CapacityReadSpan, CompanyId, userId);
        if (!await HoldsDirectoryAsync(userId, cancellationToken))
        {
            return activity.Tag(new StaffingOutcome<StaffingCapacityView>.Forbidden(), Answered);
        }

        var window = Window(from, to);
        var everybody = await ViewsOfAsync(await people.MembersOfAsync(CompanyId, cancellationToken), window, cancellationToken);
        return activity.Tag(
            new StaffingOutcome<StaffingCapacityView>.Written(new StaffingCapacityView(
                StaffingViews.Day(window.From),
                [.. everybody.Where(person => person.OverAllocated)],
                everybody,
                StaffingViews.Day(window.To))),
            Answered);
    }

    /// <summary>The caller's own figure, which needs no staffing key (017 D-m).</summary>
    public async Task<SelfCapacity> MineAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        using var activity = StaffingTelemetry.Start(StaffingTelemetry.CapacityReadSpan, CompanyId, userId);
        var window = Window(from, to);
        var windows = await capacity.WindowsForAsync([userId], window, cancellationToken);
        return StaffingViews.Self(windows[userId], window);
    }

    private StaffingWindow Window(DateOnly? from, DateOnly? to) => StaffingWindow.Of(from, to, Today);

    private Task<bool> HoldsDirectoryAsync(Guid userId, CancellationToken cancellationToken) =>
        access.CanDoInCompanyAsync(userId, Directory, cancellationToken);

    private async Task<IReadOnlyList<UserRef>> HoldingEveryOneAsync(
        IReadOnlyList<UserRef> members, IReadOnlyList<Guid> skillIds, CancellationToken cancellationToken)
    {
        if (skillIds.Count == 0)
        {
            return members;
        }

        Guid[] wanted = [.. skillIds.Distinct()];

        // Java: backend/src/main/java/com/tcms/staffing/PersonSkillRepository.java:46
        var holders = (await db.Set<PersonSkillRow>()
                .Where(chip => wanted.Contains(chip.SkillId))
                .GroupBy(chip => chip.UserId)
                .Where(chips => chips.Select(chip => chip.SkillId).Distinct().Count() == wanted.Length)
                .Select(chips => chips.Key)
                .ToListAsync(cancellationToken))
            .ToHashSet();
        return [.. members.Where(member => holders.Contains(member.Id))];
    }

    private async Task<IReadOnlyList<PersonCapacity>> ViewsOfAsync(
        IReadOnlyList<UserRef> shown, StaffingWindow window, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. shown.Select(member => member.Id)];
        var windows = await capacity.WindowsForAsync(ids, window, cancellationToken);
        var chips = await ChipsOfAsync(ids, cancellationToken);
        var timeOn = await modules.IsOnAsync(CompanyModule.Time, cancellationToken);
        var approved = timeOn
            ? await timeFacts.ApprovedHoursByAsync(ids, window.From, window.To, cancellationToken)
            : null;
        var projects = await db.Set<ProjectEntity>()
            .Select(project => new { project.Id, project.Key, project.Name })
            .ToDictionaryAsync(project => project.Id, project => new ProjectLabel(project.Key, project.Name), cancellationToken);
        var today = Today;
        return
        [
            .. shown.Select(member => StaffingViews.Person(
                member,
                windows[member.Id],
                [.. chips[member.Id]],
                timeOn,
                approved?.TryGetValue(member.Id, out var hours) == true ? hours : null,
                projects,
                today)),
        ];
    }

    /// <summary>Each person's skills, by name without case.</summary>
    private async Task<ILookup<Guid, SkillView>> ChipsOfAsync(Guid[] personIds, CancellationToken cancellationToken)
    {
        var chips = await db.Set<PersonSkillRow>()
            .Where(chip => personIds.Contains(chip.UserId))
            .Join(
                db.Set<SkillRow>(),
                chip => chip.SkillId,
                skill => skill.Id,
                (chip, skill) => new { chip.UserId, skill.Id, skill.Name })
            .ToListAsync(cancellationToken);
        return chips
            .OrderBy(chip => chip.Name, StringComparer.OrdinalIgnoreCase)
            .ToLookup(chip => chip.UserId, chip => new SkillView(chip.Id, chip.Name));
    }
}
