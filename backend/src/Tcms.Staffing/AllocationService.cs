using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AllocationRow = Tcms.Staffing.Persistence.Allocation;
using AllocationView = Tcms.Http.Contract.Allocation;

namespace Tcms.Staffing;

/// <summary>
/// Who is on a project — the Java <c>AllocationService</c>. One person has one bar per project at a time: an overlap is refused and
/// never merged (017 D-n). A project's view gives each person's total across the company and names no other project.
/// </summary>
internal sealed class AllocationService(
    TcmsDbContext db,
    ProjectScope scope,
    IPeopleDirectory people,
    CapacityReader capacity,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IAllocationService
{
    private const string Read = "staffing:read";
    private const string Allocate = "staffing:allocate";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<StaffingOutcome<ProjectStaffingView>> StaffingOfAsync(
        Guid userId, Guid projectId, DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        using var activity = StaffingTelemetry.Start(StaffingTelemetry.CapacityReadSpan, CompanyId, userId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        if (await RefusalAsync<ProjectStaffingView>(userId, projectId, Read, cancellationToken) is { } refusal)
        {
            return activity.Tag(refusal, "answered");
        }

        var window = StaffingWindow.Of(from, to, DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
        var rows = await db.Set<AllocationRow>().AsNoTracking()
            .Where(row => row.ProjectId == projectId && row.StartsOn <= window.To && row.EndsOn >= window.From)
            .OrderBy(row => row.StartsOn).ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        Guid[] personIds = [.. rows.Select(row => row.PersonId).Distinct()];
        var named = await people.ResolveAsync(CompanyId, personIds, cancellationToken);
        var windows = await capacity.WindowsForAsync(personIds, window, cancellationToken);
        var here = rows.ToLookup(row => row.PersonId);
        return activity.Tag(
            new StaffingOutcome<ProjectStaffingView>.Written(new ProjectStaffingView(
                [.. rows.Select(row => StaffingViews.Allocation(row, named[row.PersonId]))],
                StaffingViews.Day(window.From),
                [
                    .. personIds.Select(personId =>
                    {
                        var held = windows[personId];
                        return new ProjectStaffingPerson(
                            held.Profile is null ? null : decimal.ToDouble(held.Window.CapacityHours),
                            held.Window.OverAllocated,
                            Capacity.MeanPercentOf(
                                [.. here[personId].Select(CapacityReader.SpanOf)], window.From, window.To),
                            named[personId],
                            held.Window.AllocatedPercent);
                    }),
                ],
                StaffingViews.Day(window.To))),
            "answered");
    }

    public async Task<StaffingOutcome<AllocationView>> CreateAsync(
        Guid userId, Guid projectId, AllocationBody body, CancellationToken cancellationToken)
    {
        using var activity = Writing(userId, projectId);
        return activity.Tag(await CreateGatedAsync(userId, projectId, body, cancellationToken), "created");
    }

    public async Task<StaffingOutcome<AllocationView>> AmendAsync(
        Guid userId,
        Guid projectId,
        Guid allocationId,
        AllocationPatchBody patch,
        PatchBody sent,
        CancellationToken cancellationToken)
    {
        using var activity = Writing(userId, projectId);
        return activity.Tag(
            await AmendGatedAsync(userId, projectId, allocationId, patch, sent, cancellationToken), "amended");
    }

    public async Task<StaffingOutcome<Guid>> DeleteAsync(
        Guid userId, Guid projectId, Guid allocationId, CancellationToken cancellationToken)
    {
        using var activity = Writing(userId, projectId);
        return activity.Tag(await DeleteGatedAsync(userId, projectId, allocationId, cancellationToken), "removed");
    }

    private Activity? Writing(Guid userId, Guid projectId)
    {
        var activity = StaffingTelemetry.Start(StaffingTelemetry.AllocationWriteSpan, CompanyId, userId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        return activity;
    }

    private async Task<StaffingOutcome<AllocationView>> CreateGatedAsync(
        Guid userId, Guid projectId, AllocationBody body, CancellationToken cancellationToken)
    {
        if (await RefusalAsync<AllocationView>(userId, projectId, Allocate, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        if (body.PersonId is not { } personId)
        {
            return new StaffingOutcome<AllocationView>.Invalid("personId", "Say who is being allocated.");
        }

        var members = await people.MembersOfAsync(CompanyId, cancellationToken);
        if (members.SingleOrDefault(member => member.Id == personId) is not { } person)
        {
            return new StaffingOutcome<AllocationView>.Invalid("personId", "That account is not a present member of this company.");
        }

        var (terms, refused) = AllocationTerms.Validate(body.Percent ?? 0, body.StartsOn, body.EndsOn, body.Note);
        if (terms is null)
        {
            return new StaffingOutcome<AllocationView>.Invalid(refused!.Value.Field, refused.Value.Message);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await ClashAsync(projectId, personId, terms, Guid.Empty, cancellationToken) is { } clash)
        {
            return Overlaps(clash);
        }

        var row = AllocationRow.Of(ids.NewId(), CompanyId, projectId, personId, terms, userId, time.GetUtcNow());
        db.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new StaffingOutcome<AllocationView>.Written(StaffingViews.Allocation(row, person));
    }

    private async Task<StaffingOutcome<AllocationView>> AmendGatedAsync(
        Guid userId,
        Guid projectId,
        Guid allocationId,
        AllocationPatchBody patch,
        PatchBody sent,
        CancellationToken cancellationToken)
    {
        if (await RefusalAsync<AllocationView>(userId, projectId, Allocate, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await FindAsync(projectId, allocationId, cancellationToken) is not { } row)
        {
            return new StaffingOutcome<AllocationView>.Missing();
        }

        var merged = row.Terms().Patched(patch, sent);
        var (terms, refused) = AllocationTerms.Validate(merged.Percent, merged.StartsOn, merged.EndsOn, merged.Note);
        if (terms is null)
        {
            return new StaffingOutcome<AllocationView>.Invalid(refused!.Value.Field, refused.Value.Message);
        }

        if (await ClashAsync(projectId, row.PersonId, terms, row.Id, cancellationToken) is { } clash)
        {
            return Overlaps(clash);
        }

        row.Amend(terms, userId, time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new StaffingOutcome<AllocationView>.Stale("allocation");
        }

        await transaction.CommitAsync(cancellationToken);
        var named = await people.ResolveAsync(CompanyId, [row.PersonId], cancellationToken);
        return new StaffingOutcome<AllocationView>.Written(StaffingViews.Allocation(row, named[row.PersonId]));
    }

    private async Task<StaffingOutcome<Guid>> DeleteGatedAsync(
        Guid userId, Guid projectId, Guid allocationId, CancellationToken cancellationToken)
    {
        if (await RefusalAsync<Guid>(userId, projectId, Allocate, cancellationToken) is { } refusal)
        {
            return refusal;
        }

        if (await FindAsync(projectId, allocationId, cancellationToken) is not { } row)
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
            return new StaffingOutcome<Guid>.Stale("allocation");
        }

        return new StaffingOutcome<Guid>.Removed();
    }

    /// <summary>Through the project of the path: another project's allocation is not found here.</summary>
    private Task<AllocationRow?> FindAsync(Guid projectId, Guid allocationId, CancellationToken cancellationToken) =>
        db.Set<AllocationRow>()
            .SingleOrDefaultAsync(row => row.ProjectId == projectId && row.Id == allocationId, cancellationToken);

    /// <summary>
    /// The earliest allocation of this person on this project that shares a day with <paramref name="terms"/>. Takes the pair's lock
    /// first, inside the caller's transaction, so two writers cannot both find the days free.
    /// </summary>
    private async Task<AllocationRow?> ClashAsync(
        Guid projectId, Guid personId, AllocationTerms terms, Guid excludeId, CancellationToken cancellationToken)
    {
        await db.LockUntilCommitAsync($"allocation:{projectId:D}:{personId:D}", cancellationToken);

        // Java: backend/src/main/java/com/tcms/staffing/AllocationRepository.java:54
        return await db.Set<AllocationRow>().AsNoTracking()
            .Where(row => row.ProjectId == projectId && row.PersonId == personId && row.Id != excludeId
                && row.StartsOn <= terms.EndsOn && row.EndsOn >= terms.StartsOn)
            .OrderBy(row => row.StartsOn).ThenBy(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static StaffingOutcome<AllocationView>.Conflict Overlaps(AllocationRow clash)
    {
        StaffingTelemetry.AllocationConflicts.Add(1);
        return new StaffingOutcome<AllocationView>.Conflict(
            "Already allocated over those days",
            $"This person is already on this project from {clash.StartsOn:O} to {clash.EndsOn:O}. One person has one bar per "
            + "project, so change that allocation instead of adding a second one — merging them silently would change a number "
            + "somebody typed.");
    }

    private async Task<StaffingOutcome<T>?> RefusalAsync<T>(
        Guid userId, Guid projectId, string permission, CancellationToken cancellationToken) =>
        await scope.GateAsync(userId, projectId, permission, cancellationToken) switch
        {
            ProjectScope.Gate.Unreachable => new StaffingOutcome<T>.Missing(),
            ProjectScope.Gate.Denied => new StaffingOutcome<T>.Forbidden(),
            _ => null,
        };
}
