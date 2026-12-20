using System.Collections.Immutable;
using NSubstitute;
using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;

namespace Tcms.Execution.UnitTests;

/// <summary>
/// <see cref="ExecutionPeople"/> answers an index that tolerates a null id, whatever the directory handed back. Ported from
/// <c>backend/src/test/java/com/tcms/execution/PeopleResolutionNullKeyTest.java</c>: a run with nobody assigned and nobody
/// executed must render as any other.
/// </summary>
[TestFixture]
public sealed class PeopleResolutionNullKeyTests
{
    [Test]
    public async Task Should_AnswerNull_When_TheIdIsNullAndThereIsNobodyToResolve()
    {
        var company = new Guid("a0000000-0000-4000-8000-000000000001");
        var directory = Substitute.For<IPeopleDirectory>();
        directory.ResolveAsync(company, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyDictionary<Guid, UserRef>>(ImmutableDictionary<Guid, UserRef>.Empty));
        var people = new ExecutionPeople(Substitute.For<ICompanyMembershipRepository>(), directory);

        var resolved = await people.ResolveAsync(company, [], CancellationToken.None);

        Assert.That(resolved[null], Is.Null);
    }
}
