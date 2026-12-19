using Microsoft.Extensions.DependencyInjection;
using Tcms.Billing;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// The statements this module reads <c>time</c> and the tracker with (plan 032 D7). Two of them have no route until the invoices are
/// ported, so they are asked directly: what a draft may offer, and what is waiting on approval.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class BillingFactsTests : DotnetOnlyTest
{
    private static readonly DateOnly From = new(2026, 6, 1);
    private static readonly DateOnly To = new(2026, 6, 15);

    private Guid company;
    private Guid project;
    private Guid client;
    private Guid worker;
    private Guid waiting;
    private Guid issue;
    private Guid billed;
    private Guid unbilled;

    [SetUp]
    public async Task SeedTheHoursAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "FACT", "Facts Project", Cancellation);
        client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        worker = await Seed.TrackerMemberAsync(company, "Wim Worker", Cancellation);
        waiting = await Seed.TrackerMemberAsync(company, "Wanda Waiting", Cancellation);
        issue = await Seed.TimeIssueFactAsync(company, project, new TimeIssueRow("FACT-1", "Checkout fails"), Cancellation);
        var approved = await Seed.TimesheetPeriodAsync(
            company,
            new BillingPeriodRow(worker, From, To, "APPROVED")
            {
                DecidedAt = new DateTimeOffset(2026, 6, 16, 9, 0, 0, TimeSpan.Zero),
                DecidedBy = worker,
            },
            Cancellation);
        billed = await EntryAsync(approved, worker, new DateOnly(2026, 6, 2), 3);
        unbilled = await EntryAsync(approved, worker, new DateOnly(2026, 6, 3), 4);
        var open = await Seed.TimesheetPeriodAsync(company, new BillingPeriodRow(waiting, From, To, "OPEN"), Cancellation);
        await EntryAsync(open, waiting, new DateOnly(2026, 6, 4), 2);
        await EntryAsync(open, waiting, new DateOnly(2026, 6, 5), 1);
    }

    [Test]
    public async Task Should_OfferOnlyUnbilledApprovedHours_When_ADraftAsks()
    {
        await BillAsync(billed);

        var draftable = await FactsAsync(facts => facts.DraftableOnAsync([project], From, To, Cancellation));

        Assert.That(draftable.Select(entry => (entry.TimeEntryId, entry.Hours)), Is.EqualTo(new[] { (unbilled, 4m) }));
    }

    [Test]
    public async Task Should_StillCountBilledHours_When_ABudgetAsks()
    {
        await BillAsync(billed);

        var hours = await FactsAsync(facts => facts.ApprovedHoursOnAsync([project], Cancellation));

        Assert.That(hours[project], Is.EqualTo(7m));
    }

    [Test]
    public async Task Should_SumThePendingHoursByPerson_When_TheirPeriodIsNotApproved()
    {
        var unapproved = await FactsAsync(facts => facts.UnapprovedOnAsync([project], From, To, Cancellation));

        Assert.That(unapproved, Is.EqualTo(new[] { new PersonHours(waiting, 3m) }));
    }

    [Test]
    public async Task Should_AnswerNothing_When_NoProjectOrIssueIsAsked()
    {
        var entries = await FactsAsync(facts => facts.ApprovedOnAsync([], Cancellation));
        var draftable = await FactsAsync(facts => facts.DraftableOnAsync([], From, To, Cancellation));
        var unapproved = await FactsAsync(facts => facts.UnapprovedOnAsync([], From, To, Cancellation));
        var hours = await FactsAsync(facts => facts.ApprovedHoursOnAsync([], Cancellation));
        var subjects = await SubjectsAsync([]);

        Assert.Multiple(() =>
        {
            Assert.That(entries, Is.Empty);
            Assert.That(draftable, Is.Empty);
            Assert.That(unapproved, Is.Empty);
            Assert.That(hours, Is.Empty);
            Assert.That(subjects, Is.Empty);
        });
    }

    [Test]
    public async Task Should_NameTheIssueAsItsKeyAndTitle_When_ItsSubjectIsAsked()
    {
        var subjects = await SubjectsAsync([issue, Ids.NewId()]);

        Assert.That(subjects.Values, Is.EqualTo(new[] { new IssueSubject(issue, "FACT-1", "Checkout fails") }));
    }

    private Task<Guid> EntryAsync(Guid period, Guid person, DateOnly spentOn, decimal hours) =>
        Seed.IssueEntryAsync(company, new BillingEntryRow(period, person, spentOn, hours), project, issue, Cancellation);

    /// <summary>Puts <paramref name="timeEntryId"/> on an invoice line, as issuing one will.</summary>
    private async Task BillAsync(Guid timeEntryId)
    {
        var invoice = Ids.NewId();
        var line = Ids.NewId();
        await using var session = await SqlSession.SuperuserAsync(Connections, Cancellation);
        await session.ExecuteAsync(
            """
            INSERT INTO invoice (id, company_id, client_id, period_start, period_end, currency)
            VALUES (@invoice, @company, @client, DATE '2026-06-01', DATE '2026-06-15', 'EUR')
            """,
            Cancellation,
            ("invoice", invoice), ("company", company), ("client", client));
        await session.ExecuteAsync(
            """
            INSERT INTO invoice_line (id, company_id, invoice_id, project_id, scope, applies_to, hours, rate_applied, amount)
            VALUES (@line, @company, @invoice, @project, 'ALL_ROLES', 'All roles', 3, 100, 300)
            """,
            Cancellation,
            ("line", line), ("company", company), ("invoice", invoice), ("project", project));
        await session.ExecuteAsync(
            """
            INSERT INTO invoice_line_entry (id, company_id, invoice_line_id, time_entry_id, spent_on, hours,
                                            person_name, approved_at, approved_by)
            VALUES (@id, @company, @line, @entry, DATE '2026-06-02', 3, 'Wim Worker', now(), 'Wim Worker')
            """,
            Cancellation,
            ("id", Ids.NewId()), ("company", company), ("line", line), ("entry", timeEntryId));
    }

    private async Task<T> FactsAsync<T>(Func<ApprovedTimeFacts, Task<T>> read)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        return await read(scope.ServiceProvider.GetRequiredService<ApprovedTimeFacts>());
    }

    private async Task<IReadOnlyDictionary<Guid, IssueSubject>> SubjectsAsync(Guid[] issueIds)
    {
        await using var scope = App.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(company);
        return await scope.ServiceProvider.GetRequiredService<IssueSubjectFacts>().ByIdsAsync(issueIds, Cancellation);
    }
}
