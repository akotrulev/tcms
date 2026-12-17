using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/tags</c> — the tags in use, which both tag controls and a plan's sections complete from. Ported
/// from <c>backend/src/test/java/com/tcms/repository/TagEndpointTest.java</c>.
/// </summary>
/// <remarks>
/// What the Java class caught: counting through soft-deleted cases (a tag whose only case was deleted would appear at all); a
/// sibling project's tags leaking in, because <c>case_tag</c> has a company and no project, so RLS alone bounds the read to the
/// company; an unstable order between two tags that tie on count; an untagged project treated as an error; and a <c>403</c>
/// where a <c>404</c> belongs, which would make the route an oracle for another client's project ids. Not in the Java class and
/// added here: the anonymous <c>401</c> every endpoint owes a test.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class TagEndpointTests : BothBackendsTest
{
    private TagWorld world = null!;
    private string engineer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheTags()
    {
        world = await new TagSeeder(Seed).SeedAsync(Cancellation);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Membership_Should_CountLiveCasesOnly_When_ADeletedCaseCarriesTheSameTag()
    {
        var tags = await Api.Tags(engineer).ListAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(tags.Single(usage => usage.Tag == "smoke").CaseCount, Is.EqualTo(2), "a count through the deleted case reads 3");
            Assert.That(
                tags.Select(usage => usage.Tag),
                Does.Not.Contain("retired"),
                "`retired` is carried only by the deleted case: absent entirely, not present with a count of zero");
        });
    }

    [Test]
    public async Task Membership_Should_AnswerAnEmptyList_When_TheProjectIsUntagged()
    {
        var tags = await Api.Tags(engineer).ListAsync(world.Empty, HttpStatusCode.OK, Cancellation);

        Assert.That(tags, Is.Empty, "an author who gets no tags can still type one; a 404 would read as the control being broken");
    }

    [Test]
    public async Task Membership_Should_ServeTheTagAndItsCountAndNothingElse_When_TheListIsRead()
    {
        var response = await Api.Tags(engineer).ListRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).ItemNames(), Is.EquivalentTo(new[] { "tag", "caseCount" }));
    }

    [Test]
    public async Task Ordering_Should_PutMostUsedFirstThenAlphabetical_When_TwoTagsTieOnCount()
    {
        var tags = await Api.Tags(engineer).ListAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            tags.Select(usage => usage.Tag),
            Is.EqualTo(new[] { "checkout", "smoke", "regression" }),
            "checkout=2, smoke=2, regression=1: the tie is what makes the second sort key observable");
    }

    [Test]
    public async Task Ordering_Should_RepeatTheSameOrder_When_TheListIsReadTwice()
    {
        var first = await Api.Tags(engineer).ListAsync(world.Banking, HttpStatusCode.OK, Cancellation);
        var second = await Api.Tags(engineer).ListAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(second.Select(usage => usage.Tag), Is.EqualTo(first.Select(usage => usage.Tag)));
    }

    [Test]
    public async Task Isolation_Should_LeaveASiblingProjectsTagsOut_When_TheCompanyHoldsAnotherProject()
    {
        var tags = await Api.Tags(engineer).ListAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                tags.Select(usage => usage.Tag),
                Does.Not.Contain("mobile-only"),
                "without the join to the case this serves every project's tags in the company");
            Assert.That(
                tags.Single(usage => usage.Tag == "checkout").CaseCount,
                Is.EqualTo(2),
                "the sibling's case carries `checkout` too: a missing project predicate shows up as 3, not as a new row");
        });
    }

    [Test]
    public async Task Isolation_Should_LeaveAnotherCompanysTagsOut_When_TheListIsRead()
    {
        var tags = await Api.Tags(engineer).ListAsync(world.Banking, HttpStatusCode.OK, Cancellation);

        Assert.That(tags.Select(usage => usage.Tag), Does.Not.Contain("umbra-only"));
    }

    [Test]
    public async Task Isolation_Should_AnswerNotFound_When_TheCallerHoldsNoGrantOnThatProject()
    {
        var response = await Api.Tags(engineer).ListRawAsync(world.Mobile, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 confirms the id names something real");
    }

    [Test]
    public async Task Isolation_Should_AnswerNotFound_When_TheCallerIsAMemberHoldingNoGrant()
    {
        var response = await Api.Tags(noGrant).ListRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Isolation_Should_AnswerNotFound_When_TheProjectBelongsToAnotherCompany()
    {
        var response = await Api.Tags(outsider).ListRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Isolation_Should_AnswerNotFound_When_TheProjectDoesNotExist()
    {
        var response = await Api.Tags(engineer).ListRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Gates_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Tags(string.Empty).ListRawAsync(world.Banking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
