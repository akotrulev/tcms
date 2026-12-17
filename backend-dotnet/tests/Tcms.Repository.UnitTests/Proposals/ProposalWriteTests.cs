using Tcms.Repository.Proposals;

namespace Tcms.Repository.UnitTests.Proposals;

[TestFixture]
public sealed class ProposalWriteTests
{
    [Test]
    public void Should_NameAnOutcomeAfterItsType_ForTheSpanTag() =>
        Assert.That(new ProposalWrite.CredentialRefused().Name, Is.EqualTo("credentialrefused"));
}
