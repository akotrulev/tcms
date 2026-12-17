using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class SuiteWriteEndpointTests
{
    [Test]
    public async Task Create_Should_TakeTheKeyFromTheCompanysCounter_When_TheSeededTreeTookThreeKeys()
    {
        var fourth = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Fourth"), null, HttpStatusCode.Created, Cancellation);
        var fifth = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Fifth"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(fourth.Key, Is.EqualTo("TS-4"));
            Assert.That(fifth.Key, Is.EqualTo("TS-5"));
        });
    }

    [Test]
    public async Task Create_Should_AdvanceTheKeyAcrossProjects_When_TheCounterIsPerCompany()
    {
        var inBanking = await leadSuites.CreateAsync(banking, SuiteInputs.Named("In banking"), null, HttpStatusCode.Created, Cancellation);
        var inMobile = await leadSuites.CreateAsync(mobile, SuiteInputs.Named("In mobile"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(inBanking.Key, Is.EqualTo("TS-4"));
            Assert.That(inMobile.Key, Is.EqualTo("TS-5"), "per-project numbering was the superseded decision");
        });
    }

    [Test]
    public async Task Create_Should_NumberFromTheCompanysOwnCounter_When_TwoCompaniesBothHoldTSOne()
    {
        var theirs = await Api.Suites(outsider).CreateAsync(umbraBanking, SuiteInputs.Named("Theirs"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(theirs.Key, Is.EqualTo("TS-2"));
    }

    [Test]
    public async Task Create_Should_BurnNoKey_When_ThePayloadIsRefused()
    {
        var refused = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("   "), null, Cancellation);

        var next = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Now valid"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(next.Key, Is.EqualTo("TS-4"), "the counter only moves forward, so a burned number is a permanent hole");
        });
    }

    [Test]
    public async Task Create_Should_ServeNoParentAndNoPath_When_ASuiteIsCreated()
    {
        var response = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("UI / E2E"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(response.Content!).Names(), Does.Not.Contain("path").And.Not.Contain("parentId"));
            Assert.That(ApiClient.Deserialize<Suite>(response).Key, Is.EqualTo("TS-4"));
        });
    }

    [Test]
    public async Task Create_Should_StartInDraft_When_ASuiteIsCreated()
    {
        var created = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Fresh"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.LifecycleStatus, Is.EqualTo(LifecycleStatus.DRAFT), "a create cannot grant its own approval");
    }

    [Test]
    public async Task Create_Should_WriteVersionOneWithTheRow_When_ASuiteIsCreated()
    {
        var created = await leadSuites.CreateAsync(banking, SuiteInputs.Named("V1"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(await SuiteRows.VersionNumbersAsync(acme, created.Id, Cancellation), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public async Task Create_Should_WriteNoVersionOnARename_When_AVersionIsCompositionNotContent()
    {
        var created = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Before"), null, HttpStatusCode.Created, Cancellation);

        await leadSuites.UpdateAsync(banking, created.Id, SuiteInputs.Named("After"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(await SuiteRows.VersionNumbersAsync(acme, created.Id, Cancellation), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public async Task Create_Should_AuditTheKeyAndTheName_When_ASuiteIsCreated()
    {
        await leadSuites.CreateAsync(banking, SuiteInputs.Named("Audited"), null, HttpStatusCode.Created, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);

        Assert.That(audit, Does.ContainKey("suite.created"));
        Assert.That(audit["suite.created"], Does.Contain("TS-4").And.Contain("Audited"));
    }

    [Test]
    public async Task Create_Should_KeepTheAuditRowValidJson_When_TheNameHasAQuoteAndABackslash()
    {
        const string awkward = "\"Payments\" \\ v2";

        var created = await leadSuites.CreateAsync(banking, SuiteInputs.Named(awkward), null, HttpStatusCode.Created, Cancellation);

        var audit = await SuiteRows.AuditChangesAsync(acme, Cancellation);
        Assert.That(created.Name, Is.EqualTo(awkward));
        Assert.That(audit, Does.ContainKey("suite.created"));
        Assert.That(audit["suite.created"], Does.Contain("TS-4"));
    }

    [Test]
    public async Task Create_Should_NameTheCreatedSuiteInLocation_When_ASuiteIsCreated()
    {
        var response = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("Located"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(
            ApiClient.Header(response, "Location"),
            Is.EqualTo($"/api/v1/projects/{banking}/suites/{ApiClient.Deserialize<Suite>(response).Id}"));
    }

    [Test]
    public async Task Create_Should_ShowTheSuiteInTheNextRead_When_ItIsCreated()
    {
        var created = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Listed"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(await SuiteRows.LiveSuiteIdsAsync(acme, banking, Cancellation), Does.Contain(created.Id));
    }

    [Test]
    public async Task Create_Should_AnswerTheReadShape_When_ASuiteIsCreated()
    {
        var response = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("Shaped"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<Suite>(response);
        Assert.Multiple(() =>
        {
            Assert.That(
                new ServedJson(response.Content!).Names(),
                Is.SupersetOf(new[] { "id", "key", "name", "caseCount", "lifecycleStatus", "preconditions", "postconditions", "lockVersion" }),
                "Suite's required fields per openapi.yaml");
            Assert.That(new ServedJson(response.Content!).Names(), Does.Not.Contain("companyId").And.Not.Contain("projectId"));
            Assert.That(created.CaseCount, Is.Zero);
            Assert.That(created.Preconditions, Is.Empty);
            Assert.That(created.Postconditions, Is.Empty);
        });
    }
}
