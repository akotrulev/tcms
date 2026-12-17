using Tcms.Repository.Proposals;

namespace Tcms.Repository.UnitTests.Proposals;

/// <summary>Whether a claim's block is still a live statement of the project, on the page the proposal named.</summary>
[TestFixture]
public sealed class ProposalClaimsTests
{
    private static readonly Guid PageA = Guid.Parse("0193f000-0000-7000-8000-00000000f701");
    private static readonly Guid PageB = Guid.Parse("0193f000-0000-7000-8000-00000000f702");
    private static readonly Guid Block = Guid.Parse("0193f000-0000-7000-8000-00000000f703");
    private static readonly Guid Gone = Guid.Parse("0193f000-0000-7000-8000-00000000f704");

    [Test]
    public void Should_FindNoFault_When_EveryBlockIsOnTheNamedPage() =>
        Assert.That(ProposalClaims.Judge([new ProposalClaim(PageA, Block, null)], new Dictionary<Guid, Guid> { [Block] = PageA }), Is.Empty);

    [Test]
    public void Should_FindNoFault_When_NothingIsClaimed() =>
        Assert.That(ProposalClaims.Judge([], new Dictionary<Guid, Guid>()), Is.Empty);

    [Test]
    public void Should_SayTheRequirementIsGone_When_TheBlockIsNotInTheProject()
    {
        var errors = ProposalClaims.Judge([new ProposalClaim(PageA, Gone, null)], new Dictionary<Guid, Guid> { [Block] = PageA });

        Assert.That(errors["verifies[0].blockId"], Is.EqualTo(new[] { "This requirement is no longer in this project's documentation. Remove the claim, or reject the proposal." }));
    }

    [Test]
    public void Should_SayTheBlockIsOnAnotherPage_When_ThePageDiffers()
    {
        var errors = ProposalClaims.Judge([new ProposalClaim(PageB, Block, null)], new Dictionary<Guid, Guid> { [Block] = PageA });

        Assert.That(errors["verifies[0].blockId"], Is.EqualTo(new[] { "This block is not on the page the proposal named. Remove the claim, or reject the proposal." }));
    }

    [Test]
    public void Should_KeyEachFaultByItsClaimIndex_When_OnlyTheSecondFails()
    {
        var errors = ProposalClaims.Judge(
            [new ProposalClaim(PageA, Block, null), new ProposalClaim(PageA, Gone, null)], new Dictionary<Guid, Guid> { [Block] = PageA });

        Assert.That(errors.Keys, Is.EqualTo(new[] { "verifies[1].blockId" }));
    }
}
