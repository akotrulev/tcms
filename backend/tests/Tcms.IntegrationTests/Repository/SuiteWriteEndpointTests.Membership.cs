using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class SuiteWriteEndpointTests
{
    [Test]
    public async Task Membership_Should_StoreTheRulesAndTheAddedCases_When_ASuiteIsCreated()
    {
        var response = await leadSuites.CreateRawAsync(
            banking,
            $$"""{"name":"Smoke","tagRules":["smoke","  smoke  ","  "],"caseIds":["{{refundCases[0]}}"]}""",
            null,
            Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<Suite>(response);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(created.TagRules, Is.EqualTo(new[] { "smoke" }), "trimmed and de-duplicated: a rule and a tag match exactly");
            Assert.That(created.CaseIds, Has.Count.EqualTo(1));
            Assert.That(await SuiteRows.TagRulesAsync(acme, created.Id, Cancellation), Is.EqualTo(new[] { "smoke" }));
        });
    }

    [Test]
    public async Task Membership_Should_LeaveItAloneWhenAbsentAndClearItWhenEmpty_When_ASuiteIsRenamed()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Ruled("Claiming", "smoke"), null, HttpStatusCode.Created, Cancellation);

        await leadSuites.UpdateAsync(banking, created.Id, SuiteInputs.Named("Renamed"), null, HttpStatusCode.OK, Cancellation);
        var afterRename = await SuiteRows.TagRulesAsync(acme, created.Id, Cancellation);
        await leadSuites.UpdateAsync(banking, created.Id, SuiteInputs.Ruled("Renamed"), null, HttpStatusCode.OK, Cancellation);
        var afterClear = await SuiteRows.TagRulesAsync(acme, created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(afterRename, Is.EqualTo(new[] { "smoke" }), "a rename must not empty a collection it never mentioned");
            Assert.That(afterClear, Is.Empty);
        });
    }

    [Test]
    public async Task Membership_Should_RefuseASiblingProjectsCase_When_ItIsAdded()
    {
        var refused = await leadSuites.CreateRawAsync(banking, SuiteInputs.Claiming("Borrowing", siblingCase), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseIds"));
    }

    [Test]
    public async Task Membership_Should_CountTheResolvedUnion_When_ASuiteClaimsACaseByTag()
    {
        await Seed.CaseTagAsync(acme, refundCases[0], "smoke", Cancellation);

        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Ruled("Resolving", "smoke"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.CaseCount, Is.EqualTo(1), "the folder files nothing; its one member is the case its rule claims");
    }

    [Test]
    public async Task Validation_Should_KeyABlankNameOnTheNameField_When_ASuiteIsCreated()
    {
        var refused = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named("   "), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"), "the key must match the input's field name or the SPA lands the message nowhere");
    }

    [Test]
    public async Task Validation_Should_RefuseAMissingNameLikeABlankOne_When_TheBodyIsEmpty()
    {
        var refused = await leadSuites.CreateRawAsync(banking, "{}", null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
    }

    [Test]
    public async Task Validation_Should_RefuseAnOverLongNameAndAcceptTheBoundary_When_TheCapIs150()
    {
        var tooLong = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named(new string('x', 151)), null, Cancellation);
        var boundary = await leadSuites.CreateRawAsync(banking, SuiteInputs.Named(new string('x', 150)), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(tooLong.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), tooLong.Content);
            Assert.That(boundary.StatusCode, Is.EqualTo(HttpStatusCode.Created), "an off-by-one cap would say nothing otherwise");
        });
    }

    [Test]
    public async Task Validation_Should_StoreABlankDescriptionAsNull_When_ASuiteIsCreated()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Named("Described") with { Description = "   " }, null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Description, Is.Null, "stored as-is it renders as an empty paragraph, which reads as data loss");
    }
}
