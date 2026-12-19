using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Crm;

/// <summary>
/// The two negatives of the CRM (plan 032 Q1): a Company Member is refused, and a contact is never a login. The port of the Java
/// <c>com.tcms.crm.CrmCreatesNoLoginTest</c>. Not parallel: one test counts the identity tables over the whole instance.
/// </summary>
[TestFixture]
[Category("BothBackends")]
[NonParallelizable]
public sealed class CrmCreatesNoLoginTests : BothBackendsTest
{
    private static readonly string[] ClientKeys = ["client:create", "client:delete", "client:edit", "client:read"];

    private CrmClient admin = null!;
    private CrmClient member = null!;
    private string memberToken = null!;
    private Guid company;
    private Guid storefront;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        storefront = await Seed.TrackerProjectAsync(company, "NEG", "Storefront", Cancellation);
        var ada = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, ada, Cancellation);
        var mo = await Seed.TrackerMemberAsync(company, "Mo Member", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyMember, mo, Cancellation);
        admin = Api.Crm(await IssuedSessionAsync(ada, company));
        memberToken = await IssuedSessionAsync(mo, company);
        member = Api.Crm(memberToken);
    }

    [Test]
    public async Task Should_HoldExactlyTheFourClientKeys_When_TheCatalogueIsRead()
    {
        var catalogue = await CrmRows.PermissionKeysAsync(Cancellation, "client");

        Assert.That(catalogue, Is.EqualTo(ClientKeys));
        await admin.ListAsync(Cancellation);
    }

    [Test]
    public async Task Should_HoldCompanyReadAndNoClientKey_When_TheCallerIsACompanyMember()
    {
        var held = await Api.Me(memberToken).PermissionKeysAsync(storefront, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(held, Has.Member("company:read"));
            Assert.That(held.Intersect(ClientKeys), Is.Empty);
        });
        await admin.ListAsync(Cancellation);
    }

    [Test]
    public async Task Should_RefuseEveryClientOperation_When_TheCallerIsACompanyMember()
    {
        var anyId = Ids.NewId();
        var body = ClientBodies.Named("Acme");
        var contact = ClientBodies.Contact("H");

        var list = await member.ListRawAsync(Cancellation);
        var read = await member.GetRawAsync(anyId, Cancellation);
        var create = await member.CreateRawAsync(body, Cancellation);
        var update = await member.UpdateRawAsync(anyId, body, Cancellation);
        var delete = await member.DeleteRawAsync(anyId, Cancellation);
        var addContact = await member.AddContactRawAsync(anyId, contact, Cancellation);
        var updateContact = await member.UpdateContactRawAsync(anyId, anyId, contact, Cancellation);
        var deleteContact = await member.DeleteContactRawAsync(anyId, anyId, Cancellation);
        var picker = await member.OptionsRawAsync(storefront, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"list: {list.Content}");
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"read: {read.Content}");
            Assert.That(create.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"create: {create.Content}");
            Assert.That(update.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"update: {update.Content}");
            Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"delete: {delete.Content}");
            Assert.That(addContact.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"add contact: {addContact.Content}");
            Assert.That(updateContact.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"update contact: {updateContact.Content}");
            Assert.That(deleteContact.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"delete contact: {deleteContact.Content}");
            Assert.That(picker.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"picker: {picker.Content}");
        });
    }

    [Test]
    public async Task Should_WriteNoIdentityRow_When_AContactIsAdded()
    {
        var before = await CrmRows.IdentityRowsAsync(Cancellation);

        var client = await admin.CreateAsync(ClientBodies.Named("Acme Retail"), Cancellation);
        await admin.AddContactAsync(
            client.Id, ClientBodies.Contact("Hanna Lund", "Product owner", "hanna.lund@crmneg.test", "+46 8 555 0142"), Cancellation);

        Assert.That(await CrmRows.IdentityRowsAsync(Cancellation), Is.EqualTo(before));
    }

    [Test]
    public async Task Should_ServeNoMoneyWord_When_AClientIsRead()
    {
        var client = await admin.CreateAsync(ClientBodies.Located("Acme Retail", "Stockholm", "retail"), Cancellation);
        await admin.AddContactAsync(client.Id, ClientBodies.Contact("Hanna Lund", "Product owner"), Cancellation);

        var response = await admin.GetRawAsync(client.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var body = ApiClient.Body(response).ToLowerInvariant();
        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Not.Contain("rate"));
            Assert.That(body, Does.Not.Contain("cost"));
            Assert.That(body, Does.Not.Contain("amount"));
            Assert.That(body, Does.Not.Contain("currency"));
            Assert.That(body, Does.Not.Contain("invoice"));
            Assert.That(body, Does.Not.Contain("budget"));
            Assert.That(body, Does.Contain("acme retail"));
        });
    }

    [Test]
    public async Task Should_ServeBillingOnItsOwnPathAlone_When_TheContractsClientPathsAreListed()
    {
        var client = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        var clientPaths = await ContractSchemas.PathsTaggedAsync("clients", Cancellation);

        var billing = await admin.BillingRawAsync(client, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(clientPaths, Has.Count.GreaterThanOrEqualTo(4));
            Assert.That(
                clientPaths.Where(path => path.EndsWith("/billing", StringComparison.Ordinal)),
                Is.EqualTo(new[] { "/clients/{clientId}/billing" }));
        });
        Assert.That(billing.StatusCode, Is.EqualTo(HttpStatusCode.OK), billing.Content);
    }
}
