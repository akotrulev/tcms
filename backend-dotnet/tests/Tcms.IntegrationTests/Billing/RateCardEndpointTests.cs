using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Billing;

/// <summary>
/// One rate card per client, a resolved label and three different refusals (plan 032 Q2): the port of the Java
/// <c>com.tcms.billing.RateCardEndpointTest</c>.
/// </summary>
[TestFixture]
[Category("BothBackends")]
public sealed class RateCardEndpointTests : BothBackendsTest
{
    private BillingClient billing = null!;
    private Guid company;
    private Guid mira;

    [SetUp]
    public async Task SeedTheCompanyAsync()
    {
        company = await Seed.CompanyAsync(Cancellation);
        await Seed.TrackerProjectAsync(company, "RCD", "Bergstrom Portal", Cancellation);
        var admin = await Seed.TrackerMemberAsync(company, "Ada Admin", Cancellation);
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, admin, Cancellation);
        mira = await Seed.TrackerMemberAsync(company, "Mira Sund", Cancellation);
        billing = Api.Billing(await IssuedSessionAsync(admin, company));
    }

    [Test]
    public async Task Should_AnswerAnEmptySlotList_When_TheCompanyHasNoClients()
    {
        var slots = await billing.RateCardsAsync(Cancellation);

        Assert.That(slots, Is.Empty);
    }

    [Test]
    public async Task Should_GiveEveryActiveClientASlot_When_OnlyOneHasACard()
    {
        var acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        await Seed.ClientAsync(company, "Kessler Health", "ACTIVE", Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(95.00)), Cancellation);

        var slots = await billing.RateCardsAsync(Cancellation);

        Assert.That(slots.Select(slot => slot.Client.Name), Is.EqualTo(new[] { "Acme Retail", "Kessler Health" }));
        Assert.Multiple(() =>
        {
            Assert.That(slots[0].Card, Is.Not.Null);
            Assert.That(slots[1].Card, Is.Null);
        });
    }

    [Test]
    public async Task Should_AnswerAConflictNamingTheWayForward_When_TheClientAlreadyHasACard()
    {
        var acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        await billing.CreateRateCardAsync(BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(95.00)), Cancellation);

        var refused = await billing.CreateRateCardRawAsync(BillingBodies.Card(acme, "EUR"), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
        Assert.That(ApiClient.Deserialize<Problem>(refused).Detail, Does.Contain("Edit the existing card"));
    }

    [Test]
    public async Task Should_FileAnErrorUnderClientId_When_TheClientDoesNotExist()
    {
        var refused = await billing.CreateRateCardRawAsync(BillingBodies.Card(Ids.NewId(), "EUR"), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "clientId" }));
    }

    [Test]
    public async Task Should_FileAnErrorUnderCurrency_When_ItIsNotThreeUpperCaseLetters()
    {
        var acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);

        var refused = await billing.CreateRateCardRawAsync(BillingBodies.Card(acme, "euros"), Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Is.EqualTo(new[] { "currency" }));
    }

    [Test]
    public async Task Should_ResolveEveryRungsLabelOnTheServer_When_ACardIsCreated()
    {
        var acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);

        var card = await billing.CreateRateCardAsync(
            BillingBodies.Card(
                acme,
                "CHF",
                BillingBodies.AllRoles(95.00),
                BillingBodies.Role(RoleIds.TestLead, 120.00),
                BillingBodies.Person(mira, 140.00)),
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(card.Entries.Select(entry => entry.AppliesTo), Is.EquivalentTo(new[] { "All roles", "Test Lead", "Mira Sund" }));
            Assert.That(card.Currency, Is.EqualTo("CHF"));
            Assert.That(card.Client.Name, Is.EqualTo("Acme Retail"));
        });
    }

    [Test]
    public async Task Should_ReplaceEveryEntry_When_ACardIsPut()
    {
        var acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        var kessler = await Seed.ClientAsync(company, "Kessler Health", "ACTIVE", Cancellation);
        var card = await billing.CreateRateCardAsync(
            BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(95.00), BillingBodies.Person(mira, 140.00)), Cancellation);

        var replaced = await billing.UpdateRateCardAsync(
            card.Id, BillingBodies.Card(kessler, "EUR", BillingBodies.AllRoles(105.00)), Cancellation);
        var reread = await billing.RateCardAsync(card.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(card.Entries, Has.Count.EqualTo(2));
            Assert.That(replaced.Entries.Select(entry => entry.HourlyRate), Is.EqualTo(new[] { 105.0 }));
            Assert.That(replaced.Client.Id, Is.EqualTo(acme));
            Assert.That(reread.Entries, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Should_LeaveTheClientWithAnEmptySlot_When_ItsCardIsDeleted()
    {
        var acme = await Seed.ClientAsync(company, "Acme Retail", "ACTIVE", Cancellation);
        var card = await billing.CreateRateCardAsync(BillingBodies.Card(acme, "EUR", BillingBodies.AllRoles(95.00)), Cancellation);

        var deleted = await billing.DeleteRateCardRawAsync(card.Id, Cancellation);

        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), deleted.Content);
        var reread = await billing.RateCardRawAsync(card.Id, Cancellation);
        var slots = await billing.RateCardsAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(reread.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), reread.Content);
            Assert.That(slots.Select(slot => (slot.Client.Id, slot.Card)), Is.EqualTo(new[] { (acme, (RateCard?)null) }));
        });
    }
}
