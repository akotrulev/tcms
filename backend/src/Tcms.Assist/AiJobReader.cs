using Microsoft.EntityFrameworkCore;
using Tcms.Assist.Persistence;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AiJobRow = Tcms.Assist.Persistence.AiJob;
using AiJobView = Tcms.Http.Contract.AiJob;

namespace Tcms.Assist;

/// <summary>The AI work list and one job of it, each rendered with its shown state. Writes nothing.</summary>
internal sealed class AiJobReader(TcmsDbContext db, IPeopleDirectory people, ICompanyContext companyContext, TimeProvider time)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;

    public async Task<AiJobPage> ListAsync(
        Guid projectId, AiJobState? state, string? kind, Guid? subjectId, int? page, int? size,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var hold = await HoldAsync(projectId, now, cancellationToken);
        var (number, length) = PageOf(page, size);
        var matching = db.Set<AiJobRow>().AsNoTracking().Where(job => job.ProjectId == projectId);
        if (state is { } wanted)
        {
            matching = matching.Where(AiJobStates.Reading(wanted, hold, now));
        }

        if (kind is not null)
        {
            matching = matching.Where(job => job.Kind == kind);
        }

        if (subjectId is { } subject)
        {
            matching = matching.Where(job => job.SubjectId == subject);
        }

        var total = await matching.CountAsync(cancellationToken);
        var rows = await matching
            .OrderByDescending(job => job.CreatedAt)
            .ThenByDescending(job => job.Id)
            .Skip((int)Math.Min((long)number * length, int.MaxValue))
            .Take(length)
            .ToListAsync(cancellationToken);
        return new AiJobPage(await ViewsAsync(rows, hold, now, cancellationToken), number, length, total);
    }

    /// <returns>Null when the project has no such job.</returns>
    public async Task<AiJobView?> FindAsync(Guid projectId, Guid jobId, CancellationToken cancellationToken)
    {
        var row = await db.Set<AiJobRow>().AsNoTracking()
            .SingleOrDefaultAsync(job => job.Id == jobId && job.ProjectId == projectId, cancellationToken);
        return row is null ? null : await ViewOfAsync(row, cancellationToken);
    }

    public async Task<AiJobView> ViewOfAsync(AiJobRow row, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var hold = await HoldAsync(row.ProjectId, now, cancellationToken);
        return (await ViewsAsync([row], hold, now, cancellationToken))[0];
    }

    /// <summary>A negative page reads as the first and a non-positive size as the default; a size past the maximum is capped.</summary>
    internal static (int Page, int Size) PageOf(int? page, int? size) =>
        (Math.Max(page ?? 0, 0), size is { } wanted && wanted > 0 ? Math.Min(wanted, MaxPageSize) : DefaultPageSize);

    private async Task<AiJobWaitingReason?> HoldAsync(Guid projectId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var agent = await db.Set<Persistence.ServerAgent>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.ProjectId == projectId, cancellationToken);
        return AiJobStates.HoldOf(agent, await db.ServerAgentTokensAsync(projectId, now, cancellationToken));
    }

    private async Task<IReadOnlyList<AiJobView>> ViewsAsync(
        IReadOnlyList<AiJobRow> rows, AiJobWaitingReason? hold, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        Guid[] named = [.. rows.SelectMany(row => new[] { row.RequestedBy, row.PaidBy }).OfType<Guid>().Distinct()];
        var refs = await people.ResolveAsync(companyId, named, cancellationToken);
        return [.. rows.Select(row => Render(row, AiJobStates.Of(row, hold, now), refs))];
    }

    private static AiJobView Render(
        AiJobRow row, (AiJobState State, AiJobWaitingReason? Reason) shown, IReadOnlyDictionary<Guid, UserRef> refs) =>
        new(
            Instant(row.CreatedAt),
            row.Status == AiJobStatus.Running && shown.State == AiJobState.FAILED ? AiJobRules.LeaseExpired : row.ErrorCode,
            row.FinishedAt is { } finished ? Instant(finished) : null,
            row.Id,
            row.InputTokens,
            row.Kind,
            row.Model,
            row.OutputTokens,
            row.PaidBy is { } paidBy ? refs.GetValueOrDefault(paidBy) : null,
            row.Payer is { } payer ? ContractEnum.Parse<AiJobPayer>(payer) : null,
            row.Provider,
            row.RequestedBy is { } requestedBy ? refs.GetValueOrDefault(requestedBy) : null,
            row.StartedAt is { } started ? Instant(started) : null,
            shown.State,
            row.SubjectId,
            row.SubjectKey,
            row.Summary,
            row.Title,
            shown.Reason);

    private static DateTimeOffset Instant(DateTime stored) => new(DateTime.SpecifyKind(stored, DateTimeKind.Utc));
}
