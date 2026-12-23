using Tcms.Http.Contract;

namespace Tcms.Work.UnitTests;

/// <summary>The assembly, the personal and team filter and the order of a board, over rows as <c>BoardFacts</c> returns them.</summary>
[TestFixture]
public sealed class BoardCardsTests
{
    private static readonly Guid Project = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Viewer = new("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Other = new("00000000-0000-0000-0000-000000000003");
    private static readonly Guid Source = new("00000000-0000-0000-0000-000000000004");
    private static readonly Guid Status = new("00000000-0000-0000-0000-000000000005");
    private static readonly DateOnly Today = new(2026, 3, 10);

    private static BoardRows Rows() => new()
    {
        ProjectKeys = new Dictionary<Guid, string> { [Project] = "ACME" },
        Issues = [],
        Executions = [],
        Flagged = [],
        Reviews = [],
        Quarantined = [],
        Annotations = new Dictionary<(string, Guid), CardAnnotation>(),
        CloseGuarded = new HashSet<Guid>(),
        Moves =
        [
            new LegalMove(Status, Guid.Empty, "In Review", "IN_PROGRESS", 2, null),
            new LegalMove(Status, Source, "Done", "DONE", 3, null),
        ],
        People = new Dictionary<Guid, UserRef>
        {
            [Viewer] = new(null, "Dana", "dana@acme.test", Viewer),
            [Other] = new(null, "Mira", "mira@acme.test", Other),
        },
    };

    private static AssignedIssue Issue(string key) =>
        new(Source, Project, key, "Title", null, "STORY", Status, "In Progress", "IN_PROGRESS", "MEDIUM", null, Viewer);

    private static BoardCard Only(BoardRows rows) => BoardCards.Assemble(rows, Viewer, Today).Single();

    private static IEnumerable<string> Moves(BoardRows rows) => Only(rows).AllowedTransitions.Select(status => status.Name);

    [Test]
    public void Should_OfferTheWorkflowsMoves_When_TheProjectHasNoCloseGuard() =>
        Assert.That(Moves(Rows() with { Issues = [Issue("ACME-1")] }), Is.EqualTo(new[] { "In Review", "Done" }));

    [Test]
    public void Should_WithholdDone_When_TheGuardedIssueIsTheViewers() =>
        Assert.That(
            Moves(Rows() with { Issues = [Issue("ACME-1")], CloseGuarded = new HashSet<Guid> { Project } }),
            Is.EqualTo(new[] { "In Review" }));

    [Test]
    public void Should_KeepDone_When_TheGuardedIssueIsSomebodyElses() =>
        Assert.That(
            Moves(Rows() with { Issues = [Issue("ACME-1") with { AssigneeId = Other }], CloseGuarded = new HashSet<Guid> { Project } }),
            Is.EqualTo(new[] { "In Review", "Done" }));

    [Test]
    public void Should_OfferNoMoves_When_TheIssueIsAnEpic() =>
        Assert.That(Moves(Rows() with { Issues = [Issue("ACME-1") with { TypeLevel = "EPIC" }] }), Is.Empty);

    [TestCase(9, true)]
    [TestCase(10, false)]
    [TestCase(11, false)]
    public void Should_BeOverdue_When_TheDueDayIsBeforeToday(int day, bool overdue) =>
        Assert.That(Only(Rows() with { Issues = [Issue("ACME-1") with { DueDate = new DateOnly(2026, 3, day) }] }).Overdue, Is.EqualTo(overdue));

    [Test]
    public void Should_NotBeOverdue_When_TheIssueHasNoDueDay() =>
        Assert.That(Only(Rows() with { Issues = [Issue("ACME-1")] }).Overdue, Is.False);

    [Test]
    public void Should_NameItsRun_When_AnExecutionIsUnassigned()
    {
        var card = Only(Rows() with { Executions = [new AssignedExecution(Source, Project, "TC-1", "Case", "Nightly", null)] });

        Assert.Multiple(() =>
        {
            Assert.That(card.Id, Is.EqualTo($"execution:{Source:D}"));
            Assert.That(card.Description, Is.EqualTo("Execute in Nightly"));
            Assert.That(card.Assignee, Is.Null);
            Assert.That(card.Priority, Is.EqualTo(Priority.MEDIUM));
        });
    }

    [Test]
    public void Should_ListTheSignals_When_ACaseIsFlagged() =>
        Assert.That(
            Only(Rows() with { Flagged = [new FlaggedCase(Source, Project, "TC-1", "Case", null, ["NEVER_EXECUTED", "UNLINKED"])] })
                .Description,
            Is.EqualTo("NEVER_EXECUTED, UNLINKED"));

    private static IEnumerable<TestCaseData> Askers()
    {
        yield return new TestCaseData(Other, "Review requested by Mira");
        yield return new TestCaseData(null, "Review requested");
        yield return new TestCaseData(Source, "Review requested");
    }

    [TestCaseSource(nameof(Askers))]
    public void Should_NameTheAskerOnlyWhenThereIsOne_When_AReviewIsPending(Guid? asker, string description) =>
        Assert.That(
            Only(Rows() with
            {
                Reviews = [new PendingReview(Source, Project, "SUITE", Status, "TS-1", "Root", Viewer, asker, default)],
            })
                .Description,
            Is.EqualTo(description));

    private static IEnumerable<TestCaseData> Deciders()
    {
        yield return new TestCaseData(Other, "Quarantined by Mira — flaky");
        yield return new TestCaseData(null, "Quarantined — flaky");
    }

    [TestCaseSource(nameof(Deciders))]
    public void Should_NameTheDeciderOnlyWhenThereIsOne_When_ACaseIsQuarantined(Guid? decider, string description) =>
        Assert.That(
            Only(Rows() with { Quarantined = [new QuarantinedCase(Source, Project, "TC-1", "Case", Viewer, decider, "flaky")] })
                .Description,
            Is.EqualTo(description));

    [Test]
    public void Should_KeyTheNoteOnTheCardsKind_When_TwoCardsOpenOneCase()
    {
        var note = new CardAnnotation(false, "mine", null);
        var cards = BoardCards.Assemble(
            Rows() with
            {
                Flagged = [new FlaggedCase(Source, Project, "TC-1", "Case", null, ["UNLINKED"])],
                Quarantined = [new QuarantinedCase(Source, Project, "TC-1", "Case", null, null, "flaky")],
                Annotations = new Dictionary<(string, Guid), CardAnnotation> { [("QUARANTINE", Source)] = note },
            },
            Viewer,
            Today);

        Assert.That(
            cards.Select(card => (card.Kind, card.Annotation?.Note)),
            Is.EqualTo(new[] { (BoardCardKind.CASE_MAINTENANCE, (string?)null), (BoardCardKind.QUARANTINE, "mine") }));
    }

    [Test]
    public void Should_DropUnassignedAndOthersCards_When_FilteredToAssignees()
    {
        var cards = BoardCards.Assemble(
            Rows() with
            {
                Issues =
                [
                    Issue("ACME-1"),
                    Issue("ACME-2") with { AssigneeId = Other },
                    Issue("ACME-3") with { AssigneeId = null },
                ],
            },
            Viewer,
            Today);

        Assert.That(
            BoardCards.AssignedTo(cards, new HashSet<Guid> { Viewer }).Select(card => card.Id), Is.EqualTo(new[] { "ACME-1" }));
    }

    [Test]
    public void Should_PutOverdueFirstThenPriorityThenId_When_Sorted()
    {
        var cards = BoardCards.Assemble(
            Rows() with
            {
                Issues =
                [
                    Issue("ACME-6") with { Priority = null },
                    Issue("ACME-5") with { Priority = "LOW" },
                    Issue("ACME-4"),
                    Issue("ACME-3") with { Priority = "HIGH" },
                    Issue("ACME-20") with { Priority = "CRITICAL" },
                    Issue("ACME-100") with { Priority = "CRITICAL" },
                    Issue("ACME-7") with { Priority = "LOW", DueDate = new DateOnly(2026, 3, 1) },
                ],
            },
            Viewer,
            Today);

        Assert.That(
            BoardCards.Sorted(cards).Select(card => card.Id),
            Is.EqualTo(new[] { "ACME-7", "ACME-100", "ACME-20", "ACME-3", "ACME-4", "ACME-5", "ACME-6" }));
    }
}
