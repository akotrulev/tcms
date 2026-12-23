using Tcms.Repository.Persistence;
using Tcms.Repository.Proposals;

namespace Tcms.Repository.UnitTests.Proposals;

/// <summary>A proposal's stored claims read leniently: a reviewer who cannot see a claim can still reject the proposal.</summary>
[TestFixture]
public sealed class AiProposalServiceTests
{
    private static AiProposal WithVerifies(string? verifies) =>
        AiProposal.File(Guid.Empty, Guid.Empty, Guid.Empty, null, "{}", "T", null, null, verifies, Guid.Empty, null, null, null, null, DateTimeOffset.UnixEpoch);

    [Test]
    public void Should_BeEmpty_When_NoClaimsWereFiled() =>
        Assert.That(AiProposalService.ClaimsOf(WithVerifies(null)), Is.Empty);

    [Test]
    public void Should_ReadTheClaimsAsFiled()
    {
        var page = Guid.Parse("0193f000-0000-7000-8000-00000000f501");
        var block = Guid.Parse("0193f000-0000-7000-8000-00000000f502");

        var claims = AiProposalService.ClaimsOf(WithVerifies($$"""[{"pageId":"{{page}}","blockId":"{{block}}","relationship":"VERIFIES"}]"""));

        Assert.That(claims, Is.EqualTo(new[] { new ProposalClaim(page, block, "VERIFIES") }));
    }

    [Test]
    public void Should_BeEmpty_When_TheColumnCannotBeRead() =>
        Assert.That(AiProposalService.ClaimsOf(WithVerifies("{not json")), Is.Empty);

    [Test]
    public void Should_BeEmpty_When_TheColumnIsJsonNull() =>
        Assert.That(AiProposalService.ClaimsOf(WithVerifies("null")), Is.Empty);
}
