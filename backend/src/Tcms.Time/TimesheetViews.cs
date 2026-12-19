using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using EntryRow = Tcms.Time.Persistence.TimeEntry;
using EntryView = Tcms.Http.Contract.TimeEntry;
using PeriodRow = Tcms.Time.Persistence.TimesheetPeriod;
using PeriodView = Tcms.Http.Contract.TimesheetPeriod;

namespace Tcms.Time;

/// <summary>Periods and entries as the contract serves them, with a fixed number of queries however many periods there are.</summary>
internal sealed class TimesheetViews(TcmsDbContext db, IssueFacts issues, IPeopleDirectory people, ICompanyContext companyContext)
{
    public async Task<PeriodView> OfAsync(PeriodRow period, CancellationToken cancellationToken) =>
        (await OfAsync([period], cancellationToken))[0].View;

    /// <summary>Each period's view beside its entry rows, newest day first.</summary>
    public async Task<IReadOnlyList<(PeriodView View, IReadOnlyList<EntryRow> Entries)>> OfAsync(
        IReadOnlyList<PeriodRow> periods, CancellationToken cancellationToken)
    {
        if (periods.Count == 0)
        {
            return [];
        }

        Guid[] periodIds = [.. periods.Select(period => period.Id)];
        var entries = (await db.Set<EntryRow>().AsNoTracking()
                .Where(entry => periodIds.Contains(entry.PeriodId))
                .OrderByDescending(entry => entry.SpentOn).ThenBy(entry => entry.CreatedAt).ThenBy(entry => entry.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(entry => entry.PeriodId);
        Guid[] issueIds = [.. entries.SelectMany(period => period).Select(entry => entry.SubjectId).OfType<Guid>().Distinct()];
        var subjects = (await issues.ByIdsAsync(issueIds, cancellationToken)).ToDictionary(subject => subject.IssueId);
        Guid[] userIds =
        [
            .. periods.Select(period => period.PersonId)
                .Concat(periods.Select(period => period.DecidedBy).OfType<Guid>())
                .Distinct(),
        ];
        var names = await people.ResolveAsync(
            companyContext.CompanyId ?? throw new CompanyContextMissingException(), userIds, cancellationToken);

        return
        [
            .. periods.Select(period =>
            {
                IReadOnlyList<EntryRow> own = [.. entries[period.Id]];
                return (ViewOf(period, own, subjects, names), own);
            }),
        ];
    }

    public static EntryView EntryOf(EntryRow entry, IssueSubject? subject, bool editable) =>
        new(
            editable,
            (double)entry.Hours,
            entry.Id,
            entry.Note,
            entry.PeriodId,
            TimeWire.Day(entry.SpentOn),
            subject is null
                ? null
                : new Subject(
                    subject.IssueId,
                    subject.IssueKey,
                    subject.ProjectId,
                    subject.ProjectName,
                    subject.Title,
                    ContractEnum.Parse<SubjectTypeLevel>(subject.TypeLevel)),
            ContractEnum.Parse<TimeSubjectType>(entry.SubjectType));

    private static PeriodView ViewOf(
        PeriodRow period,
        IReadOnlyList<EntryRow> entries,
        IReadOnlyDictionary<Guid, IssueSubject> subjects,
        IReadOnlyDictionary<Guid, UserRef> names)
    {
        var editable = period.IsEditable();
        var logged = (double)entries.Sum(entry => entry.Hours);
        var state = ContractEnum.Parse<TimesheetState>(period.State);
        return new PeriodView(
            // Zero unless APPROVED, and carried apart from the logged hours (016 D-d).
            state == TimesheetState.APPROVED ? logged : 0d,
            TimeWire.Instant(period.DecidedAt),
            period.DecidedBy is { } decidedBy ? names.GetValueOrDefault(decidedBy)?.DisplayName : null,
            period.DecisionNote,
            editable,
            TimeWire.Day(period.EndsOn),
            [
                .. entries.Select(entry => EntryOf(
                    entry, entry.SubjectId is { } issueId ? subjects.GetValueOrDefault(issueId) : null, editable)),
            ],
            period.Id,
            logged,
            period.PersonId,
            names[period.PersonId].DisplayName,
            TimeWire.Day(period.StartsOn),
            state,
            TimeWire.Instant(period.SubmittedAt));
    }
}
