using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Crm;

/// <summary>
/// What plan 032 Q1's two classes drive no success or refusal of (plan 032 B2): the contact update and delete, the list's filters,
/// a full client replacement and the client page's projects. Read from the Java <c>ClientService</c> and <c>ClientController</c>.
/// </summary>
[TestFixture]
public sealed class ClientWriteTests : ApiTest
{
    private CrmClient admin = null!;
    private string adminToken = null!;
    private Guid company;
    private Guid storefront;
    private Guid manager;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        storefront = await Seed.TrackerProjectAsync(company, "CRW", "Storefront", Cancellation);
        var ada = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, ada, Cancellation);
        manager = await Seed.TrackerMemberAsync(company, "Max Manager", Cancellation);
        adminToken = await IssuedSessionAsync(ada, company);
        admin = Api.Crm(adminToken);
    }

    [Test]
    public async Task Should_ReplaceTheContactsFields_When_ItIsUpdated()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        var contact = await admin.AddContactAsync(
            client.Id, ClientBodies.Contact("Hanna Lund", "Product owner", "hanna@crmw.test", "+46 8 555 0142"), Cancellation);

        var response = await admin.UpdateContactRawAsync(
            client.Id, contact.Id, ClientBodies.Contact("  Hanna Berg ", "Sponsor", "   "), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var detail = await admin.GetAsync(client.Id, Cancellation);
        var expected = new ClientContact(null, contact.Id, "Hanna Berg", null, "Sponsor");
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<ClientContact>(response), Is.EqualTo(expected));
            Assert.That(detail.Contacts, Is.EqualTo(new[] { expected }));
        });
    }

    [Test]
    public async Task Should_FileAnErrorUnderName_When_AContactHasNoName()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        var contact = await admin.AddContactAsync(client.Id, ClientBodies.Contact("Hanna Lund"), Cancellation);

        var added = await admin.AddContactRawAsync(client.Id, ClientBodies.Contact("  "), Cancellation);
        var updated = await admin.UpdateContactRawAsync(client.Id, contact.Id, ClientBodies.Contact("  "), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), added.Content);
            Assert.That(ApiClient.FieldErrors(added, "name"), Is.EqualTo(new[] { "A contact needs a name." }));
            Assert.That(updated.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), updated.Content);
            Assert.That(ApiClient.FieldErrors(updated, "name"), Is.EqualTo(new[] { "A contact needs a name." }));
        });
    }

    [Test]
    public async Task Should_LeaveTheContactAlone_When_ItIsNamedThroughAnotherClientsPath()
    {
        var owner = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        var other = await admin.CreateAsync(ClientBodies.Named("Bergstrom AG"), Cancellation);
        var contact = await admin.AddContactAsync(owner.Id, ClientBodies.Contact("Hanna Lund"), Cancellation);

        var updated = await admin.UpdateContactRawAsync(other.Id, contact.Id, ClientBodies.Contact("Mallory"), Cancellation);
        var deleted = await admin.DeleteContactRawAsync(other.Id, contact.Id, Cancellation);

        var detail = await admin.GetAsync(owner.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(updated.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), updated.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), deleted.Content);
            Assert.That(detail.Contacts.Select(stored => stored.Name), Is.EqualTo(new[] { "Hanna Lund" }));
        });
    }

    [Test]
    public async Task Should_RemoveTheContactOnce_When_ItIsDeleted()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        var contact = await admin.AddContactAsync(client.Id, ClientBodies.Contact("Hanna Lund"), Cancellation);

        var first = await admin.DeleteContactRawAsync(client.Id, contact.Id, Cancellation);
        var again = await admin.DeleteContactRawAsync(client.Id, contact.Id, Cancellation);

        var detail = await admin.GetAsync(client.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), again.Content);
            Assert.That(detail.Contacts, Is.Empty);
        });
    }

    [Test]
    public async Task Should_AnswerNotFound_When_TheClientIsNoneThisCompanySees()
    {
        var elsewhere = await Seed.ClientAsync(
            await Seed.CompanyAsync(Cancellation), "Their Client", "ACTIVE", Cancellation);

        var read = await admin.GetRawAsync(elsewhere, Cancellation);
        var updated = await admin.UpdateRawAsync(elsewhere, ClientBodies.Named("Taken"), Cancellation);
        var deleted = await admin.DeleteRawAsync(elsewhere, Cancellation);
        var added = await admin.AddContactRawAsync(elsewhere, ClientBodies.Contact("H"), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), read.Content);
            Assert.That(updated.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), updated.Content);
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), deleted.Content);
            Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), added.Content);
        });
    }

    [Test]
    public async Task Should_ReplaceEveryField_When_AClientIsUpdated()
    {
        var client = await admin.CreateAsync(ClientBodies.Located("Acme Retail", "Stockholm", "retail"), Cancellation);

        var updated = await admin.UpdateAsync(
            client.Id, new ClientInput(manager, " ", null, "  Acme Group ", "Key account", null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(updated.Name, Is.EqualTo("Acme Group"));
            Assert.That(updated.Location, Is.Null);
            Assert.That(updated.Industry, Is.Null);
            Assert.That(updated.Notes, Is.EqualTo("Key account"));
            Assert.That(updated.Status, Is.EqualTo(ClientStatus.ACTIVE));
            Assert.That(updated.AccountManager?.DisplayName, Is.EqualTo("Max Manager"));
        });
    }

    [Test]
    public async Task Should_FileAnErrorUnderAccountManagerId_When_ThePersonIsNoMember()
    {
        var response = await admin.CreateRawAsync(
            new ClientInput(Ids.NewId(), null, null, "Acme Retail", null, null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(
            ApiClient.FieldErrors(response, "accountManagerId"),
            Is.EqualTo(new[] { "That person is not a member of this company." }));
    }

    [Test]
    public async Task Should_ListByStatusAndManager_When_TheQueryNamesThem()
    {
        await admin.CreateAsync(new ClientInput(manager, null, null, "Cedar Ltd", null, null), Cancellation);
        await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        await admin.CreateAsync(ClientBodies.Archived("Bergstrom AG"), Cancellation);

        var byDefault = await NamesAsync(string.Empty);
        var archived = await NamesAsync("?status=ARCHIVED");
        var all = await NamesAsync("?status=ALL");
        var unknown = await NamesAsync("?status=ACTVE");
        var managed = await NamesAsync($"?status=ALL&accountManagerId={manager:D}");
        var managedActive = await NamesAsync($"?accountManagerId={manager:D}");

        Assert.Multiple(() =>
        {
            Assert.That(byDefault, Is.EqualTo(new[] { "Acme Retail", "Cedar Ltd" }));
            Assert.That(archived, Is.EqualTo(new[] { "Bergstrom AG" }));
            Assert.That(all, Is.EqualTo(new[] { "Acme Retail", "Bergstrom AG", "Cedar Ltd" }));
            Assert.That(unknown, Is.EqualTo(all));
            Assert.That(managed, Is.EqualTo(new[] { "Cedar Ltd" }));
            Assert.That(managedActive, Is.EqualTo(new[] { "Cedar Ltd" }));
        });
    }

    [Test]
    public async Task Should_ListTheClientsProjects_When_AClientIsRead()
    {
        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        await Seed.AttachClientAsync(company, storefront, client.Id, Cancellation);
        await Seed.ProjectArchivedAsync(company, storefront, true, Cancellation);

        var detail = await admin.GetAsync(client.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(detail.Projects, Is.EqualTo(new[] { new ClientProject(true, storefront, "CRW", "Storefront") }));
            Assert.That(detail.Client.ProjectCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_RefuseTheProjectsClient_When_TheCallerSeesTheProjectButCannotChangeItsSettings()
    {
        var member = await Seed.TrackerMemberAsync(company, "Mo Member", RoleIds.Member, [storefront], Cancellation); // 034: was Viewer. A Member: project:settings is a Manager's.
        var client = Api.Crm(await IssuedSessionAsync(member, company));

        var options = await client.OptionsRawAsync(storefront, Cancellation);
        var attach = await client.AttachRawAsync(storefront, new ProjectClientInput(null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(options.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), options.Content);
            Assert.That(attach.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), attach.Content);
            Assert.That(
                ApiClient.Deserialize<Problem>(attach).Detail,
                Is.EqualTo("You do not have permission to change this project's settings."));
        });
    }

    private async Task<IReadOnlyList<string>> NamesAsync(string query)
    {
        var request = new RestRequest($"/api/v1/clients{query}").AddHeader("Authorization", $"Bearer {adminToken}");
        var response = await Api.ExecuteAsync(request, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        return ApiClient.Deserialize<List<Client>>(response).Select(client => client.Name).ToList();
    }
}
