using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using PersonSkillRow = Tcms.Staffing.Persistence.PersonSkill;
using ProfileRow = Tcms.Staffing.Persistence.PersonProfile;
using ProfileView = Tcms.Http.Contract.PersonProfile;
using SkillRow = Tcms.Staffing.Persistence.Skill;
using SkillView = Tcms.Http.Contract.Skill;

namespace Tcms.Staffing;

/// <summary>
/// What is recorded about a person — their contracted hours and their skills — and the company's vocabulary of skills: the profile
/// half of the Java <c>ProfileService</c>. The key is asked first, then the person, then the body.
/// </summary>
internal sealed class ProfileService(
    TcmsDbContext db,
    IProjectAccess access,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IProfileService
{
    private const string Profile = "staffing:profile";
    private const string Directory = "staffing:directory";
    private const int MaxSkillName = 80;
    private const string SkillNameIndex = "uq_skill_name";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<StaffingOutcome<ProfileView>> PutProfileAsync(
        Guid userId, Guid personId, PersonProfileBody body, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Profile, cancellationToken))
        {
            return new StaffingOutcome<ProfileView>.Forbidden();
        }

        if (!await IsMemberAsync(personId, cancellationToken))
        {
            return new StaffingOutcome<ProfileView>.Missing();
        }

        var (edit, refusal) = ProfileEdit.Validate(body);
        if (edit is null)
        {
            return new StaffingOutcome<ProfileView>.Invalid(refusal!.Value.Field, refusal.Value.Message);
        }

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockPersonAsync(personId, cancellationToken);
        var row = await db.Set<ProfileRow>().SingleOrDefaultAsync(profile => profile.UserId == personId, cancellationToken);
        if (row is null)
        {
            row = ProfileRow.Create(ids.NewId(), CompanyId, personId, edit, now);
            db.Add(row);
        }
        else
        {
            row.Replace(edit, now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StaffingOutcome<ProfileView>.Stale("profile");
        }

        await transaction.CommitAsync(cancellationToken);
        return new StaffingOutcome<ProfileView>.Written(StaffingViews.Profile(row, DateOnly.FromDateTime(now.UtcDateTime)));
    }

    /// <summary>The body is the set, not a delta: what it does not name is taken off.</summary>
    public async Task<StaffingOutcome<IReadOnlyList<SkillView>>> PutSkillsAsync(
        Guid userId, Guid personId, PersonSkillsBody body, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Profile, cancellationToken))
        {
            return new StaffingOutcome<IReadOnlyList<SkillView>>.Forbidden();
        }

        if (!await IsMemberAsync(personId, cancellationToken))
        {
            return new StaffingOutcome<IReadOnlyList<SkillView>>.Missing();
        }

        if (body.SkillIds is null)
        {
            return new StaffingOutcome<IReadOnlyList<SkillView>>.Invalid(
                "skillIds",
                "Send the whole set. An absent list is not an empty one — this operation replaces what is there, so the two would "
                + "mean different things.");
        }

        Guid?[] wanted = [.. body.SkillIds.Distinct()];
        var known = await db.Set<SkillRow>().AsNoTracking()
            .Where(skill => wanted.Contains(skill.Id))
            .ToListAsync(cancellationToken);
        if (known.Count != wanted.Length)
        {
            return new StaffingOutcome<IReadOnlyList<SkillView>>.Invalid(
                "skillIds",
                "One of those skills is not in this company's vocabulary. Add it first — a skill is a word a client chose, so "
                + "nothing here invents one.");
        }

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockPersonAsync(personId, cancellationToken);

        // Java: backend/src/main/java/com/tcms/staffing/PersonSkillRepository.java:68
        await db.Set<PersonSkillRow>().Where(chip => chip.UserId == personId).ExecuteDeleteAsync(cancellationToken);
        db.AddRange(known.Select(skill => PersonSkillRow.Held(CompanyId, personId, skill.Id, now)));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StaffingOutcome<IReadOnlyList<SkillView>>.Written(
        [
            .. known.OrderBy(skill => skill.Name, StringComparer.OrdinalIgnoreCase)
                .Select(skill => new SkillView(skill.Id, skill.Name)),
        ]);
    }

    /// <summary>The vocabulary, in name order.</summary>
    public async Task<StaffingOutcome<IReadOnlyList<SkillView>>> ListSkillsAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Directory, cancellationToken))
        {
            return new StaffingOutcome<IReadOnlyList<SkillView>>.Forbidden();
        }

        return new StaffingOutcome<IReadOnlyList<SkillView>>.Written(
            await db.Set<SkillRow>().AsNoTracking()
                .OrderBy(skill => skill.Name).ThenBy(skill => skill.Id)
                .Select(skill => new SkillView(skill.Id, skill.Name))
                .ToListAsync(cancellationToken));
    }

    /// <summary>Names are one per company without case, so a repeat is a 409 and never a second row.</summary>
    public async Task<StaffingOutcome<SkillView>> CreateSkillAsync(Guid userId, SkillBody body, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Profile, cancellationToken))
        {
            return new StaffingOutcome<SkillView>.Forbidden();
        }

        var name = body.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > MaxSkillName)
        {
            return new StaffingOutcome<SkillView>.Invalid("name", $"A skill needs a name of at most {MaxSkillName} characters.");
        }

        // Java: backend/src/main/java/com/tcms/staffing/SkillRepository.java:42
        if (await db.Set<SkillRow>().FromSql($"SELECT * FROM skill WHERE name = CAST({name} AS citext)").AnyAsync(cancellationToken))
        {
            return AlreadyThere(name);
        }

        var skill = SkillRow.Create(ids.NewId(), CompanyId, name, time.GetUtcNow());
        db.Add(skill);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: SkillNameIndex })
        {
            return AlreadyThere(name);
        }

        return new StaffingOutcome<SkillView>.Written(new SkillView(skill.Id, skill.Name));
    }

    private static StaffingOutcome<SkillView>.Conflict AlreadyThere(string name) => new(
        "That skill is already here",
        $"This company's vocabulary already has \"{name}\". Names are matched case-insensitively, so \"Playwright\" and "
        + "\"playwright\" are one skill — a directory whose filter missed half the people who have the skill would be worse than "
        + "no filter.");

    private Task LockPersonAsync(Guid personId, CancellationToken cancellationToken) =>
        db.LockUntilCommitAsync($"staffing_person:{CompanyId:D}:{personId:D}", cancellationToken);

    private async Task<bool> IsMemberAsync(Guid personId, CancellationToken cancellationToken) =>
        (await people.MembersOfAsync(CompanyId, cancellationToken)).Any(member => member.Id == personId);
}
