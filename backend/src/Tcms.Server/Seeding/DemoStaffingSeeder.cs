using Tcms.Staffing;

namespace Tcms.Server.Seeding;

/// <summary>
/// Profiles, a skill vocabulary, allocations and a half day off, without which every capacity figure is a dash. It runs once per
/// filled project, so everything is found or created.
/// </summary>
/// <remarks>
/// Contracted hours differ, so a percentage is visibly of a person's own capacity. Two projects at 60 and 50 put two people over
/// 100, the state the capacity panel exists for.
/// </remarks>
public sealed class DemoStaffingSeeder(
    IProfileService profiles, IAbsenceService absences, IAllocationService allocations, TimeProvider time)
{
    private static readonly string[] Vocabulary = ["Test strategy", "Playwright", "Java", "TypeScript", "Accessibility"];

    public async Task SeedAsync(
        DemoCast cast, Guid projectId, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        var admin = cast.AdminId;
        var skills = await SkillsAsync(admin, report, cancellationToken);
        if (skills.Count == 0)
        {
            report.Note("no skills could be created, so no staffing profiles were seeded");
            return;
        }

        await ProfileAsync(admin, cast.Lead, new PersonProfileBody(40, "Test Lead", "Stockholm", YearsAgo(6)), report, cancellationToken);
        await ProfileAsync(admin, cast.Engineer, new PersonProfileBody(40, "Test Engineer", "Lisbon", YearsAgo(3)), report, cancellationToken);
        await ProfileAsync(admin, cast.Tester, new PersonProfileBody(20, "Test Engineer", "Osaka", YearsAgo(1)), report, cancellationToken);

        await AssignAsync(admin, cast.Lead, skills, ["Test strategy", "Playwright", "Java"], report, cancellationToken);
        await AssignAsync(admin, cast.Engineer, skills, ["Playwright", "TypeScript"], report, cancellationToken);
        await AssignAsync(admin, cast.Tester, skills, ["Java", "Accessibility"], report, cancellationToken);

        var from = new DateOnly(Today.Year, Today.Month, 1);
        var twoMonthsOn = from.AddMonths(2);
        var to = new DateOnly(twoMonthsOn.Year, twoMonthsOn.Month, 28);

        await AllocateAsync(admin, projectId, new AllocationBody(cast.Lead, 60, from, to, null), report, cancellationToken);
        await AllocateAsync(admin, projectId, new AllocationBody(cast.Engineer, 50, from, to, null), report, cancellationToken);

        await HalfDayOffAsync(admin, cast.Engineer, from.AddDays(9), report, cancellationToken);
        report.Line(label, $"staffing — three profiles, {skills.Count} skills, two allocations and a half day off");
    }

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private DateOnly YearsAgo(int years) => Today.AddYears(-years);

    /// <summary>Read back by name: a name already there is a refusal, which carries no id.</summary>
    private async Task<IReadOnlyDictionary<string, Guid>> SkillsAsync(
        Guid admin, DemoSeedReport report, CancellationToken cancellationToken)
    {
        foreach (var name in Vocabulary)
        {
            await profiles.CreateSkillAsync(admin, new SkillBody(name), cancellationToken);
        }

        if (await profiles.ListSkillsAsync(admin, cancellationToken)
            is StaffingOutcome<IReadOnlyList<Tcms.Http.Contract.Skill>>.Written listed)
        {
            return listed.Value.ToDictionary(skill => skill.Name, skill => skill.Id, StringComparer.Ordinal);
        }

        report.Note("the skill vocabulary was unreadable, so no skills were assigned");
        return new Dictionary<string, Guid>(StringComparer.Ordinal);
    }

    private async Task ProfileAsync(
        Guid admin, Guid personId, PersonProfileBody body, DemoSeedReport report, CancellationToken cancellationToken)
    {
        if (await profiles.PutProfileAsync(admin, personId, body, cancellationToken)
            is not StaffingOutcome<Tcms.Http.Contract.PersonProfile>.Written)
        {
            report.Note($"a staffing profile was refused for {personId}");
        }
    }

    private async Task AssignAsync(
        Guid admin,
        Guid personId,
        IReadOnlyDictionary<string, Guid> skills,
        string[] names,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        Guid?[] ids = [.. names.Where(skills.ContainsKey).Select(name => (Guid?)skills[name])];
        if (ids.Length == 0)
        {
            report.Note($"no known skills to assign to {personId}");
            return;
        }

        await profiles.PutSkillsAsync(admin, personId, new PersonSkillsBody(ids), cancellationToken);
    }

    /// <summary>A second run asks for the overlapping allocation that is refused, so that conflict is the idempotency.</summary>
    private async Task AllocateAsync(
        Guid admin, Guid projectId, AllocationBody body, DemoSeedReport report, CancellationToken cancellationToken)
    {
        var outcome = await allocations.CreateAsync(admin, projectId, body, cancellationToken);
        if (outcome is StaffingOutcome<Tcms.Http.Contract.Allocation>.Invalid invalid)
        {
            report.Note($"an allocation was refused: {invalid.Field}: {invalid.Message}");
        }
        else if (outcome is not (StaffingOutcome<Tcms.Http.Contract.Allocation>.Written
                 or StaffingOutcome<Tcms.Http.Contract.Allocation>.Conflict))
        {
            report.Note($"an allocation was refused on project {projectId}");
        }
    }

    /// <summary>Half a day, so the fraction is visibly real. Written once, checked by reading: an absence has no natural key.</summary>
    private async Task HalfDayOffAsync(
        Guid admin, Guid personId, DateOnly on, DemoSeedReport report, CancellationToken cancellationToken)
    {
        if (await absences.ListAsync(admin, personId, on, on, cancellationToken)
            is StaffingOutcome<IReadOnlyList<Tcms.Http.Contract.Absence>>.Written { Value.Count: > 0 })
        {
            return;
        }

        if (await absences.CreateAsync(
                admin, personId, new AbsenceBody(on, on, "LEAVE", 0.5, "Half day — dentist"), cancellationToken)
            is not StaffingOutcome<Tcms.Http.Contract.Absence>.Written)
        {
            report.Note($"the demo absence was refused for {personId}");
        }
    }
}
