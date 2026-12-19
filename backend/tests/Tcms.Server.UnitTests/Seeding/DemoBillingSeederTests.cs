using NSubstitute;
using Tcms.Billing;
using Tcms.Crm;
using Tcms.Http.Contract;
using Tcms.Server.Seeding;
using Tcms.Time;
using Tcms.Tracker;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoBillingSeederTests
{
    private static readonly string[] Names = ["Acme Retail", "Bergstrom Health", "Kessler Clinic"];

    private IClientService clients = null!;
    private IProjectClientService projectClients = null!;
    private IRateCardService rateCards = null!;
    private IBudgetService budgets = null!;
    private IExpenseService expenses = null!;
    private IInvoiceService invoices = null!;
    private DemoSeedReport report = null!;
    private DemoBillingSeeder seeder = null!;

    [SetUp]
    public void SetUp()
    {
        clients = Substitute.For<IClientService>();
        projectClients = Substitute.For<IProjectClientService>();
        rateCards = Substitute.For<IRateCardService>();
        budgets = Substitute.For<IBudgetService>();
        expenses = Substitute.For<IExpenseService>();
        invoices = Substitute.For<IInvoiceService>();
        report = new DemoSeedReport();
        var timesheets = Substitute.For<ITimesheetService>();
        timesheets.CurrentAsync(default, default, default).ReturnsForAnyArgs(new TimeOutcome<TimesheetPeriod>.Forbidden());
        seeder = new DemoBillingSeeder(
            clients,
            projectClients,
            Substitute.For<IIssueFactProjection>(),
            new DemoTimeSeeder(Substitute.For<ITimeEntryService>(), timesheets, Fixed.MidDecember),
            rateCards,
            budgets,
            expenses,
            invoices,
            Fixed.MidDecember);

        Listed(Client(0, 0, 0), Client(1, 0, 0), Client(2, 0, 0));
        Attached(slot: null);
        rateCards.ListAsync(default, default).ReturnsForAnyArgs(new BillingOutcome<IReadOnlyList<RateCardSlot>>.Written([]));
        rateCards.CreateAsync(default, default!, default)
            .ReturnsForAnyArgs(new BillingOutcome<RateCard>.Written(Views.Of<RateCard>(new { })));
        budgets.SetAsync(default, default, default!, default)
            .ReturnsForAnyArgs(new BillingOutcome<Budget>.Written(Views.Of<Budget>(new { })));
        expenses.ListAsync(default, default, default, default, default)
            .ReturnsForAnyArgs(new BillingOutcome<IReadOnlyList<Expense>>.Written([]));
        expenses.RecordAsync(default, default!, default)
            .ReturnsForAnyArgs(new BillingOutcome<Expense>.Written(Views.Of<Expense>(new { })));
        invoices.ListAsync(default, default, default, default)
            .ReturnsForAnyArgs(new BillingOutcome<IReadOnlyList<Invoice>>.Written([]));
        invoices.DraftAsync(default, default!, default).ReturnsForAnyArgs(Detail("DRAFT"));
        invoices.IssueAsync(default, default, default).ReturnsForAnyArgs(Detail("ISSUED"));
    }

    [Test]
    public async Task Should_CreateOnlyTheMissingClients_When_SomeExist()
    {
        clients.ListAsync(default, default, default, default).ReturnsForAnyArgs(
            Page(Client(0, 0, 1)), Page(Client(0, 0, 1), Client(1, 0, 1), Client(2, 0, 1)));

        await SeedAsync();

        await clients.ReceivedWithAnyArgs(2).CreateAsync(default, default!, default);
        await clients.DidNotReceive().CreateAsync(
            Arg.Any<Guid>(), Arg.Is<ClientBody>(body => body.Name == Names[0]), Arg.Any<CancellationToken>());
        await clients.DidNotReceiveWithAnyArgs().AddContactAsync(default, default, default!, default);
    }

    [Test]
    public async Task Should_GiveAContactAtTheClientsDomain_When_AClientHasNone()
    {
        await SeedAsync();

        await clients.Received(1).AddContactAsync(
            Ids.Of("admin"),
            Ids.Of(Names[0]),
            new ClientContactBody("Accounts payable", "Finance", "invoices@acmeretail.test", null),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Should_SeedNothing_When_AClientIsMissing()
    {
        Listed(Client(0, 0, 1));

        await SeedAsync();

        Assert.That(report.Render(), Does.Contain("expected 3 demo clients and found 1"));
        await rateCards.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
    }

    [Test]
    public async Task Should_AttachTheProjectAndIssueAnInvoice_When_ItTakesTheFirstClient()
    {
        await SeedAsync();

        await projectClients.Received(1).AttachAsync(
            Ids.Of("admin"), Fixed.Project, Ids.Of(Names[0]), Arg.Any<CancellationToken>());
        await rateCards.Received(1).CreateAsync(
            Ids.Of("admin"),
            Arg.Is<RateCardBody>(card => card.Currency == "EUR" && card.Entries != null && card.Entries.Count == 3),
            Arg.Any<CancellationToken>());
        await budgets.Received(1).SetAsync(
            Ids.Of("admin"), Fixed.Project, new BudgetBody("MONEY", 40000, "EUR"), Arg.Any<CancellationToken>());
        await invoices.Received(1).DraftAsync(
            Ids.Of("admin"),
            new InvoiceDraftBody(Ids.Of(Names[0]), new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), null),
            Arg.Any<CancellationToken>());
        await invoices.Received(1).IssueAsync(Ids.Of("admin"), Ids.Of("invoice"), Arg.Any<CancellationToken>());
        Assert.That(report.Render(), Does.Contain("billing — Acme Retail · EUR card"));
    }

    [Test]
    public async Task Should_LeaveTheInvoiceADraft_When_ItIsTheSecondClients()
    {
        Attached(slot: 1);

        await SeedAsync();

        await projectClients.DidNotReceiveWithAnyArgs().AttachAsync(default, default, default, default);
        await budgets.Received(1).SetAsync(
            Ids.Of("admin"), Fixed.Project, new BudgetBody("HOURS", 200, null), Arg.Any<CancellationToken>());
        await invoices.ReceivedWithAnyArgs(1).DraftAsync(default, default!, default);
        await invoices.DidNotReceiveWithAnyArgs().IssueAsync(default, default, default);
    }

    [Test]
    public async Task Should_WriteNoMoney_When_TheClientHasNoCard()
    {
        Attached(slot: 2);

        await SeedAsync();

        await rateCards.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
        await budgets.DidNotReceiveWithAnyArgs().SetAsync(default, default, default!, default);
        await expenses.DidNotReceiveWithAnyArgs().RecordAsync(default, default!, default);
        await invoices.DidNotReceiveWithAnyArgs().DraftAsync(default, default!, default);
        Assert.That(report.Render(), Does.Contain("Kessler Clinic · no rate card, deliberately"));
    }

    [Test]
    public async Task Should_TakeNoClient_When_EveryClientHasAProject()
    {
        Listed(Client(0, 1, 1), Client(1, 1, 1), Client(2, 1, 1));

        await SeedAsync();

        Assert.That(report.Render(), Does.Contain("billing — no client"));
    }

    [Test]
    public async Task Should_WriteNothingTwice_When_TheCardExpenseAndInvoiceAlreadyExist()
    {
        rateCards.ListAsync(default, default).ReturnsForAnyArgs(new BillingOutcome<IReadOnlyList<RateCardSlot>>.Written(
            [Views.Of<RateCardSlot>(new { client = new { id = Ids.Of(Names[0]) }, card = new { } })]));
        expenses.ListAsync(default, default, default, default, default).ReturnsForAnyArgs(
            new BillingOutcome<IReadOnlyList<Expense>>.Written([Views.Of<Expense>(new { })]));
        invoices.ListAsync(default, default, default, default).ReturnsForAnyArgs(
            new BillingOutcome<IReadOnlyList<Invoice>>.Written([Views.Of<Invoice>(new { })]));

        await SeedAsync();

        await rateCards.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
        await expenses.DidNotReceiveWithAnyArgs().RecordAsync(default, default!, default);
        await invoices.DidNotReceiveWithAnyArgs().DraftAsync(default, default!, default);
    }

    [Test]
    public async Task Should_NoteEveryRefusal_When_TheServicesRefuse()
    {
        rateCards.CreateAsync(default, default!, default).ReturnsForAnyArgs(new BillingOutcome<RateCard>.Forbidden());
        budgets.SetAsync(default, default, default!, default).ReturnsForAnyArgs(new BillingOutcome<Budget>.Forbidden());
        expenses.RecordAsync(default, default!, default).ReturnsForAnyArgs(new BillingOutcome<Expense>.Forbidden());
        invoices.DraftAsync(default, default!, default).ReturnsForAnyArgs(new BillingOutcome<InvoiceDetail>.Forbidden());

        await SeedAsync();

        Assert.That(
            report.Render(),
            Does.Contain("the rate card for Acme Retail was refused")
                .And.Contain("the demo budget was refused")
                .And.Contain("the demo expense was refused")
                .And.Contain("the demo invoice for Acme Retail was refused"));
    }

    [Test]
    public async Task Should_Note_When_TheInvoiceCannotBeIssued()
    {
        invoices.IssueAsync(default, default, default).ReturnsForAnyArgs(Detail("DRAFT"));

        await SeedAsync();

        Assert.That(report.Render(), Does.Contain("could not be issued"));
    }

    private static Client Client(int slot, int projects, int contacts) => Views.Of<Client>(
        new { id = Ids.Of(Names[slot]), name = Names[slot], projectCount = projects, contactCount = contacts });

    private static CrmOutcome<IReadOnlyList<Client>> Page(params Client[] found) =>
        new CrmOutcome<IReadOnlyList<Client>>.Written(found);

    private static BillingOutcome<InvoiceDetail> Detail(string status) => new BillingOutcome<InvoiceDetail>.Written(
        Views.Of<InvoiceDetail>(new { invoice = new { id = Ids.Of("invoice"), status } }));

    private void Listed(params Client[] found) =>
        clients.ListAsync(default, default, default, default).ReturnsForAnyArgs(Page(found));

    private void Attached(int? slot) =>
        clients.ReadAsync(default, default, default).ReturnsForAnyArgs(call =>
        {
            var id = call.ArgAt<Guid>(1);
            object[] projects = slot is { } held && id == Ids.Of(Names[held]) ? [new { id = Fixed.Project }] : [];
            return new CrmOutcome<ClientDetail>.Written(Views.Of<ClientDetail>(new { projects }));
        });

    private Task SeedAsync() =>
        seeder.SeedAsync(Fixed.Cast, Fixed.Project, ["WEB-1"], report, "label", CancellationToken.None);
}
