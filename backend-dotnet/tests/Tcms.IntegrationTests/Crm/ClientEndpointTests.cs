using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Crm;

/// <summary>
/// The client surface end to end (plan 032 Q1): the port of the Java <c>com.tcms.crm.ClientEndpointTest</c>, over HTTP where the Java
/// called <c>ClientService</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class ClientEndpointTests : BothBackendsTest
{
    private CrmClient admin = null!;
    private CrmClient manager = null!;
    private Guid company;
    private Guid storefront;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        storefront = await Seed.TrackerProjectAsync(company, "CRM", "Storefront", Cancellation);
        var ada = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, ada, Cancellation);
        var pat = await Seed.TrackerMemberAsync(company, "Pat Manager", RoleIds.ProjectManager, [storefront], Cancellation);
        admin = Api.Crm(await IssuedSessionAsync(ada, company));
        manager = Api.Crm(await IssuedSessionAsync(pat, company));
    }

    [Test]
    public async Task Should_AnswerAnEmptyList_When_TheCompanyHasNoClients()
    {
        var clients = await admin.ListAsync(Cancellation);

        Assert.That(clients, Is.Empty);
    }

    [Test]
    public async Task Should_CreateAnActiveClient_When_OnlyANameIsSent()
    {
        var created = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Name, Is.EqualTo("Acme Retail"));
            Assert.That(created.Status, Is.EqualTo(ClientStatus.ACTIVE));
            Assert.That(created.Location, Is.Null);
            Assert.That(created.AccountManager, Is.Null);
            Assert.That(created.ProjectCount, Is.Zero);
            Assert.That(created.ContactCount, Is.Zero);
        });
    }

    [Test]
    public async Task Should_FileAnErrorUnderName_When_TheNameIsBlank()
    {
        var response = await admin.CreateRawAsync(ClientBodies.Named("   "), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "name"), Is.EqualTo(new[] { "A client needs a name." }));
    }

    [Test]
    public async Task Should_StoreTheContactAndCountIt_When_OneIsAdded()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);

        var contact = await admin.AddContactAsync(
            client.Id, ClientBodies.Contact("Hanna Lund", "Product owner", "hanna.lund@crm.test", "+46 8 555 0142"), Cancellation);

        var detail = await admin.GetAsync(client.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(contact.Name, Is.EqualTo("Hanna Lund"));
            Assert.That(contact.Email, Is.EqualTo("hanna.lund@crm.test"));
            Assert.That(detail.Contacts.Select(stored => stored.Id), Is.EqualTo(new[] { contact.Id }));
            Assert.That(detail.Client.ContactCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_AttachAndDetachTheProject_When_TheClientIdIsSetAndThenNull()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);

        var attached = await manager.AttachAsync(storefront, new ProjectClientInput(client.Id), Cancellation);
        var detached = await manager.AttachAsync(storefront, new ProjectClientInput(null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(attached.Client?.Name, Is.EqualTo("Acme Retail"));
            Assert.That(detached.Client, Is.Null);
        });
    }

    [Test]
    public async Task Should_FileAnErrorUnderClientId_When_TheClientIsNoneThisCompanySees()
    {
        var response = await manager.AttachRawAsync(storefront, new ProjectClientInput(Ids.NewId()), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "clientId"), Is.EqualTo(new[] { "That client does not exist." }));
    }

    [Test]
    public async Task Should_RefuseTheDeleteNamingArchiving_When_AProjectStillNamesTheClient()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        await manager.AttachAsync(storefront, new ProjectClientInput(client.Id), Cancellation);

        var refused = await admin.DeleteRawAsync(client.Id, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(refused).Detail,
            Is.EqualTo(
                "1 project names this client. Detach them first, or archive the client instead — deleting it would leave "
                + "that work with no customer."));
    }

    [Test]
    public async Task Should_DeleteTheClient_When_TheProjectHasBeenDetached()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        await manager.AttachAsync(storefront, new ProjectClientInput(client.Id), Cancellation);
        await manager.AttachAsync(storefront, new ProjectClientInput(null), Cancellation);

        var deleted = await admin.DeleteRawAsync(client.Id, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
    }

    [Test]
    public async Task Should_OfferTheProjectsOwnArchivedClient_When_ItIsStillAttached()
    {
        await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        var retired = await Seed.ClientAsync(company, "Bergstrom AG", "ACTIVE", Cancellation);
        await manager.AttachAsync(storefront, new ProjectClientInput(retired), Cancellation);
        await admin.UpdateAsync(retired, ClientBodies.Archived("Bergstrom AG"), Cancellation);

        var options = await manager.OptionsAsync(storefront, Cancellation);

        Assert.That(options.Select(option => option.Name), Is.EquivalentTo(new[] { "Acme Retail", "Bergstrom AG" }));
    }

    [Test]
    public async Task Should_OfferOnlyActiveClients_When_TheProjectNamesAnActiveOne()
    {
        var live = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        var retired = await Seed.ClientAsync(company, "Bergstrom AG", "ARCHIVED", Cancellation);
        await Seed.AttachClientAsync(company, storefront, retired, Cancellation);
        await manager.AttachAsync(storefront, new ProjectClientInput(live), Cancellation);

        var options = await manager.OptionsAsync(storefront, Cancellation);

        Assert.That(options.Select(option => option.Name), Is.EqualTo(new[] { "Acme Retail" }));
    }
}
