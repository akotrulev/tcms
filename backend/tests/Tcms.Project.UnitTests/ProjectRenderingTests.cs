using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;
using Tcms.Http.Contract;
using ProjectView = Tcms.Http.Contract.Project;

namespace Tcms.Project.UnitTests;

/// <summary>How each write outcome reaches the wire — the Java controllers' switches — and the small shared rules beside them.</summary>
[TestFixture]
public sealed class ProjectRenderingTests
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Errors =
        new Dictionary<string, IReadOnlyList<string>> { ["name"] = ["Enter a name."] };

    private static readonly ProjectView View = new(false, 0, null, ProjectColor.Project1, null, TestIds.Next(), "OLB", null, "Online Banking");

    private static int StatusOf(IResult result) => result switch
    {
        IStatusCodeHttpResult { StatusCode: { } status } => status,
        ProblemResult problem => problem.Problem.Status,
        _ => throw new AssertionException($"no status on {result.GetType().Name}"),
    };

    private static Problem ProblemOf(IResult result) =>
        result is ProblemResult problem ? problem.Problem : throw new AssertionException($"not a problem: {result.GetType().Name}");

    [Test]
    public void Should_MapEveryProjectWrite_When_RenderedForTheWire()
    {
        IResult[] rendered =
        [
            ProjectEndpoints.Render(new ProjectWrite.Created(View), "x"),
            ProjectEndpoints.Render(new ProjectWrite.Updated(View), "x"),
            ProjectEndpoints.Render(new ProjectWrite.Invalid(Errors), "x"),
            ProjectEndpoints.Render(new ProjectWrite.Forbidden(), "x"),
            ProjectEndpoints.Render(new ProjectWrite.NotFound(), "x"),
        ];

        Assert.That(rendered.Select(StatusOf), Is.EqualTo(new[] { 200, 200, 400, 403, 404 }));
    }

    [Test]
    public void Should_NameTheSettingsKeyInTheCallersWords_When_AProjectWriteIsRefused()
    {
        var problem = ProblemOf(ProjectEndpoints.Render(new ProjectWrite.Forbidden(), "You do not have permission to archive this project."));

        Assert.Multiple(() =>
        {
            Assert.That(problem.Detail, Is.EqualTo("You do not have permission to archive this project."));
            Assert.That(problem.Permission, Is.EqualTo("project:settings"));
            Assert.That(problem.Scope, Is.EqualTo(ProblemScope.PROJECT));
        });
    }

    [Test]
    public void Should_MapEveryClassificationWrite_When_RenderedForTheWire()
    {
        var value = new ClassificationValue(null, TestIds.Next(), "Payments", null, "vabc");
        IResult[] rendered =
        [
            ProjectEndpoints.Render(new ClassificationWrite.Created(value)),
            ProjectEndpoints.Render(new ClassificationWrite.Updated(value)),
            ProjectEndpoints.Render(new ClassificationWrite.Retired()),
            ProjectEndpoints.Render(new ClassificationWrite.Invalid(Errors)),
            ProjectEndpoints.Render(new ClassificationWrite.HasChildren(2)),
            ProjectEndpoints.Render(new ClassificationWrite.Forbidden()),
            ProjectEndpoints.Render(new ClassificationWrite.NotFound()),
        ];

        Assert.That(rendered.Select(StatusOf), Is.EqualTo(new[] { 201, 200, 204, 400, 409, 403, 404 }));
    }

    [Test]
    public void Should_NameNoKeyAndNoAxis_When_AVocabularyWriteIsRefused()
    {
        var problem = ProblemOf(ProjectEndpoints.Render(new ClassificationWrite.Forbidden()));

        Assert.Multiple(() =>
        {
            Assert.That(problem.Permission, Is.Null, "naming the gate would tell which axis is whose");
            Assert.That(problem.Detail, Does.Contain("permission"));
        });
    }

    [TestCase(1, "1 value sits under this one. Retire it first")]
    [TestCase(3, "3 values sit under this one. Retire those first")]
    public void Should_PutTheCountInASentence_When_ARetireIsBlockedByChildren(int children, string start)
    {
        var problem = ProblemOf(ProjectEndpoints.Render(new ClassificationWrite.HasChildren(children)));

        Assert.That(problem.Errors?["children"].Single(), Does.StartWith(start));
    }

    [Test]
    public void Should_MapEveryRepositoryWrite_When_RenderedForTheWire()
    {
        var view = new ProjectRepository("make", "main", TestIds.Next(), "api", 0, true, null, "/", "git@x:api.git");
        IResult[] rendered =
        [
            ProjectRepoEndpoints.Render(new RepoWrite.Created(view)),
            ProjectRepoEndpoints.Render(new RepoWrite.Updated(view)),
            ProjectRepoEndpoints.Render(new RepoWrite.Deleted()),
            ProjectRepoEndpoints.Render(new RepoWrite.Invalid(Errors)),
            ProjectRepoEndpoints.Render(new RepoWrite.Forbidden()),
            ProjectRepoEndpoints.Render(new RepoWrite.NotFound()),
        ];

        Assert.Multiple(() =>
        {
            Assert.That(rendered.Select(StatusOf), Is.EqualTo(new[] { 200, 200, 204, 400, 403, 404 }));
            Assert.That(ProblemOf(rendered[4]).Permission, Is.EqualTo("project:settings"));
        });
    }

    [TestCase("RETAIN", "RETAIN")]
    [TestCase(" re_review ", "RE_REVIEW")]
    [TestCase("retain", "RETAIN")]
    [TestCase("DEMOTE", null)]
    [TestCase("", null)]
    [TestCase(null, null)]
    public void Should_ReadTheModeWithoutCase_When_TheSettingsArePut(string? sent, string? mode) =>
        Assert.That(SettingsEdit.ParseMode(sent), Is.EqualTo(mode));

    [Test]
    public void Should_KeepFieldsInFoundOrder_When_ErrorsAreCollected()
    {
        var errors = new FieldErrors();
        errors.Add("key", "a");
        errors.Add("name", "b");
        errors.Add("key", "c");
        errors.Set("name", "d");
        errors.Set("color", "e");

        var map = errors.ToDictionary();

        Assert.Multiple(() =>
        {
            Assert.That(map.Keys, Is.EqualTo(new[] { "key", "name", "color" }));
            Assert.That(map["key"], Is.EqualTo(new[] { "a", "c" }));
            Assert.That(map["name"], Is.EqualTo(new[] { "d" }));
        });
    }
}
