using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseDetailEndpointTests
{
    [Test]
    public async Task Access_Should_AnswerNotFound_When_ACaseInAnUngrantedProjectIsAskedThroughAGrantedOnesPath()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["mobile"], Cancellation);

        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.NotFound),
            "a lookup by case id alone answers 200 with the whole case, and every cross-company test still passes: the row genuinely is in the caller's company");
    }

    [Test]
    public async Task Access_Should_ServeThatSameCase_When_TheCallerHoldsItsProject()
    {
        var response = await Api.Cases(admin).GetRawAsync(world.Mobile, world.Cases["mobile"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "without this the refusal above passes against an endpoint that 404s on everything");
    }

    [Test]
    public async Task Access_Should_AnswerNotFound_When_AMemberHoldsNoGrant()
    {
        var response = await Api.Cases(noGrant).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the rows are in this caller's company, so no cross-company assertion can catch a gate that checks only tenancy");
    }

    [Test]
    public async Task Access_Should_ServeTheCase_When_ACompanyAdminHoldsAGrantWithNoProjectId()
    {
        var response = await Api.Cases(admin).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Access_Should_AnswerNotFoundWithNoBody_When_AnotherClientAsksForThisClientsCase()
    {
        var response = await Api.Cases(outsider).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(ApiClient.Body(response), Is.Empty, "nothing of this client's leaks");
        });
    }

    [Test]
    public async Task Access_Should_AnswerNotFound_When_ThisClientAsksForTheOtherClientsCaseThroughItsOwnProject()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["umbra"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Access_Should_AnswerNotFoundNotATombstone_When_TheCaseIsSoftDeleted()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["deleted"], Cancellation);

        Assert.That(
            response.StatusCode,
            Is.EqualTo(HttpStatusCode.NotFound),
            "the row survives because past runs pin the version they executed: a reason to keep the row, not to keep offering a screen that edits, executes and links it");
    }

    [Test]
    public async Task Access_Should_AnswerAllFourFailuresIdentically_When_EachIsAsked()
    {
        var missing = await Api.Cases(lead).GetRawAsync(world.Banking, Ids.NewId(), Cancellation);
        var ungranted = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["mobile"], Cancellation);
        var foreign = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["umbra"], Cancellation);
        var deleted = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["deleted"], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { missing.StatusCode, ungranted.StatusCode, foreign.StatusCode, deleted.StatusCode },
                Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
                "anything that told them apart would make the endpoint an oracle for case ids in projects the caller cannot open");
            Assert.That(
                new[] { ApiClient.Body(missing), ApiClient.Body(ungranted), ApiClient.Body(foreign), ApiClient.Body(deleted) },
                Has.All.Empty,
                "the same status and the same empty body: a different content length is a distinguishable answer too");
        });
    }

    [Test]
    public async Task Access_Should_RefuseTheProjectBeforeLookingAtTheCase_When_TheProjectIsUnreachable()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Mobile, world.Cases["mobile"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Access_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Cases(string.Empty).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Flake_Should_ServeAnExplicitNull_When_TheRecomputeNeverReachedTheCase()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["bare"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = new ServedJson(response.Content!);
        Assert.Multiple(() =>
        {
            Assert.That(served.Names(), Does.Contain("flake"), "required by openapi.yaml: an absent key reads as a field the server forgot");
            Assert.That(served.NullNames(), Does.Contain("flake"));
        });
    }

    [Test]
    public async Task Flake_Should_CarryTheCountsTheScoreAndTheCells_When_TheRowIsScored()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        var flake = body.Flake!;
        Assert.Multiple(() =>
        {
            Assert.That(flake.CaseId, Is.EqualTo(world.Cases["full"]));
            Assert.That(flake.Executions, Is.EqualTo(12));
            Assert.That(flake.Transitions, Is.EqualTo(9));
            Assert.That(flake.Alternations, Is.EqualTo(4));
            Assert.That(flake.Cells, Is.EqualTo(2));
            Assert.That(flake.FlakeScore, Is.EqualTo(0.4444));
            Assert.That(flake.ComputedAt, Is.Not.EqualTo(default(DateTimeOffset)), "what tells 'not flaky' from 'nobody has looked at it'");
        });
    }

    [Test]
    public async Task Flake_Should_TellANullScoreFromAZero_When_TheCountsShipBesideIt()
    {
        var unscored = (await Api.Cases(lead).GetAsync(world.Banking, world.Cases["gherkin"], HttpStatusCode.OK, Cancellation)).Flake;
        var stable = (await Api.Cases(lead).GetAsync(world.Banking, world.Cases["bystander"], HttpStatusCode.OK, Cancellation)).Flake;

        Assert.Multiple(() =>
        {
            Assert.That(unscored, Is.Not.Null, "a row EXISTS: this is not the never-scored state");
            Assert.That(unscored!.FlakeScore, Is.Null, "null (below the evidence floor) and 0 (measured 38 times and evidently stable) are opposite claims");
            Assert.That(unscored.Executions, Is.EqualTo(3), "the counts are what let a client render 'not enough to score' rather than an unexplained blank");
            Assert.That(unscored.Transitions, Is.EqualTo(2));
            Assert.That(stable!.FlakeScore, Is.EqualTo(0.0));
            Assert.That(stable.Transitions, Is.EqualTo(38));
        });
    }

    [Test]
    public async Task Flake_Should_NameTheDeciderThroughThisCompanysMembership_When_TheCaseIsQuarantined()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        var by = body.Flake!.QuarantinedBy;
        Assert.Multiple(() =>
        {
            Assert.That(by!.Id, Is.EqualTo(world.Lead));
            Assert.That(by.DisplayName, Is.EqualTo("L. Lead of Acme"), "the membership label, not the account's canonical name: an id makes the record present and unreviewable");
        });
    }

    [Test]
    public async Task Flake_Should_NameNobodyAndKeepNoReason_When_TheRowIsReleased()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["bystander"], HttpStatusCode.OK, Cancellation);

        var flake = body.Flake!;
        Assert.Multiple(() =>
        {
            Assert.That(flake.Quarantined, Is.False);
            Assert.That(flake.QuarantinedBy, Is.Null);
            Assert.That(flake.QuarantinedAt, Is.Null);
            Assert.That(flake.QuarantineReason, Is.Null);
        });
    }

    [Test]
    public async Task Flake_Should_StayOffTheGrid_When_TheListIsRead()
    {
        var response = await Api.Cases(lead).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = new ServedJson(response.Content!).ItemNamesIn("items");
        Assert.Multiple(() =>
        {
            Assert.That(served, Is.Not.Empty);
            Assert.That(served, Does.Not.Contain("flake"), "a per-row join on the hottest read in the product for a column no grid draws: if one is ever wanted that is a decision, and this is where it is made");
        });
    }
}
