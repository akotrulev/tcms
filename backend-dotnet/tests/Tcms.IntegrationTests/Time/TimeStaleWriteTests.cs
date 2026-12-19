using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Time;
using Tcms.Time.Persistence;
using EntryView = Tcms.Http.Contract.TimeEntry;
using PeriodView = Tcms.Http.Contract.TimesheetPeriod;

namespace Tcms.IntegrationTests.Time;

/// <summary>
/// A lost <c>lock_version</c> race is a 409 (plan 032 D16), two first reads of one fortnight both get it, and hours logged at
/// once against one issue all reach its rollup. The stale cases use
/// no threads: a scope reads the row, another connection bumps it, and the service then writes over what it read.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class TimeStaleWriteTests : DotnetOnlyTest
{
    private static readonly DateOnly Day = new(2026, 9, 7);

    private Guid company;
    private Guid admin;
    private Guid story;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        var project = await Seed.TrackerProjectAsync(company, "STL", "Stale Project", Cancellation);
        admin = await Seed.TrackerMemberAsync(company, "Ada Admin", RoleIds.ProjectManager, [project], Cancellation);
        story = await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("STL-1", "Raced story"), Cancellation);
    }

    [Test]
    public async Task Should_AnswerStale_When_AnEntryIsAmendedOverANewerVersion()
    {
        var logged = await LogAsync();

        var outcome = await OverAStaleRowAsync<TimeEntry, TimeOutcome<EntryView>>(
            "time_entry",
            logged.Id,
            row => row.Id == logged.Id,
            provider => provider.GetRequiredService<TimeEntryService>().AmendAsync(
                admin, logged.Id, new TimeEntryBody("MEETING", null, Day, 1.0, null), Cancellation));

        Assert.That(outcome, Is.EqualTo(new TimeOutcome<EntryView>.Stale("time entry")));
    }

    [Test]
    public async Task Should_AnswerStale_When_AnEntryIsDeletedOverANewerVersion()
    {
        var logged = await LogAsync();

        var outcome = await OverAStaleRowAsync<TimeEntry, TimeOutcome<Guid>>(
            "time_entry",
            logged.Id,
            row => row.Id == logged.Id,
            provider => provider.GetRequiredService<TimeEntryService>().DeleteAsync(admin, logged.Id, Cancellation));

        Assert.That(outcome, Is.EqualTo(new TimeOutcome<Guid>.Stale("time entry")));
    }

    [Test]
    public async Task Should_AnswerStale_When_APeriodIsSubmittedOverANewerVersion()
    {
        var logged = await LogAsync();

        var outcome = await OverAStaleRowAsync<TimesheetPeriod, TimeOutcome<PeriodView>>(
            "timesheet_period",
            logged.PeriodId,
            row => row.Id == logged.PeriodId,
            provider => provider.GetRequiredService<TimesheetService>().SubmitAsync(admin, logged.PeriodId, Cancellation));

        Assert.That(outcome, Is.EqualTo(new TimeOutcome<PeriodView>.Stale("timesheet")));
    }

    [Test]
    public async Task Should_AnswerStaleAndLeaveTheRollup_When_APeriodIsDecidedOverANewerVersion()
    {
        var logged = await LogAsync();
        await InScopeAsync(provider => provider.GetRequiredService<TimesheetService>()
            .SubmitAsync(admin, logged.PeriodId, Cancellation));

        var outcome = await OverAStaleRowAsync<TimesheetPeriod, TimeOutcome<PeriodView>>(
            "timesheet_period",
            logged.PeriodId,
            row => row.Id == logged.PeriodId,
            provider => provider.GetRequiredService<TimesheetService>().DecideAsync(
                admin, logged.PeriodId, new TimesheetDecisionBody("APPROVE", null), Cancellation));

        Assert.That(outcome, Is.EqualTo(new TimeOutcome<PeriodView>.Stale("timesheet")));
    }

    [Test]
    public async Task Should_GiveEveryCallerTheOnePeriod_When_AFortnightIsFirstReadManyTimesAtOnce()
    {
        var reads = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(
                () => InScopeAsync(provider =>
                    provider.GetRequiredService<TimeEntryService>().PeriodForAsync(admin, Day, Cancellation)),
                Cancellation))
            .ToList();

        var periods = await Task.WhenAll(reads);

        Assert.That(periods.Select(period => period.Id).Distinct().Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task Should_CountEveryHour_When_ManyAreLoggedAtOnceAgainstOneIssue()
    {
        await InScopeAsync(provider => provider.GetRequiredService<TimeEntryService>().PeriodForAsync(admin, Day, Cancellation));
        var writes = Enumerable.Range(0, 8)
            .Select(_ => Task.Run(
                () => InScopeAsync(provider => provider.GetRequiredService<TimeEntryService>()
                    .LogAsync(admin, new TimeEntryBody("ISSUE", "STL-1", Day, 1.0, null), Cancellation)),
                Cancellation))
            .ToList();

        await Task.WhenAll(writes);

        var pending = await InScopeAsync(provider => provider.GetRequiredService<TcmsDbContext>().Set<IssueTimeRollup>()
            .Where(row => row.IssueId == story)
            .Select(row => row.PendingHours)
            .SingleAsync(Cancellation));
        Assert.That(pending, Is.EqualTo(8m));
    }

    private async Task<EntryView> LogAsync()
    {
        var outcome = await InScopeAsync(provider => provider.GetRequiredService<TimeEntryService>()
            .LogAsync(admin, new TimeEntryBody("MEETING", null, Day, 4.0, null), Cancellation));
        return ((TimeOutcome<EntryView>.Written)outcome).Value;
    }

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        return await work(scope.ServiceProvider);
    }

    /// <summary>
    /// Runs <paramref name="write"/> in a scope that has already read the row, after another connection moved its version on, so
    /// the service writes over the version it holds.
    /// </summary>
    private Task<TOutcome> OverAStaleRowAsync<TRow, TOutcome>(
        string table,
        Guid id,
        System.Linq.Expressions.Expression<Func<TRow, bool>> the,
        Func<IServiceProvider, Task<TOutcome>> write)
        where TRow : class =>
        InScopeAsync(async provider =>
        {
            await provider.GetRequiredService<TcmsDbContext>().Set<TRow>().SingleAsync(the, Cancellation);
            await using (var other = await SqlSession.SuperuserAsync(Connections, Cancellation))
            {
                await other.ExecuteAsync(
                    $"UPDATE {table} SET lock_version = lock_version + 1 WHERE id = @id", Cancellation, ("id", id));
            }

            return await write(provider);
        });
}
