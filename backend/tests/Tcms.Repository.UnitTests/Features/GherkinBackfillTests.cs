using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Features;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Features;

/// <summary>The backfill's decisions, and the report the operator verb prints: every branch of "migrate, or say why not" without a database.</summary>
[TestFixture]
public sealed class GherkinBackfillTests
{
    private const string Source = "Feature: F\n  Scenario: S\n    Given a captured payment\n    Then it is refunded\n";

    private static readonly CaseRequest Stored = Request(StepFormat.GHERKIN);

    private static CaseEdit.Outcome Validate(CaseRequest request) => CaseEdit.Validate(request, Context());

    private static GherkinBackfillPlan.Decision Decide(bool live = true, bool hasSteps = false, string? source = Source, CaseRequest? stored = null, Func<CaseRequest, CaseEdit.Outcome>? validate = null) =>
        GherkinBackfillPlan.Decide("TC-7", live, hasSteps, source, live ? stored ?? Stored : null, validate ?? Validate);

    // ------------------------------------------------------------------ what is decided ----

    [Test]
    public void Should_ReportACaseThatVanished_When_ItIsNoLongerLive()
    {
        var decision = Decide(live: false);

        Assert.That(decision.Final, Is.EqualTo(GherkinBackfillReport.Entry.NotMigrated("TC-7", "the case is no longer live")));
    }

    [Test]
    public void Should_ReportAlreadyMigratedAndWriteNothing_When_TheCaseHasSteps()
    {
        var decision = Decide(hasSteps: true);

        Assert.Multiple(() =>
        {
            Assert.That(decision.Final, Is.EqualTo(GherkinBackfillReport.Entry.AlreadyMigrated("TC-7")));
            Assert.That(decision.Edit, Is.Null);
        });
    }

    [Test]
    public void Should_PassTheParsersSentenceThrough_When_TheBlobDoesNotParse()
    {
        var decision = Decide(source: "Feature: F\n  Scenario: A\n    Given a\n  Scenario: B\n    Given b\n");

        Assert.That(decision.Final, Is.EqualTo(GherkinBackfillReport.Entry.NotMigrated("TC-7", "This text holds 2 scenarios; paste one, or import the file")));
    }

    [Test]
    public void Should_ReportTheFirstFieldError_When_TheMigratedCaseDoesNotValidate()
    {
        var decision = Decide(validate: _ => new CaseEdit.Outcome.Invalid(new Dictionary<string, IReadOnlyList<string>> { ["steps"] = ["First problem.", "Second."], ["title"] = ["x"] }));

        Assert.That(decision.Final, Is.EqualTo(GherkinBackfillReport.Entry.NotMigrated("TC-7", "the migrated case does not validate: steps: First problem.")));
    }

    [Test]
    public void Should_ReturnTheEditWithTheParsedSteps_When_EverythingValidates()
    {
        var decision = Decide();

        Assert.Multiple(() =>
        {
            Assert.That(decision.Final, Is.Null);
            Assert.That(decision.Edit!.Steps.Select(step => step.Action), Is.EqualTo(new[] { "a captured payment", "it is refunded" }));
            Assert.That(decision.Note, Is.Null);
        });
    }

    [Test]
    public void Should_StampTheMigrationChangeComment_When_TheRequestIsBuilt()
    {
        var request = GherkinBackfillPlan.RequestOf(Stored, GherkinScenarios.Parse(Source));

        Assert.Multiple(() =>
        {
            Assert.That(request.ChangeComment, Is.EqualTo("Migrated from gherkin_source by migrate-gherkin-source"));
            Assert.That(request.Title, Is.EqualTo(Stored.Title), "the stored title survives: the paste's own is not the case's");
            Assert.That(request.Steps, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public void Should_SayHowManyBackgroundStepsAHumanMustAttach_When_ThereIsABackground()
    {
        var parsed = GherkinScenarios.Parse("Feature: F\n  Background:\n    Given one\n    And two\n  Scenario: S\n    Given a\n");

        Assert.That(GherkinBackfillPlan.NoteFor(parsed), Is.EqualTo("background-skipped: 2 step(s) a human must attach as preconditions"));
    }

    [Test]
    public void Should_ReportTheNoteBesideTheEdit_When_TheBlobHasABackground()
    {
        var decision = Decide(source: "Feature: F\n  Background:\n    Given one\n  Scenario: S\n    Given a\n");

        Assert.That(decision.Note, Is.EqualTo("background-skipped: 1 step(s) a human must attach as preconditions"));
    }

    // ------------------------------------------------------------------ the report ----

    [Test]
    public void Should_CountEachOutcomeAndWhatIsStillOnTheBlob_When_AReportIsRead()
    {
        var report = new GherkinBackfillReport(
            true,
            [
                GherkinBackfillReport.Entry.Migrated("TC-1", 3, null),
                GherkinBackfillReport.Entry.Migrated("TC-2", 1, "n"),
                GherkinBackfillReport.Entry.AlreadyMigrated("TC-3"),
                GherkinBackfillReport.Entry.NotMigrated("TC-4", "why"),
            ]);

        Assert.Multiple(() =>
        {
            Assert.That(report.CountOf(GherkinBackfillReport.Outcome.Migrated), Is.EqualTo(2));
            Assert.That(report.CountOf(GherkinBackfillReport.Outcome.AlreadyMigrated), Is.EqualTo(1));
            Assert.That(report.StillOnTheBlob, Is.EqualTo(1));
            Assert.That(report.Entries[1].Note, Is.EqualTo("n"));
            Assert.That(report.Entries[2].Reason, Is.EqualTo("already has steps"));
            Assert.That(report.Entries[0].Steps, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task Should_RefuseToRunWithoutAnAuthor_When_TheActorIsEmpty()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var backfill = scope.ServiceProvider.GetRequiredService<GherkinBackfill>();

        var refused = Assert.ThrowsAsync<ArgumentException>(() => backfill.RunAsync(Guid.Empty, true, CancellationToken.None));

        Assert.That(refused!.ParamName, Is.EqualTo("actorUserId"));
    }
}
