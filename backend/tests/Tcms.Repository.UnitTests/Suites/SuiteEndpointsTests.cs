using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Repository.Suites;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>The pieces of the suite endpoints that are decisions and not transport: the <c>If-Match</c> reader and the one refusal mapping.</summary>
[TestFixture]
public sealed class SuiteEndpointsTests
{
    [TestCase(null, true, null)]
    [TestCase("", true, null)]
    [TestCase("   ", true, null)]
    [TestCase("7", true, 7L)]
    [TestCase(" 7 ", true, 7L)]
    [TestCase("\"7\"", true, 7L)]
    [TestCase("+3", true, 3L)]
    [TestCase("not-a-version", false, null)]
    [TestCase("\"\"", false, null)]
    [TestCase("\"", false, null)]
    [TestCase("1.5", false, null)]
    public void Should_ReadTheLockVersionBareOrQuoted_When_IfMatchIsSent(string? header, bool readable, long? expected)
    {
        var ok = SuiteEndpoints.TryParseIfMatch(header, out var version);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.EqualTo(readable));
            Assert.That(version, Is.EqualTo(expected));
        });
    }

    [Test]
    public void Should_AnswerABodilessNotFound_When_TheProjectOrSuiteIsUnreachable() =>
        Assert.That(SuiteEndpoints.Refusal(new SuiteWrite.NotFound(), "create suites"), Is.InstanceOf<IStatusCodeHttpResult>()
            .With.Property("StatusCode").EqualTo(404));

    [Test]
    public void Should_NameThePermissionButNoKey_When_ACallerIsRefused()
    {
        var problem = ((ProblemResult)SuiteEndpoints.Refusal(new SuiteWrite.Forbidden(), "create suites in this project")).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(403));
            Assert.That(problem.Detail, Is.EqualTo("You do not have permission to create suites in this project."));
            Assert.That(problem.Permission, Is.Null);
        });
    }

    [Test]
    public void Should_KeyTheErrorsOnTheirFields_When_ThePayloadIsInvalid()
    {
        var errors = new Dictionary<string, IReadOnlyList<string>> { ["name"] = ["Enter a name."] };

        var problem = ((ProblemResult)SuiteEndpoints.Refusal(new SuiteWrite.Invalid(errors), "x")).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(400));
            Assert.That(problem.Errors!["name"], Is.EqualTo(new[] { "Enter a name." }));
        });
    }

    [Test]
    public void Should_TellTheReaderToReloadTheSuite_When_TheWriteIsStale()
    {
        var problem = ((ProblemResult)SuiteEndpoints.Refusal(new SuiteWrite.Stale(), "x")).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(409));
            Assert.That(problem.Detail, Is.EqualTo("Reload the suite to see the newer version, then reapply your change."));
        });
    }

    [Test]
    public void Should_NameTheCaseCount_When_ADeleteIsRefusedForHeldCases()
    {
        var problem = ((ProblemResult)SuiteEndpoints.Refusal(new SuiteWrite.NotEmpty(4), "x")).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(409));
            Assert.That(problem.Title, Is.EqualTo("Suite is not empty"));
            Assert.That(problem.Detail, Is.EqualTo("This suite still holds 4 cases. Move or delete them first."));
        });
    }

    [Test]
    public void Should_SayCaseInTheSingular_When_OneCaseIsHeld() =>
        Assert.That(SuiteEndpoints.DescribeHeld(1), Is.EqualTo("This suite still holds 1 case. Move or delete them first."));

    [Test]
    public void Should_AnswerAConflictWithTheLaddersSentence_When_AMoveIsRefused()
    {
        var problem = ((ProblemResult)SuiteEndpoints.Refusal(new SuiteWrite.Refused("Submit it for review first."), "x")).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(409));
            Assert.That(problem.Title, Is.EqualTo("Status change refused"));
            Assert.That(problem.Detail, Is.EqualTo("Submit it for review first."));
        });
    }

    [Test]
    public void Should_Throw_When_ASuccessIsRoutedAsAProblem() =>
        Assert.Throws<InvalidOperationException>(() => SuiteEndpoints.Refusal(new SuiteWrite.Deleted(), "x"));
}
