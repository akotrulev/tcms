using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// AC18, on a database of its own: the demo companies have fixed slugs, and <c>SeedDemoDataTests</c> needs a database
/// that does not hold them yet. Its own Postgres and host, and <see cref="FlowConsole"/> gives the verb its own writers,
/// so it shares nothing with a fixture running beside it.
/// </summary>
[TestFixture]
public sealed class ModulesDemoSeedTests : ModulesTest
{
    private const string Password = "tcms-demo-2026";

    private PostgresFixture? postgres;
    private TcmsAppFactory? host;
    private OperatorVerbRunner? runner;

    [OneTimeSetUp]
    public async Task StartAnEmptyInstance()
    {
        postgres = await PostgresFixture.StartAsync(NullLoggerFactory.Instance, Cancellation);
        host = new TcmsAppFactory(postgres.AppConnectionStringPooled);
        host.Start();
        runner = new OperatorVerbRunner(postgres);
    }

    [OneTimeTearDown]
    public async Task StopTheInstance()
    {
        runner?.Dispose();
        if (host is not null)
        {
            await host.DisposeAsync();
        }

        if (postgres is not null)
        {
            await postgres.DisposeAsync();
        }
    }

    [Test]
    [Category("AC18")]
    [Category("TP-025")]
    public async Task Should_ServeAllFourOnWithData_When_TheDemoDataIsSeeded()
    {
        var run = await new OperatorVerbFlow(runner!).SeedDemoDataAsync([], Cancellation);
        Assert.That(run.ExitCode, Is.EqualTo(0), run.ToString());
        using var api = ApiClient.ForHost(host!);

        var northwind = await ModulesDemoCompany.ReadAsync(api, "admin@northwind.test", "lead@northwind.test", Password, Cancellation);
        var vertex = await ModulesDemoCompany.ReadAsync(api, "admin@vertex.test", "lead@vertex.test", Password, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(northwind.Modules, Is.EqualTo(ModulesExpected.AllOn), "northwind switches");
            Assert.That(northwind.Timesheets.Select(period => period.LoggedHours), Has.Some.GreaterThan(0), "northwind Time");
            Assert.That(northwind.People.SelectMany(row => row.Skills), Is.Not.Empty, "northwind Staffing");
            Assert.That(northwind.Clients, Is.Not.Empty, "northwind Clients");
            Assert.That(northwind.Invoices, Is.Not.Empty, "northwind Billing");
            Assert.That(vertex.Modules, Is.EqualTo(ModulesExpected.AllOn), "vertex switches");
            Assert.That(vertex.Timesheets.Select(period => period.LoggedHours), Has.Some.GreaterThan(0), "vertex Time");
            Assert.That(vertex.People.SelectMany(row => row.Skills), Is.Not.Empty, "vertex Staffing");
            Assert.That(vertex.Clients, Is.Not.Empty, "vertex Clients");
            Assert.That(vertex.Invoices, Is.Not.Empty, "vertex Billing");
        });
    }
}
