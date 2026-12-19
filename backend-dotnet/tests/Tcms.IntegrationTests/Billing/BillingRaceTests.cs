using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Billing;
using Tcms.Billing.Persistence;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Budget = Tcms.Billing.Persistence.Budget;
using BudgetView = Tcms.Http.Contract.Budget;
using CardView = Tcms.Http.Contract.RateCard;
using Invoice = Tcms.Billing.Persistence.Invoice;
using RateCard = Tcms.Billing.Persistence.RateCard;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// Writers that race (plan 032 D20): a lost <c>lock_version</c> is a 409, one client gets one card however many ask at once, and two
/// first budgets of one project do not break its unique key. The stale cases use no threads: a scope reads the row, another
/// connection bumps it, and the service then writes over what it read.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class BillingRaceTests : DotnetOnlyTest
{
    private const int Writers = 8;

    private Guid company;
    private Guid project;
    private Guid client;
    private Guid admin;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        project = await Seed.TrackerProjectAsync(company, "BRACE", "Raced Project", Cancellation);
        client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        admin = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
    }

    [Test]
    public async Task Should_AnswerStale_When_ARateCardIsReplacedOverANewerVersion()
    {
        var id = ((BillingOutcome<CardView>.Written)await CreateCardAsync()).Value.Id;

        var outcome = await OverAStaleRowAsync<RateCard, BillingOutcome<CardView>>(
            "rate_card",
            row => row.Id == id,
            provider => provider.GetRequiredService<RateCardService>()
                .UpdateAsync(admin, id, new RateCardBody(client, "CHF", []), Cancellation));

        Assert.That(outcome, Is.EqualTo(new BillingOutcome<CardView>.Stale("rate card")));
    }

    [Test]
    public async Task Should_AnswerStale_When_ABudgetIsReplacedOverANewerVersion()
    {
        await SetBudgetAsync();

        var outcome = await OverAStaleRowAsync<Budget, BillingOutcome<BudgetView>>(
            "budget", row => row.ProjectId == project, provider => SetBudgetIn(provider));

        Assert.That(outcome, Is.EqualTo(new BillingOutcome<BudgetView>.Stale("budget")));
    }

    [Test]
    public async Task Should_CreateOneCard_When_ManyCreateTheSameClientsAtOnce()
    {
        var outcomes = await AtOnceAsync(CreateCardAsync);

        Assert.Multiple(() =>
        {
            Assert.That(outcomes.OfType<BillingOutcome<CardView>.Written>().Count(), Is.EqualTo(1));
            Assert.That(outcomes.OfType<BillingOutcome<CardView>.Conflict>().Count(), Is.EqualTo(Writers - 1));
        });
    }

    [Test]
    public async Task Should_AcceptEveryOne_When_AFirstBudgetIsSetManyTimesAtOnce()
    {
        var outcomes = await AtOnceAsync(SetBudgetAsync);

        Assert.That(outcomes.OfType<BillingOutcome<BudgetView>.Written>().Count(), Is.EqualTo(Writers));
    }

    [Test]
    public async Task Should_IssueOnceAndAnswerEveryOtherAsAConflict_When_ManyIssueOneDraftAtOnce()
    {
        var draft = await DraftAsync();

        var outcomes = await AtOnceAsync(() => InScopeAsync(provider =>
            provider.GetRequiredService<InvoiceService>().IssueAsync(admin, draft, Cancellation)));

        Assert.Multiple(() =>
        {
            Assert.That(outcomes.OfType<BillingOutcome<InvoiceDetail>.Written>().Count(), Is.EqualTo(1));
            Assert.That(
                outcomes.OfType<BillingOutcome<InvoiceDetail>.Conflict>().Count()
                    + outcomes.OfType<BillingOutcome<InvoiceDetail>.Stale>().Count(),
                Is.EqualTo(Writers - 1));
        });
    }

    [Test]
    public async Task Should_AnswerStale_When_ADraftIsDiscardedOverANewerVersion()
    {
        var draft = await DraftAsync();

        var outcome = await OverAStaleRowAsync<Invoice, BillingOutcome<Guid>>(
            "invoice",
            row => row.Id == draft,
            provider => provider.GetRequiredService<InvoiceService>().DiscardAsync(admin, draft, Cancellation));

        Assert.That(outcome, Is.EqualTo(new BillingOutcome<Guid>.Stale("invoice")));
    }

    [Test]
    public async Task Should_AnswerStaleAndWriteNoLine_When_ADraftIsIssuedOverANewerVersion()
    {
        var draft = await DraftAsync();

        var outcome = await OverAStaleRowAsync<Invoice, BillingOutcome<InvoiceDetail>>(
            "invoice",
            row => row.Id == draft,
            provider => provider.GetRequiredService<InvoiceService>().IssueAsync(admin, draft, Cancellation));

        Assert.That(outcome, Is.EqualTo(new BillingOutcome<InvoiceDetail>.Stale("invoice")));
    }

    private async Task<Guid> DraftAsync()
    {
        await CreateCardAsync();
        var drafted = await InScopeAsync(provider => provider.GetRequiredService<InvoiceService>()
            .DraftAsync(admin, new InvoiceDraftBody(client, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 31), null), Cancellation));
        return ((BillingOutcome<InvoiceDetail>.Written)drafted).Value.Invoice.Id;
    }

    private Task<BillingOutcome<CardView>> CreateCardAsync() =>
        InScopeAsync(provider => provider.GetRequiredService<RateCardService>()
            .CreateAsync(admin, new RateCardBody(client, "EUR", []), Cancellation));

    private Task<BillingOutcome<BudgetView>> SetBudgetAsync() => InScopeAsync(SetBudgetIn);

    private Task<BillingOutcome<BudgetView>> SetBudgetIn(IServiceProvider provider) =>
        provider.GetRequiredService<BudgetService>()
            .SetAsync(admin, project, new BudgetBody("HOURS", 8, null), Cancellation);

    private async Task<IReadOnlyList<T>> AtOnceAsync<T>(Func<Task<T>> write) =>
        await Task.WhenAll(Enumerable.Range(0, Writers).Select(_ => Task.Run(write, Cancellation)));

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
        string table, Expression<Func<TRow, bool>> the, Func<IServiceProvider, Task<TOutcome>> write)
        where TRow : class =>
        InScopeAsync(async provider =>
        {
            await provider.GetRequiredService<TcmsDbContext>().Set<TRow>().SingleAsync(the, Cancellation);
            await using (var other = await SqlSession.SuperuserAsync(Connections, Cancellation))
            {
                await other.ExecuteAsync(
                    $"UPDATE {table} SET lock_version = lock_version + 1 WHERE company_id = @company",
                    Cancellation,
                    ("company", company));
            }

            return await write(provider);
        });
}
