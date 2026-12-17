using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/step-suggestions</c> — the corpus the step editor completes from, its ranking, and what must never be
/// in it. Ported from <c>backend/src/test/java/com/tcms/repository/StepSuggestionEndpointTest.java</c>, one .NET group of tests per
/// Java nested class (<c>Ranking_</c>, <c>Membership_</c>, <c>Isolation_</c>, <c>Query_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: counting step rows instead of distinct cases (the fixture writes one triple three times in one case, so a
/// row count reads 5 where the answer is 3); counting through soft-deleted cases (4); grouping on the action alone (two steps share an
/// action and differ in expected result); a sibling project's steps leaking in (only <c>project_id</c> separates them); an id served
/// beside the text (a suggestion is text to copy, not an entity to reference); and Gherkin steps excluded. A search term's <c>%</c> is
/// literal; the literals of the corpus are the Java's. Each test seeds two fresh companies.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class StepSuggestionEndpointTests : BothBackendsTest
{
    private StepSuggestionWorld world = null!;
    private string engineer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheCorpus()
    {
        world = await new StepSuggestionSeeder(Seed).SeedAsync(Cancellation);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Ranking_Should_CountDistinctLiveCasesAndNeverStepRows_When_TheCorpusIsRead()
    {
        var written = await CaseWrites.StepsOfAsync(world.Acme, world.CaseOne, Cancellation);
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                written.Count(step => step.Action == StepSuggestionSeeder.AAction),
                Is.EqualTo(3),
                "the fixture writes the triple three times in one case, or the distinct-case assertion below stops being able to fail");
            Assert.That(
                corpus.Single(suggestion => suggestion.Action == StepSuggestionSeeder.AAction && suggestion.ExpectedResult == StepSuggestionSeeder.AResult).UseCount,
                Is.EqualTo(3),
                "a row count reads 5 and a count through the deleted case 4");
            Assert.That(corpus.Single(suggestion => suggestion.Action == StepSuggestionSeeder.CAction).UseCount, Is.EqualTo(2));
            Assert.That(corpus.Single(suggestion => suggestion.ExpectedResult == StepSuggestionSeeder.BResult).UseCount, Is.EqualTo(1));
            Assert.That(corpus[0].Action, Is.EqualTo(StepSuggestionSeeder.AAction), "the most-used triple sorts first, or the corpus opens on what somebody wrote yesterday");
        });
    }

    [Test]
    public async Task Membership_Should_OfferTheSameActionTwice_When_ItsExpectedResultsDiffer()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, null, HttpStatusCode.OK, Cancellation);

        var loginRows = corpus.Where(suggestion => suggestion.Action == StepSuggestionSeeder.AAction).ToList();

        Assert.That(
            loginRows.Select(suggestion => suggestion.ExpectedResult),
            Is.EquivalentTo(new[] { StepSuggestionSeeder.AResult, StepSuggestionSeeder.BResult }),
            "grouping on the action alone collapses these and fills the author's field with whichever one won");
    }

    [Test]
    public async Task Membership_Should_IncludeAGherkinStep_When_OneTableServesBothFormats()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, null, HttpStatusCode.OK, Cancellation);

        Assert.That(corpus.Select(suggestion => suggestion.Action), Does.Contain(StepSuggestionSeeder.FAction), "a keyword predicate nobody asked for hides the corpus of every project that writes Gherkin");
    }

    [Test]
    public async Task Membership_Should_LeaveOutAStepOnlyADeletedCaseUses_When_TheCorpusIsRead()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, null, HttpStatusCode.OK, Cancellation);

        Assert.That(corpus.Select(suggestion => suggestion.Action), Does.Not.Contain(StepSuggestionSeeder.GAction), "retiring a case stops the endpoint offering its step text");
    }

    [Test]
    public async Task Membership_Should_ServeTheTextAndTheCountAndNoId_When_TheCorpusIsRead()
    {
        var response = await Api.StepSuggestions(engineer).ListRawAsync(world.Banking, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            new ServedJson(ApiClient.Body(response)).ItemNames(),
            Is.EquivalentTo(new[] { "action", "testData", "expectedResult", "useCount" }),
            "an id here is the first half of a linkage this product decided not to have");
    }

    [Test]
    public async Task Membership_Should_Answer200WithAnEmptyArray_When_TheProjectHasNoCases()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Empty, null, HttpStatusCode.OK, Cancellation);

        Assert.That(corpus, Is.Empty, "an author who gets no suggestions can still write the step by hand; a 404 reads as the editor being broken");
    }

    [Test]
    public async Task Isolation_Should_LeaveASiblingProjectsStepsOutAndUncounted_When_TheCompanyHoldsAnotherProject()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(corpus.Select(suggestion => suggestion.Action), Does.Not.Contain(StepSuggestionSeeder.MobileOnlyAction));
            Assert.That(
                corpus.Single(suggestion => suggestion.Action == StepSuggestionSeeder.AAction && suggestion.ExpectedResult == StepSuggestionSeeder.AResult).UseCount,
                Is.EqualTo(3),
                "the sibling's case uses this exact triple too: a missing project predicate shows up as 4 rather than as a new row");
        });
    }

    [Test]
    public async Task Isolation_Should_LeaveAnotherCompanysStepsOut_When_TheCorpusIsRead()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, null, HttpStatusCode.OK, Cancellation);

        Assert.That(corpus.Select(suggestion => suggestion.Action), Does.Not.Contain(StepSuggestionSeeder.UmbraOnlyAction));
    }

    [Test]
    public async Task Isolation_Should_Answer404AndNever403_When_TheCallerHoldsNoGrantOnTheProject()
    {
        var sibling = await Api.StepSuggestions(engineer).ListRawAsync(world.Mobile, null, Cancellation);
        var noGrantOnBanking = await Api.StepSuggestions(noGrant).ListRawAsync(world.Banking, null, Cancellation);
        var foreign = await Api.StepSuggestions(outsider).ListRawAsync(world.Banking, null, Cancellation);
        var unknown = await Api.StepSuggestions(engineer).ListRawAsync(Ids.NewId(), null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(sibling.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would make this endpoint an oracle for another client's project ids");
            Assert.That(noGrantOnBanking.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Isolation_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.StepSuggestions(string.Empty).ListRawAsync(world.Banking, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Query_Should_MatchACaseInsensitiveSubstringOfTheAction_When_AFragmentIsGiven()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, "log in", HttpStatusCode.OK, Cancellation);

        Assert.That(corpus, Is.Not.Empty);
        Assert.That(corpus.Select(suggestion => suggestion.Action), Is.All.EqualTo(StepSuggestionSeeder.AAction), "a typeahead that refuses 'log in' for 'Log in as admin' is one nobody uses");
    }

    [Test]
    public async Task Query_Should_SearchForThePercentCharacter_When_TheFragmentContainsOne()
    {
        var corpus = await Api.StepSuggestions(engineer).ListAsync(world.Banking, "100%", HttpStatusCode.OK, Cancellation);

        Assert.That(corpus, Is.Not.Empty);
        Assert.That(corpus.Select(suggestion => suggestion.Action), Is.All.EqualTo(StepSuggestionSeeder.DAction), "unescaped, 100% is the pattern %100%% and still matches 'Refund 1000 EUR': the near-miss row is what makes this able to fail");
    }

    [Test]
    public async Task Query_Should_ServeTheWholeCorpus_When_TheFragmentIsBlank()
    {
        var everything = await Api.StepSuggestions(engineer).ListAsync(world.Banking, null, HttpStatusCode.OK, Cancellation);

        var blank = await Api.StepSuggestions(engineer).ListAsync(world.Banking, "   ", HttpStatusCode.OK, Cancellation);

        Assert.That(blank.Select(suggestion => suggestion.Action), Is.EqualTo(everything.Select(suggestion => suggestion.Action)));
    }
}
