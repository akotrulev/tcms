using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseCreateEndpointTests
{
    [Test]
    public async Task Idempotency_Should_ReturnTheSameCaseWith200_When_AKeyIsRepeated()
    {
        var key = $"intent-{Ids.NewId():N}";

        var first = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload("Once"), key, Cancellation);
        var second = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload("Once"), key, Cancellation);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK), "nothing was created by the second call, and a client can tell 'I made this' from 'I already had this'");
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Deserialize<Tcms.Http.Contract.TestCase>(second).Id, Is.EqualTo(ApiClient.Deserialize<Tcms.Http.Contract.TestCase>(first).Id));
            Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task Idempotency_Should_WriteNoSecondVersionAuditRowOrKey_When_ARequestIsARetry()
    {
        var key = $"intent-{Ids.NewId():N}";
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Once"), key, HttpStatusCode.Created, Cancellation);

        var replay = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Once"), key, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, replay.Id, Cancellation), Has.Count.EqualTo(1));
            Assert.That(await CaseWrites.AuditRowsAsync(world.Acme, Cancellation), Has.Count.EqualTo(1));
        });
        var next = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Next"), null, HttpStatusCode.Created, Cancellation);
        Assert.That(next.Key, Is.EqualTo("TC-2"), "the counter did not move for the retry, so the next real create is TC-2 and not TC-3");
    }

    [Test]
    public async Task Idempotency_Should_ReturnTheOriginalNotA400_When_ARetrysPayloadHasDrifted()
    {
        // The client is asking "did my intent land": answering 400 would send it to fix fields on a case that already exists. The key
        // is checked before validation for exactly this.
        var key = $"intent-{Ids.NewId():N}";
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Original"), key, HttpStatusCode.Created, Cancellation);

        var retry = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload(string.Empty), key, HttpStatusCode.OK, Cancellation);

        Assert.That(retry.Title, Is.EqualTo("Original"));
    }

    [Test]
    public async Task Idempotency_Should_CreateTwoCases_When_TwoKeysCarryIdenticalBodies()
    {
        // The key identifies the intent, not the content: two people may legitimately write the same case twice.
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Same title"), "intent-a", HttpStatusCode.Created, Cancellation);
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Same title"), "intent-b", HttpStatusCode.Created, Cancellation);

        var rows = await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation);
        Assert.That(rows.Select(row => row.Key), Is.EqualTo(new[] { "TC-1", "TC-2" }));
    }

    [Test]
    public async Task Idempotency_Should_CreateACaseEveryTime_When_NoKeyIsSent()
    {
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("One"), null, HttpStatusCode.Created, Cancellation);
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("One"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Has.Count.EqualTo(2));
    }

    [Test]
    public async Task Idempotency_Should_TreatABlankKeyAsAbsent_When_TheSameBlankIsSentTwice()
    {
        // Stored as-is, a blank key becomes ONE key every misconfigured client replays against, and the project accepts exactly one
        // case from all of them, forever. The SAME blank value goes twice: two different blanks would not collide even without the
        // trim, which is how the first version of the Java test passed against a mutation that removed it.
        foreach (var (title, key) in new[] { ("One", "   "), ("Two", "   "), ("Three", string.Empty), ("Four", string.Empty) })
        {
            var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload(title), key, Cancellation);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        }

        Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Has.Count.EqualTo(4));
    }

    [Test]
    public async Task Idempotency_Should_CreateACase_When_TheSameKeyIsUsedInAnotherProject()
    {
        // The unique index is (company_id, project_id, key) and the lookup names the same three: a company-wide constraint with a
        // per-project lookup would pass the check and violate the index, a validated request that 500s on insert.
        const string key = "intent-shared";

        var inBanking = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Banking"), key, HttpStatusCode.Created, Cancellation);
        var inMobile = await Api.Cases(lead).CreateJsonAsync(
            world.Mobile, CaseBody.NewCase("Mobile", world.MobileSuite), key, HttpStatusCode.Created, Cancellation);

        Assert.That(inMobile.Id, Is.Not.EqualTo(inBanking.Id));
    }

    [Test]
    public async Task Idempotency_Should_RefuseAnOverlongKey_When_ItIsLongerThanTheCap()
    {
        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload("Long key"), new string('k', 201), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("Idempotency-Key"));
            Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Is.Empty);
        });
    }
}
