using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class SuiteWriteEndpointTests
{
    private const int SeededBankingSuites = 7;

    [Test]
    public async Task Idempotency_Should_ReplayTheOriginalAndCreateNothing_When_AKeyIsRepeated()
    {
        var key = $"intent-{Ids.NewId():N}";

        var first = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Once"), key, HttpStatusCode.Created, Cancellation);
        var retry = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("Once"), key, Cancellation);

        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a client can tell 'I made this' from 'I already had this'");
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Deserialize<Suite>(retry).Id, Is.EqualTo(first.Id));
            Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Has.Count.EqualTo(SeededBankingSuites + 1));
        });
    }

    [Test]
    public async Task Idempotency_Should_CarryNoLocation_When_ARequestIsAReplay()
    {
        var key = $"intent-{Ids.NewId():N}";
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Located"), key, HttpStatusCode.Created, Cancellation);

        var retry = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("Located"), key, Cancellation);

        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
        Assert.That(ApiClient.Header(retry, "Location"), Is.Null, "nothing was created by that request");
    }

    [Test]
    public async Task Idempotency_Should_MoveNoCounter_When_ARequestIsAReplay()
    {
        var key = $"intent-{Ids.NewId():N}";
        var fourth = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Fourth"), key, HttpStatusCode.Created, Cancellation);
        var retry = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("Fourth"), key, Cancellation);

        var fifth = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Fifth"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(fourth.Key, Is.EqualTo("TS-4"));
            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            Assert.That(fifth.Key, Is.EqualTo("TS-5"));
        });
    }

    [Test]
    public async Task Idempotency_Should_ReturnTheOriginalNotA400_When_TheRetrysPayloadHasDrifted()
    {
        var key = $"intent-{Ids.NewId():N}";
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Original"), key, HttpStatusCode.Created, Cancellation);

        var retry = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("   "), key, Cancellation);

        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the key is checked before validation: the client asks whether its intent landed");
        Assert.That(ApiClient.Deserialize<Suite>(retry).Name, Is.EqualTo("Original"));
    }

    [Test]
    public async Task Idempotency_Should_CreateTwoSuites_When_TwoKeysCarryOneBody()
    {
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Same name"), "intent-a", HttpStatusCode.Created, Cancellation);
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Same name"), "intent-b", HttpStatusCode.Created, Cancellation);

        Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Has.Count.EqualTo(SeededBankingSuites + 2));
    }

    [Test]
    public async Task Idempotency_Should_CreateEveryTime_When_NoKeyIsSent()
    {
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("One"), null, HttpStatusCode.Created, Cancellation);
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("One"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Has.Count.EqualTo(SeededBankingSuites + 2));
    }

    [Test]
    public async Task Idempotency_Should_TreatABlankKeyAsAbsent_When_TheSameBlankIsSentTwice()
    {
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("One"), "   ", HttpStatusCode.Created, Cancellation);
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Two"), "   ", HttpStatusCode.Created, Cancellation);
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Three"), string.Empty, HttpStatusCode.Created, Cancellation);
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Four"), string.Empty, HttpStatusCode.Created, Cancellation);

        Assert.That(
            await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation),
            Has.Count.EqualTo(SeededBankingSuites + 4),
            "a blank stored as a key would be one key every misconfigured client replays against");
    }

    [Test]
    public async Task Idempotency_Should_ScopeAKeyToItsProject_When_TheSameKeyIsSentToTwo()
    {
        var inBanking = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Banking"), "intent-shared", HttpStatusCode.Created, Cancellation);

        var inMobile = await leadSuites.CreateAsync(mobile, SuiteInputs.Named("Mobile"), "intent-shared", HttpStatusCode.Created, Cancellation);

        Assert.That(inMobile.Id, Is.Not.EqualTo(inBanking.Id), "the unique index is per project; a wider check would 500 on insert");
    }

    [Test]
    public async Task Idempotency_Should_RefuseAnOverlongKey_When_ItExceedsTwoHundredCharacters()
    {
        var response = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("Long key"), new string('k', 201), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("Idempotency-Key"));
            Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Has.Count.EqualTo(SeededBankingSuites));
        });
    }
}
