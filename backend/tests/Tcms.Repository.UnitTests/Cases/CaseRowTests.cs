using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;
using StepRow = Tcms.Repository.Persistence.TestStep;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>The case row's factory and mutators, and the round trip a stored case makes through <see cref="CaseEdit.AsRequest"/> and <see cref="CaseEdit.Of"/>.</summary>
[TestFixture]
public sealed class CaseRowTests
{
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000a002");
    private static readonly Guid Author = Guid.Parse("0193f000-0000-7000-8000-00000000a003");
    private static readonly Guid Editor = Guid.Parse("0193f000-0000-7000-8000-00000000a004");
    private static readonly Guid CaseId = Guid.Parse("0193f000-0000-7000-8000-00000000a005");
    private static readonly Guid[] StepIds =
    [
        Guid.Parse("0193f000-0000-7000-8000-00000000b001"),
        Guid.Parse("0193f000-0000-7000-8000-00000000b002"),
    ];

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static TestCaseRow Created(CaseRequest? request = null) =>
        TestCaseRow.Create(CaseId, Company, Project, "TC-7", 7, ValidOf(request ?? Request()).Edit, Author, "key-1", Now);

    [Test]
    public void Should_StartAsADraftOwnedByItsCreatorAtVersionOne()
    {
        var row = Created();

        Assert.Multiple(() =>
        {
            Assert.That(row.LifecycleStatus, Is.EqualTo("DRAFT"));
            Assert.That(row.CurrentVersionNo, Is.EqualTo(1));
            Assert.That(row.OwnerId, Is.EqualTo(Author));
            Assert.That(row.CreatedBy, Is.EqualTo(Author));
            Assert.That(row.CreatedIdempotencyKey, Is.EqualTo("key-1"));
            Assert.That(row.LockVersion, Is.Zero);
            Assert.That((row.Key, row.KeySeq), Is.EqualTo(("TC-7", 7L)));
        });
    }

    [Test]
    public void Should_SpellTheEnumsAsTheirWireNames_When_TheEditIsApplied()
    {
        var row = Created(Request() with { Severity = Priority.LOW });

        Assert.That(new[] { row.StepFormat, row.Priority, row.Severity, row.AutomationStatus }, Is.EqualTo(new[] { "STRUCTURED", "HIGH", "LOW", "MANUAL" }));
    }

    [Test]
    public void Should_BumpTheLockVersionOnceAndStampTheEditor_When_AnEditIsApplied()
    {
        var row = Created();

        row.ApplyEdit(ValidOf(Request() with { Title = "Renamed" }).Edit, Editor, Now.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That(row.Title, Is.EqualTo("Renamed"));
            Assert.That(row.LockVersion, Is.EqualTo(1));
            Assert.That(row.UpdatedBy, Is.EqualTo(Editor));
            Assert.That(row.UpdatedAt, Is.EqualTo(Now.AddHours(1).UtcDateTime));
            Assert.That(row.CreatedBy, Is.EqualTo(Author));
        });
    }

    [Test]
    public void Should_NotBumpAgain_When_TheEditDemotesAnApprovalAndAdvancesTheVersion()
    {
        var row = Created();
        row.MoveToStatus("APPROVED", Editor, Now);
        row.ApplyEdit(ValidOf(Request()).Edit, Editor, Now);

        row.ReturnToDraftWithEdit();
        row.AdvanceVersion(2);

        Assert.Multiple(() =>
        {
            Assert.That(row.LifecycleStatus, Is.EqualTo("DRAFT"));
            Assert.That(row.CurrentVersionNo, Is.EqualTo(2));
            Assert.That(row.LockVersion, Is.EqualTo(2), "one bump for the status move, one for the edit; the demotion and the version ride the edit's save");
        });
    }

    [Test]
    public void Should_StampTheDeleterAndKeepTheContent_When_TheCaseIsSoftDeleted()
    {
        var row = Created();

        row.SoftDelete(Editor, Now.AddDays(1));

        Assert.Multiple(() =>
        {
            Assert.That(row.DeletedAt, Is.EqualTo(Now.AddDays(1).UtcDateTime));
            Assert.That(row.UpdatedBy, Is.EqualTo(Editor));
            Assert.That(row.Title, Is.EqualTo("Refund the whole captured amount"));
            Assert.That(row.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_KeepAStepsDataTableAsJson_When_ItIsApplied()
    {
        var step = StepRow.Of(StepOne, Company, CaseId, 2, ValidOf(Request(StepFormat.STRUCTURED, Step(null, "Enter these") with { DataTable = [["a", "b"]] })).Edit.Steps[0]);

        Assert.That((step.Position, step.Datatable), Is.EqualTo((2, "[[\"a\",\"b\"]]")));
    }

    [Test]
    public void Should_ReplayTheStoredStepsAsARequest_When_ACaseIsReadBack()
    {
        var edit = ValidOf(Request(StepFormat.GHERKIN, Step("GIVEN", "a payment") with { DocString = "doc" }, Step("THEN", "refunded") with { DataTable = [["x"]] })).Edit;
        var steps = edit.Steps.Select((step, position) => StepRow.Of(StepIds[position], Company, CaseId, position, step)).ToList();

        var request = CaseEdit.AsRequest(Created(Request(StepFormat.GHERKIN)), steps);

        Assert.Multiple(() =>
        {
            Assert.That(request.Steps!.Select(step => step!.Keyword), Is.EqualTo(new[] { "GIVEN", "THEN" }));
            Assert.That(request.Steps![0]!.DocString, Is.EqualTo("doc"));
            Assert.That(request.Steps![1]!.DataTable![0], Is.EqualTo(new[] { "x" }));
            Assert.That(new object?[] { request.Tags, request.ChangeComment, request.OwnerId, request.Preconditions }, Is.EqualTo(new object?[] { null, null, null, null }));
        });
    }

    [Test]
    public void Should_HashAStoredCaseTheSameAsItsEdit_When_ItIsReconstructed()
    {
        var edit = ValidOf(Request(StepFormat.STRUCTURED, Step(null, "Open it") with { TestData = "42" })).Edit;
        var steps = edit.Steps.Select((step, position) => StepRow.Of(StepIds[position], Company, CaseId, position, step)).ToList();
        var row = Created(Request(StepFormat.STRUCTURED, Step(null, "Open it") with { TestData = "42" }));

        var rebuilt = CaseEdit.Of(row, steps, new HashSet<Guid> { CaseEditFixtures.Suite }, new HashSet<Guid>(), [], [], [], new HashSet<string>());

        Assert.That(CaseVersions.Hash(rebuilt!), Is.EqualTo(CaseVersions.Hash(edit with { Steps = rebuilt!.Steps })));
    }

    [Test]
    public void Should_SkipTheCase_When_ItsSuiteHasSinceGone()
    {
        var rebuilt = CaseEdit.Of(Created(), [], new HashSet<Guid>(), new HashSet<Guid>(), [], [], [], new HashSet<string>());

        Assert.That(rebuilt, Is.Null);
    }

    [Test]
    public void Should_ReadAStubAsHavingNoProcedure_When_ItHasNoSteps() =>
        Assert.That(CaseUpdateService.HasProcedure(Created(), Array.Empty<StepRow>()), Is.False);
}

