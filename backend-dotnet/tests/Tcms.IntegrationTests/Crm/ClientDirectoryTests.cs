using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Project;

namespace Tcms.IntegrationTests.Crm;

/// <summary>
/// <c>IClientDirectory</c> over the database (plan 032 B2). <c>activeClients</c> and <c>contactsOf</c> have no HTTP caller until
/// billing is ported, so they are asked of the host's own service.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ClientDirectoryTests : DotnetOnlyTest
{
    private Guid company;
    private Guid acme;
    private Guid retired;
    private Guid elsewhere;

    [SetUp]
    public async Task SeedTwoCompaniesAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        retired = await Seed.ClientAsync(company, "Bergstrom AG", "ARCHIVED", Cancellation);
        elsewhere = await Seed.ClientAsync(await Seed.CompanyAsync(Cancellation), "Their Client", "ACTIVE", Cancellation);
    }

    [Test]
    public async Task Should_NameOnlyThisCompanysClients_When_AskedForSeveral()
    {
        var names = await AskAsync(directory => directory.NamesOfAsync([acme, retired, elsewhere], Cancellation));

        Assert.That(
            names, Is.EquivalentTo(new Dictionary<Guid, string> { [acme] = "Acme Retail", [retired] = "Bergstrom AG" }));
    }

    [Test]
    public async Task Should_OfferOnlyActiveClients_When_AskedWhichToStartSomethingFor()
    {
        var active = await AskAsync(directory => directory.ActiveClientsAsync(Cancellation));

        Assert.That(active, Is.EqualTo(new[] { new ClientRef(acme, "Acme Retail") }));
    }

    [Test]
    public async Task Should_AnswerContactsByName_When_TheClientIsThisCompanys()
    {
        await Seed.ClientContactAsync(company, acme, "Zoe Last", "zoe@crmd.test", Cancellation);
        await Seed.ClientContactAsync(company, acme, "Adam First", "adam@crmd.test", Cancellation);

        var contacts = await AskAsync(directory => directory.ContactsOfAsync(acme, Cancellation));

        Assert.That(contacts.Select(contact => contact.Name), Is.EqualTo(new[] { "Adam First", "Zoe Last" }));
    }

    [Test]
    public async Task Should_AnswerNoContacts_When_TheClientIsAnotherCompanys()
    {
        var contacts = await AskAsync(directory => directory.ContactsOfAsync(elsewhere, Cancellation));

        Assert.That(contacts, Is.Empty);
    }

    private Task<T> AskAsync<T>(Func<IClientDirectory, Task<T>> question) =>
        new HostUnitOfWork(App).RunAsync(
            company, provider => question(provider.GetRequiredService<IClientDirectory>()), Cancellation);
}
