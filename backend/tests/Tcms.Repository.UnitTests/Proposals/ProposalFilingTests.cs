using System.Text.Json;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Proposals;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Proposals;

/// <summary>What can be judged about a proposal without the project's state.</summary>
[TestFixture]
public sealed class ProposalFilingTests
{
    private static readonly Guid Page = Guid.Parse("0193f000-0000-7000-8000-00000000f301");
    private static readonly Guid Block = Guid.Parse("0193f000-0000-7000-8000-00000000f302");

    private static AiProposalBody Body(string? title = "Pay by card", params ProposalClaimBody?[] claims) =>
        new(Request() with { Title = title }, null, claims, null, null, null);

    [Test]
    public void Should_AskForTheCase_When_TheBodyIsMissing() =>
        Assert.That(ProposalFiling.Validate(null).Keys, Is.EqualTo(new[] { "testCase" }));

    [Test]
    public void Should_AskForTheCase_When_TheCaseIsMissing() =>
        Assert.That(ProposalFiling.Validate(new AiProposalBody(null, null, null, null, null, null)).Keys, Is.EqualTo(new[] { "testCase" }));

    [Test]
    public void Should_AcceptAProposalWithATitleAndNoClaims() =>
        Assert.That(ProposalFiling.Validate(new AiProposalBody(Request() with { Title = "Pay by card" }, null, null, null, null, null)), Is.Empty);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_RefuseABlankTitle(string? title) =>
        Assert.That(ProposalFiling.Validate(Body(title)).Keys, Is.EqualTo(new[] { "testCase.title" }));

    [Test]
    public void Should_NameThePageAndTheBlock_When_AClaimLacksThem() =>
        Assert.That(
            ProposalFiling.Validate(Body("T", new ProposalClaimBody(null, null, null))).Keys,
            Is.EquivalentTo(new[] { "verifies[0].pageId", "verifies[0].blockId" }));

    [Test]
    public void Should_RefuseANullClaim() =>
        Assert.That(ProposalFiling.Validate(Body("T", [null])).Keys, Is.EquivalentTo(new[] { "verifies[0].pageId", "verifies[0].blockId" }));

    [TestCase("VERIFIES")]
    [TestCase("derived_from")]
    [TestCase(" References ")]
    [TestCase(null)]
    public void Should_AcceptAKnownRelationshipInAnyCaseOrNone(string? relationship) =>
        Assert.That(ProposalFiling.Validate(Body("T", new ProposalClaimBody(Page, Block, relationship))), Is.Empty);

    [Test]
    public void Should_RefuseAnUnknownRelationshipByItsIndex() =>
        Assert.That(
            ProposalFiling.Validate(Body("T", new ProposalClaimBody(Page, Block, "VERIFIES"), new ProposalClaimBody(Page, Block, "LOVES"))).Keys,
            Is.EqualTo(new[] { "verifies[1].relationship" }));

    [Test]
    public void Should_KeepTheRelationshipAsTheProposerSpelledIt_When_ClaimsAreStored()
    {
        var claims = ProposalFiling.ClaimsOf(Body("T", new ProposalClaimBody(Page, Block, "verifies")));

        Assert.That(claims, Is.EqualTo(new[] { new ProposalClaim(Page, Block, "verifies") }));
    }

    [Test]
    public void Should_StoreNoClaims_When_NoneWereMade() =>
        Assert.That(ProposalFiling.ClaimsOf(new AiProposalBody(Request() with { Title = "T" }, null, null, null, null, null)), Is.Empty);

    [Test]
    public void Should_IgnoreACallersVerdictSource_When_TheBodyIsRead()
    {
        var body = JsonSerializer.Deserialize<AiProposalBody>(
            """{"testCase":{"title":"T"},"verdict":"GROUNDED","verdictSource":"TCMS_VERIFIED"}""", Tcms.Http.TcmsJson.Options);

        Assert.That(body!.Verdict, Is.EqualTo(ProposalVerdict.GROUNDED));
    }
}
