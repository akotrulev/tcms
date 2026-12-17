using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Conditions;
using ConditionEntity = Tcms.Repository.Persistence.Condition;
using ConditionView = Tcms.Http.Contract.Condition;

namespace Tcms.Repository.UnitTests.Conditions;

/// <summary>The pieces of the library endpoints that are decisions and not transport: the one mapping both writers share, the view, and the type filter's refusal.</summary>
[TestFixture]
public sealed class ConditionEndpointsTests
{
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000d201");
    private static readonly Guid Entry = Guid.Parse("0193f000-0000-7000-8000-00000000d202");
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000d203");
    private static readonly Guid Author = Guid.Parse("0193f000-0000-7000-8000-00000000d204");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static ConditionView View() => new(["Open the app"], Entry, 0, 0, "Log in", ConditionType.PRE, 0);

    private static int StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode ?? 200;

    [Test]
    public void Should_Answer201AtTheListAndNotAtAPathThatServesNoGet_When_AnEntryIsCreated()
    {
        var served = View();

        var result = ConditionEndpoints.Rendered(new ConditionWrite.Created(served), Project);

        Assert.Multiple(() =>
        {
            Assert.That(StatusOf(result), Is.EqualTo(201));
            Assert.That(((IValueHttpResult)result).Value, Is.SameAs(served));
            Assert.That(((Created<ConditionView>)result).Location, Is.EqualTo($"/api/v1/projects/{Project:D}/conditions?created={Entry:D}"));
        });
    }

    [Test]
    public void Should_Answer200WithTheEntry_When_AnEntryIsEdited() =>
        Assert.That(StatusOf(ConditionEndpoints.Rendered(new ConditionWrite.Updated(View()), Project)), Is.EqualTo(200));

    [Test]
    public void Should_AnswerABodilessNotFound_When_TheProjectOrEntryIsUnreachable() =>
        Assert.That(StatusOf(ConditionEndpoints.Rendered(new ConditionWrite.NotFound(), Project)), Is.EqualTo(404));

    [Test]
    public void Should_RefuseWithoutNamingAKey_When_TheCallerCannotManageTheLibrary()
    {
        var problem = ((ProblemResult)ConditionEndpoints.Rendered(new ConditionWrite.Forbidden(), Project)).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(403));
            Assert.That(problem.Detail, Is.EqualTo("You do not have permission to maintain the condition library in this project."));
            Assert.That(problem.Permission, Is.Null);
        });
    }

    [Test]
    public void Should_KeyTheErrorsOnTheirFields_When_ThePayloadIsInvalid()
    {
        var errors = new Dictionary<string, IReadOnlyList<string>> { ["title"] = ["Enter a title."] };

        var problem = ((ProblemResult)ConditionEndpoints.Rendered(new ConditionWrite.Invalid(errors), Project)).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(400));
            Assert.That(problem.Errors, Is.EqualTo(errors));
        });
    }

    [Test]
    public void Should_Answer409WithTheReloadAdvice_When_TheWriteIsStale()
    {
        var problem = ((ProblemResult)ConditionEndpoints.Rendered(new ConditionWrite.Stale(), Project)).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(409));
            Assert.That(problem.Detail, Does.Contain("condition"));
        });
    }

    [Test]
    public async Task Should_Answer400OnTheTypeBeforeAnyQuery_When_TheFilterIsNotARole()
    {
        var result = await ConditionEndpoints.LibraryAsync(Project, null, "NOPE", new DefaultHttpContext(), null!, CancellationToken.None);

        var problem = ((ProblemResult)result).Problem;
        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(400));
            Assert.That(problem.Errors!.Keys, Is.EqualTo(new[] { "type" }));
        });
    }

    [Test]
    public async Task Should_Answer400OnIfMatch_When_TheHeaderIsNotAVersion()
    {
        var http = new DefaultHttpContext();
        http.Request.Headers.IfMatch = "nope";

        var result = await ConditionEndpoints.UpdateAsync(Project, Entry, null, http, null!, CancellationToken.None);

        Assert.That(((ProblemResult)result).Problem.Errors!.Keys, Is.EqualTo(new[] { "If-Match" }));
    }

    [Test]
    public void Should_ServeTheBodyAsTheOrderedListAndTheCountsGiven_When_AnEntryIsViewed()
    {
        var created = ConditionEntity.Create(Entry, Company, Project, new ConditionEdit("Log in", ConditionType.BOTH, ["Open the app", "Enter credentials"]), Author, Now);

        var view = ConditionService.ViewOf(created, 2, 1);

        Assert.Multiple(() =>
        {
            Assert.That(view.Body, Is.EqualTo(new[] { "Open the app", "Enter credentials" }));
            Assert.That((view.UsageCount, view.SuiteUsageCount, view.LockVersion), Is.EqualTo((2, 1, 0L)));
            Assert.That(view.Type, Is.EqualTo(ConditionType.BOTH));
            Assert.That(JsonSerializer.Serialize(view, TcmsJson.Options), Does.Contain("\"suiteUsageCount\":1"));
        });
    }
}
