using Tcms.Http.Contract;

namespace Tcms.Project.UnitTests;

/// <summary>A request to review: exactly one assignee, a person who can see the project and did not submit it, or a team that exists.</summary>
[TestFixture]
public sealed class ReviewAssigneeEditTests
{
    private static readonly Guid Submitter = TestIds.Next();

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(ReviewAssigneeEdit.Outcome outcome) =>
        outcome is ReviewAssigneeEdit.Outcome.Invalid invalid ? invalid.Errors : new Dictionary<string, IReadOnlyList<string>>();

    private static ReviewAssigneeEdit.Outcome Validate(ReviewAssignmentBody? body, bool reaches = true, TeamRef? team = null) =>
        ReviewAssigneeEdit.Validate(body, ReviewTestRows.Open(Submitter), reaches, team);

    [Test]
    public void Should_AskThePerson_When_TheyCanSeeTheProjectAndDidNotSubmitIt()
    {
        var engineer = TestIds.Next();

        Assert.That(Validate(new ReviewAssignmentBody(engineer, null)), Is.EqualTo(new ReviewAssigneeEdit.Outcome.Valid(new ReviewAssigneeEdit(engineer, null))));
    }

    [Test]
    public void Should_AskTheTeam_When_ItExists()
    {
        var team = new TeamRef(TestIds.Next(), "QA");

        Assert.That(Validate(new ReviewAssignmentBody(null, team.Id), team: team), Is.EqualTo(new ReviewAssigneeEdit.Outcome.Valid(new ReviewAssigneeEdit(null, team.Id))));
    }

    [Test]
    public void Should_RefuseUserId_When_BothAreNamed() =>
        Assert.That(ErrorsOf(Validate(new ReviewAssignmentBody(TestIds.Next(), TestIds.Next())))["userId"],
            Is.EqualTo(new[] { "Ask either one person or one team to review, not both." }));

    [Test]
    public void Should_RefuseUserId_When_NeitherIsNamed() =>
        Assert.That(ErrorsOf(Validate(null)).Keys, Is.EqualTo(new[] { "userId" }));

    [Test]
    public void Should_RefuseUserId_When_ThePersonCannotSeeTheProject() =>
        Assert.That(ErrorsOf(Validate(new ReviewAssignmentBody(TestIds.Next(), null), reaches: false))["userId"],
            Is.EqualTo(new[] { "That person cannot see this project, so they cannot review it." }));

    [Test]
    public void Should_RefuseUserId_When_ThePersonSubmittedIt() =>
        Assert.That(ErrorsOf(Validate(new ReviewAssignmentBody(Submitter, null)))["userId"],
            Is.EqualTo(new[] { "They submitted this for review, so their own review would not count towards it." }));

    [Test]
    public void Should_RefuseTeamId_When_TheTeamDidNotResolve() =>
        Assert.That(ErrorsOf(Validate(new ReviewAssignmentBody(null, TestIds.Next())))["teamId"],
            Is.EqualTo(new[] { "That team no longer exists." }));
}
