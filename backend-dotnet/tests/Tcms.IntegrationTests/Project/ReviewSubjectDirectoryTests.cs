using Tcms.IntegrationTests.Harness;
using Tcms.Project;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// The review subject port has exactly one <see cref="IReviewSubjectDirectory"/> per <see cref="ReviewSubjectType"/>, and a
/// subject that does not resolve is "no such artifact" rather than a fault. Ported from
/// <c>backend/src/test/java/com/tcms/project/ReviewSubjectDirectoryTest.java</c>.
/// </summary>
/// <remarks>
/// DotnetOnly: it resolves the port from the host's container, as the Java autowired the bean list. The rows are computed
/// from the enum (<see cref="ReviewSubjectRows"/>), so a fifth member fails here the moment it is added; each row is the
/// <c>Awaits-0NN</c> of the plan that ports its directory. Java's two assertions — every member has a directory, none has
/// two — are one per row here: exactly one.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ReviewSubjectDirectoryTests : DotnetOnlyTest
{
    private ReviewSubjectFlow Subjects => new(App);

    [TestCaseSource(typeof(ReviewSubjectRows))]
    public void Should_HaveExactlyOneDirectory_When_TheSubjectTypeIs(ReviewSubjectType subjectType)
    {
        Assert.That(
            Subjects.DirectoriesClaiming(subjectType),
            Is.EqualTo(1),
            $"{subjectType}: none is a notice that can only name a UUID; two is a coin toss over which table is read");
    }

    [TestCaseSource(typeof(ReviewSubjectRows))]
    public async Task Should_AnswerNothing_When_TheSubjectDoesNotResolve(ReviewSubjectType subjectType)
    {
        var company = await Seed.CompanyAsync(Cancellation);

        var found = await Subjects.DescribeAsync(company, subjectType, Ids.NewId(), Ids.NewId(), Cancellation);

        Assert.That(found, Is.Null, $"{subjectType}: a review outlives its subject, so the handler asks about deleted things");
    }
}
