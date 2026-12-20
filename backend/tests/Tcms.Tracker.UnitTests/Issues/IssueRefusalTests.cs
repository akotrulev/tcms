using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>The refusals answered before a row is read, so no database is opened.</summary>
[TestFixture]
public sealed class IssueRefusalTests
{
    private static IReadOnlyList<string> FieldsOf(IResult result) =>
        ((ProblemResult)result).Problem.Errors?.Keys.ToList() ?? [];

    [Test]
    public async Task Should_AskForAProject_When_ACreateNamesNone()
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var writes = scope.ServiceProvider.GetRequiredService<IssueWriteService>();
        var body = new IssueBody(null, null, "A title", null, null, null, null, null, null, null, null, null, null, null, null, null);

        var outcome = await writes.CreateAsync(default, body, null, CancellationToken.None);

        Assert.That(((IssueWrite.Invalid)outcome).Errors["projectId"], Is.EqualTo(new[] { "Choose a project." }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Should_Answer501_When_TheListIsFilteredByBlocked(bool blocked)
    {
        var query = new IssueListParameters(Guid.Empty, null, null, null, null, null, null, null, null, null, blocked);
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var result = await IssueEndpoints.ListAsync(
            query, new DefaultHttpContext(), scope.ServiceProvider.GetRequiredService<IssueService>(), CancellationToken.None);

        Assert.That(((ProblemResult)result).Problem.Type, Is.EqualTo(ProblemResults.NotImplementedType));
    }

    [Test]
    public async Task Should_Answer501_When_ACreateNamesAStatus()
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var body = new IssueBody(Guid.Empty, Guid.Empty, "A title", null, null, null, null, null, null, null, null, null, null, null, null, Guid.Empty);

        var result = await IssueEndpoints.CreateAsync(
            body, new DefaultHttpContext(), scope.ServiceProvider.GetRequiredService<IssueWriteService>(), CancellationToken.None);

        Assert.That(((ProblemResult)result).Problem.Type, Is.EqualTo(ProblemResults.NotImplementedType));
    }

    [TestCase("EPICS")]
    [TestCase("")]
    [TestCase("1")]
    public async Task Should_NameTheLevelField_When_TheListAsksForAnUnknownLevel(string level)
    {
        var query = new IssueListParameters(default, level, null, null, null, null, null, null, null, null, null);
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var result = await IssueEndpoints.ListAsync(
            query, new DefaultHttpContext(), scope.ServiceProvider.GetRequiredService<IssueService>(), CancellationToken.None);

        Assert.That(FieldsOf(result), Is.EqualTo(new[] { "level" }));
    }

    [TestCase("[1]")]
    [TestCase("null")]
    [TestCase("""{"estimateHours":"soon"}""")]
    public async Task Should_NameTheBody_When_APatchCannotBeReadAsAnIssue(string json)
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();
        using var document = JsonDocument.Parse(json);

        var result = await IssueEndpoints.UpdateAsync(
            "ACME-1", document.RootElement, new DefaultHttpContext(),
            scope.ServiceProvider.GetRequiredService<IssueWriteService>(), CancellationToken.None);

        Assert.That(FieldsOf(result), Is.EqualTo(new[] { "body" }));
    }

    [Test]
    public async Task Should_AnswerNothingWithoutReading_When_TheSearchTextIsBlank()
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var search = scope.ServiceProvider.GetRequiredService<IssueSearchService>();

        Assert.That(await search.SearchAsync(default, "   ", null, CancellationToken.None), Is.Empty);
    }

    [TestCase(1, "It holds 1 other issue.")]
    [TestCase(3, "It holds 3 other issues.")]
    public void Should_CountTheChildren_When_ADeleteIsRefused(int count, string opening)
    {
        var result = IssueEndpoints.Refusal(new IssueWrite.HasChildren(count), "delete issues in this project");

        Assert.That(((ProblemResult)result).Problem.Detail, Does.StartWith(opening));
    }

    [Test]
    public void Should_NameTheAction_When_TheCallerMayNotWrite()
    {
        var result = IssueEndpoints.Refusal(new IssueWrite.Forbidden(), "edit issues in this project");

        Assert.That(
            ((ProblemResult)result).Problem.Detail, Is.EqualTo("You do not have permission to edit issues in this project."));
    }

    [Test]
    public void Should_Answer409_When_AnotherWriteLandedFirst() =>
        Assert.That(((ProblemResult)IssueEndpoints.Refusal(new IssueWrite.Stale(), "edit")).Problem.Status, Is.EqualTo(409));

    [Test]
    public void Should_Answer404_When_TheIssueIsNotReachable() =>
        Assert.That(IssueEndpoints.Refusal(new IssueWrite.NotFound(), "edit"), Is.InstanceOf<NotFound>());

    [TestCase("epic-has-no-stack")]
    [TestCase("stack-archived")]
    [TestCase("release-needs-stack")]
    [TestCase("release-not-open")]
    [TestCase("release-wrong-stack")]
    [TestCase("release-frozen")]
    public void Should_AnswerA422WithTheRulesType_When_APlacementRuleRefuses(string type)
    {
        var problem = ((ProblemResult)IssueEndpoints.Refusal(new IssueWrite.Refused(type, "why"), "edit")).Problem;

        Assert.That((problem.Status, problem.Type, problem.Detail), Is.EqualTo((422, type, "why")));
    }

    [Test]
    public void Should_Throw_When_ASuccessIsMappedAsARefusal() =>
        Assert.Throws<InvalidOperationException>(() => IssueEndpoints.Refusal(new IssueWrite.Deleted(), "delete"));
}
