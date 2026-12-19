using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Repository.Cases;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>
/// The Java <c>CaseOwnersNullKeyTest</c>: what comes back tolerates a null key when there is nobody to resolve. A case with no
/// owner looks itself up by null, and a map whose null-key behaviour depended on whether the page happened to name anybody
/// would be a 500 that appears only on data nobody fixtures.
/// </summary>
[TestFixture]
public sealed class CaseOwnersTests
{
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid Ada = Guid.Parse("0193f000-0000-7000-8000-00000000b001");

    [Test]
    public async Task Should_AnswerNullForANullKey_When_ThereIsNobodyToResolve()
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.ResolveAsync(Company, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, UserRef>());

        var resolved = await new CaseOwners(directory).ResolveAsync(Company, [], CancellationToken.None);

        Assert.That(resolved[null], Is.Null);
    }

    [Test]
    public async Task Should_AnswerThePerson_When_TheKeyNamesSomeoneResolved()
    {
        var directory = Substitute.For<IPeopleDirectory>();
        var ada = new UserRef(null, "Ada", "ada@example.test", Ada);
        directory.ResolveAsync(Company, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, UserRef> { [Ada] = ada });

        var resolved = await new CaseOwners(directory).ResolveAsync(Company, [Ada], CancellationToken.None);

        Assert.That(resolved[Ada], Is.SameAs(ada));
    }

    [Test]
    public async Task Should_AnswerNull_When_TheKeyNamesNobodyResolved()
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.ResolveAsync(Company, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, UserRef>());

        var resolved = await new CaseOwners(directory).ResolveAsync(Company, [Ada], CancellationToken.None);

        Assert.That(resolved[Ada], Is.Null);
    }
}
