using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Imports;
using ImportRunView = Tcms.Http.Contract.ImportRun;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>What the three run operations answer for each outcome of the service.</summary>
[TestFixture]
public sealed class ImportRunRouteTests
{
    private static readonly Guid RunId = new("00000000-0000-7000-8000-000000000001");

    private static readonly ImportRunView View = new(
        null, true, 0, [], 0, null, null, RunId, 0, false, 0, [], RunId, ImportProvider.JIRA_CLOUD, 0,
        "https://site.test", "PROJ", DateTimeOffset.UnixEpoch, null, ImportRunStatus.RUNNING, []);

    private static IResult Started(ImportStart outcome) =>
        ImportEndpoints.Started(new TrackerGate<ImportStart>.Allowed(outcome));

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    [Test]
    public void Should_Answer202WithTheReportsLocation_When_TheRunIsAccepted()
    {
        var answer = Started(new ImportStart.Accepted(View));

        Assert.That((answer as Accepted<ImportRunView>)?.Location, Is.EqualTo($"/api/v1/imports/{RunId}"));
    }

    [Test]
    public void Should_Answer200WithTheFirstRun_When_TheKeyIsReplayed() =>
        Assert.That((Started(new ImportStart.Replayed(View)) as Ok<ImportRunView>)?.Value, Is.EqualTo(View));

    [Test]
    public void Should_Answer400NamingTheField_When_TheConfirmationIsRefused()
    {
        var answer = (ProblemResult)Started(new ImportStart.Invalid(FieldErrors.One("statusMapping", "no")));

        Assert.That((StatusOf(answer), answer.Problem.Errors?.Keys.Single()), Is.EqualTo((400, "statusMapping")));
    }

    [Test]
    public void Should_Answer409NamingTheSourceProject_When_ItWasAlreadyImported()
    {
        var answer = (ProblemResult)Started(new ImportStart.AlreadyImported("PROJ"));

        Assert.That((StatusOf(answer), answer.Problem.Detail), Is.EqualTo((409, "PROJ has already been imported into this "
            + "project. There is no delta import: re-importing would try to create every issue a second time.")));
    }

    [Test]
    public void Should_Answer403OrABare404_When_StartingIsNotAllowed()
    {
        var denied = (ProblemResult)ImportEndpoints.Started(new TrackerGate<ImportStart>.Denied());
        var unreachable = ImportEndpoints.Started(new TrackerGate<ImportStart>.Unreachable());

        Assert.Multiple(() =>
        {
            Assert.That(denied.Problem.Detail, Is.EqualTo("You do not have permission to import into this project."));
            Assert.That(StatusOf(unreachable), Is.EqualTo(404));
            Assert.That(unreachable, Is.InstanceOf<NotFound>());
        });
    }

    [Test]
    public void Should_Answer200_403Or404_When_ARunIsRead()
    {
        var allowed = ImportEndpoints.Read(new TrackerGate<ImportRunView>.Allowed(View));
        var denied = (ProblemResult)ImportEndpoints.Read(new TrackerGate<ImportRunView>.Denied());
        var unreachable = ImportEndpoints.Read(new TrackerGate<ImportRunView>.Unreachable());

        Assert.Multiple(() =>
        {
            Assert.That((allowed as Ok<ImportRunView>)?.Value, Is.EqualTo(View));
            Assert.That(denied.Problem.Detail, Is.EqualTo("You do not have permission to read this project's imports."));
            Assert.That(unreachable, Is.InstanceOf<NotFound>());
        });
    }
}
