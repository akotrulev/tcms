using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AbsenceRow = Tcms.Staffing.Persistence.Absence;
using AbsenceView = Tcms.Http.Contract.Absence;

namespace Tcms.Staffing;

/// <summary>
/// Days somebody is away — the absence half of the Java <c>ProfileService</c>. Your own need no staffing key; somebody else's need
/// <c>staffing:absence</c> to write and <c>staffing:directory</c> to read (017 D-h).
/// </summary>
internal sealed class AbsenceService(
    TcmsDbContext db,
    IProjectAccess access,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IAbsenceService
{
    private const string Directory = "staffing:directory";
    private const string OnBehalf = "staffing:absence";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Every absence touching the window, earliest first.</summary>
    public async Task<StaffingOutcome<IReadOnlyList<AbsenceView>>> ListAsync(
        Guid userId, Guid personId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        if (!await MayAsync(userId, personId, Directory, cancellationToken))
        {
            return new StaffingOutcome<IReadOnlyList<AbsenceView>>.Forbidden();
        }

        if (!await IsMemberAsync(personId, cancellationToken))
        {
            return new StaffingOutcome<IReadOnlyList<AbsenceView>>.Missing();
        }

        var window = StaffingWindow.Of(from, to, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
        var rows = await db.Set<AbsenceRow>().AsNoTracking()
            .Where(row => row.PersonId == personId && row.StartsOn <= window.To && row.EndsOn >= window.From)
            .OrderBy(row => row.StartsOn).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        return new StaffingOutcome<IReadOnlyList<AbsenceView>>.Written([.. rows.Select(StaffingViews.Absence)]);
    }

    public async Task<StaffingOutcome<AbsenceView>> CreateAsync(
        Guid userId, Guid personId, AbsenceBody body, CancellationToken cancellationToken)
    {
        if (!await MayAsync(userId, personId, OnBehalf, cancellationToken))
        {
            return new StaffingOutcome<AbsenceView>.Forbidden();
        }

        if (!await IsMemberAsync(personId, cancellationToken))
        {
            return new StaffingOutcome<AbsenceView>.Missing();
        }

        var (edit, refusal) = AbsenceEdit.Validate(body);
        if (edit is null)
        {
            return new StaffingOutcome<AbsenceView>.Invalid(refusal!.Value.Field, refusal.Value.Message);
        }

        var row = AbsenceRow.Record(ids.NewId(), CompanyId, personId, edit, userId, time.GetUtcNow());
        db.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return new StaffingOutcome<AbsenceView>.Written(StaffingViews.Absence(row));
    }

    /// <summary>No membership check: a removed member's absence can still be taken off.</summary>
    public async Task<StaffingOutcome<Guid>> DeleteAsync(
        Guid userId, Guid personId, Guid absenceId, CancellationToken cancellationToken)
    {
        if (!await MayAsync(userId, personId, OnBehalf, cancellationToken))
        {
            return new StaffingOutcome<Guid>.Forbidden();
        }

        var row = await db.Set<AbsenceRow>()
            .SingleOrDefaultAsync(absence => absence.PersonId == personId && absence.Id == absenceId, cancellationToken);
        if (row is null)
        {
            return new StaffingOutcome<Guid>.Missing();
        }

        db.Remove(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StaffingOutcome<Guid>.Stale("absence");
        }

        return new StaffingOutcome<Guid>.Removed();
    }

    private async Task<bool> MayAsync(Guid userId, Guid personId, string otherwise, CancellationToken cancellationToken) =>
        personId == userId || await access.CanDoInCompanyAsync(userId, otherwise, cancellationToken);

    private async Task<bool> IsMemberAsync(Guid personId, CancellationToken cancellationToken) =>
        (await people.MembersOfAsync(CompanyId, cancellationToken)).Any(member => member.Id == personId);
}
